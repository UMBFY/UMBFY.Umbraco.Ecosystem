using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Ai.Egress;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Knowledge;
using UMBFY.Umbraco.ContentStudio.PageContent;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Semantics;

/// <param name="ContentTypeKey">One page type, or null for every page type.</param>
/// <param name="ConnectionFingerprint">The connection as it was when the person started.</param>
/// <param name="ResumeAfter">The alias up to which an earlier run came. Null starts at the beginning.</param>
internal sealed record AiMappingJobContext(Guid? ContentTypeKey, string ConnectionFingerprint, string? ResumeAfter);

/// <summary>
/// Lets AI choose fields for the roles that nobody decided, and a purpose for blocks whose names do not tell. Each choice
/// is stored as made by AI. The choices are stored after every call, so a job that stops halfway has not worked for nothing.
/// </summary>
public sealed class AiMappingJobExecutor : IGenerationJobExecutor
{
    internal const string ItemRole = "field-mapping";
    internal const string ItemEditorKind = "FieldMapping";

    private const int MaxAttempts = 3;
    private static readonly TimeSpan SaveReserve = TimeSpan.FromSeconds(10);

    private readonly AiMappingGaps _gaps;
    private readonly ISemanticMappingService _mappings;
    private readonly ISchemaDiscoveryService _schema;
    private readonly IComponentIntelligenceService _components;
    private readonly IBlockSettingsService _blockSettings;
    private readonly IContentStudioAiProviderRegistry _providers;
    private readonly IProposalStore _proposals;
    private readonly IKnowledgeExtractionUserResolver _users;
    private readonly IContentStudioAccessService _access;
    private readonly BusinessDiscoveryAuthorizationGuard _authorization;
    private readonly PageContentExecutionGate _gate;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _options;
    private readonly ILogger<AiMappingJobExecutor> _logger;

    public AiMappingJobExecutor(
        AiMappingGaps gaps,
        ISemanticMappingService mappings,
        ISchemaDiscoveryService schema,
        IComponentIntelligenceService components,
        IBlockSettingsService blockSettings,
        IContentStudioAiProviderRegistry providers,
        IProposalStore proposals,
        IKnowledgeExtractionUserResolver users,
        IContentStudioAccessService access,
        BusinessDiscoveryAuthorizationGuard authorization,
        PageContentExecutionGate gate,
        IOptionsMonitor<ContentStudioAiJobsOptions> options,
        ILogger<AiMappingJobExecutor> logger)
    {
        _gaps = gaps ?? throw new ArgumentNullException(nameof(gaps));
        _mappings = mappings ?? throw new ArgumentNullException(nameof(mappings));
        _schema = schema ?? throw new ArgumentNullException(nameof(schema));
        _components = components ?? throw new ArgumentNullException(nameof(components));
        _blockSettings = blockSettings ?? throw new ArgumentNullException(nameof(blockSettings));
        _providers = providers ?? throw new ArgumentNullException(nameof(providers));
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _users = users ?? throw new ArgumentNullException(nameof(users));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _gate = gate ?? throw new ArgumentNullException(nameof(gate));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<GenerationJobExecutionResult> ExecuteAsync(GenerationJobDto job, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        cancellationToken.ThrowIfCancellationRequested();
        var usage = new AiJobUsage();
        try
        {
            return await MapAsync(job, usage, cancellationToken).ConfigureAwait(false);
        }
        catch (PageContentGateException ex)
        {
            return usage.Failed(ex.FailureKind, ex.Message);
        }
    }

    private async Task<GenerationJobExecutionResult> MapAsync(GenerationJobDto job, AiJobUsage usage, CancellationToken cancellationToken)
    {
        long started = Stopwatch.GetTimestamp();
        if (job.CancelRequestedUtc is not null)
            return usage.Failed(GenerationJobFailureKinds.Cancelled, "Cancel observed before execution.");
        if (string.IsNullOrWhiteSpace(job.LeaseOwner) || ReadContext(job) is not { } context)
            return usage.Failed(GenerationJobFailureKinds.ExecutorFailed, "The request is missing from the job.");
        if (await _users.ResolveAsync(job.RequestedByPrincipalKey, cancellationToken).ConfigureAwait(false) is not { } requester)
            return usage.Failed(GenerationJobFailureKinds.PermissionLost, "Requesting user is no longer available.");
        if (_providers.FindProvider(job.ProviderId) is not { } provider)
            return usage.Failed(GenerationJobFailureKinds.CredentialRemoved, "AI provider package is not installed.");
        if (provider is not IAiStructuredGenerator generator)
            return usage.Failed(GenerationJobFailureKinds.ProviderConfiguration, "The selected provider cannot return structured output.");

        ContentStudioAiJobsOptions options = _options.CurrentValue;
        AiMappingType[] types =
        [
            .. (await _gaps.FindAsync(context.ContentTypeKey, cancellationToken).ConfigureAwait(false))
                .Where(t => string.CompareOrdinal(t.Type.Alias, context.ResumeAfter) > 0),
        ];
        bool incomplete = false;
        string? reached = context.ResumeAfter;
        List<AiMappingChoices> results = [];
        string? problem = null;
        foreach (IReadOnlyList<AiMappingType> call in AiMappingPrompt.Calls(types))
        {
            if (OutOfTime())
            {
                incomplete = true;
                break;
            }

            (IReadOnlyList<IReadOnlyList<AiMappingChoice>>? answer, string? failed) =
                await AskAsync(
                        job, context, requester, generator,
                        AiMappingPrompt.Instructions(call), AiMappingPrompt.Segments(call), AiMappingPrompt.Schema(call),
                        output => AiMappingPrompt.Read(call, output), usage, options, cancellationToken)
                    .ConfigureAwait(false);
            if (answer is null)
            {
                incomplete = true;
                problem = failed;
                continue;
            }

            for (int i = 0; i < call.Count; i++)
            {
                IReadOnlyList<AiMappingChoice> stored =
                    await StoreAsync(call[i], answer[i], requester, cancellationToken).ConfigureAwait(false);
                results.Add(new AiMappingChoices(call[i].Type.Key, call[i].Type.Name, stored));
            }

            if (!incomplete)
                reached = call[^1].Type.Alias;
        }

        // A block that gets no answer stays open, so the next run asks about it without remembering anything.
        IReadOnlyList<ComponentIntelligenceEntry> blocks = AiBlockPurposes.Open(
            await _components.GetCatalogueAsync(cancellationToken).ConfigureAwait(false), context.ContentTypeKey);
        foreach (IReadOnlyList<ComponentIntelligenceEntry> call in AiBlockPurposes.Calls(blocks))
        {
            if (OutOfTime())
            {
                incomplete = true;
                break;
            }

            (IReadOnlyList<string?>? purposes, string? failed) = await AskAsync(
                    job, context, requester, generator,
                    AiBlockPurposes.Instructions(), AiBlockPurposes.Segments(call), AiBlockPurposes.Schema(call),
                    output => AiBlockPurposes.Read(call, output), usage, options, cancellationToken)
                .ConfigureAwait(false);
            if (purposes is null)
            {
                incomplete = true;
                problem = failed;
                continue;
            }

            for (int i = 0; i < call.Count; i++)
            {
                bool stored = purposes[i] is { } purpose
                    && await _blockSettings.SaveAiPurposeAsync(call[i].Key, purpose, requester.Key, cancellationToken).ConfigureAwait(false);
                results.Add(new AiMappingChoices(call[i].Key, call[i].Name, stored
                    ? [new AiMappingChoice(SemanticRole.ComponentPurpose, purposes[i]!, ComponentPurposeSuggestor.DisplayName(purposes[i]!))]
                    : []));
            }
        }

        bool OutOfTime() =>
            results.Count > 0 && Stopwatch.GetElapsedTime(started) + options.RequestTimeout + SaveReserve > options.JobTimeout;

        if (results.Count == 0 && problem is not null)
            return usage.Failed(GenerationJobFailureKinds.ValidationFailed, problem);

        string fingerprint = (await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false)).Fingerprint;
        return await JobProposalWriter.TrySaveAsync(
                _proposals,
                job,
                Items(results, incomplete, reached),
                AiMappingPrompt.Version,
                fingerprint,
                $"{job.JobType};types={results.Count};chosen={results.Sum(r => r.Chosen.Count)};incomplete={incomplete}",
                usage,
                options.EffectiveRetentionDays,
                cancellationToken,
                applied: true)
            .ConfigureAwait(false)
            ? usage.Succeeded(job.ProposalId)
            : usage.Failed(GenerationJobFailureKinds.WorkerShutdown, "The job lost its lease before the result was stored.");
    }

    private async Task<(T? Answer, string? Problem)> AskAsync<T>(
        GenerationJobDto job,
        AiMappingJobContext context,
        IUser requester,
        IAiStructuredGenerator generator,
        string instructions,
        IReadOnlyList<AiUntrustedSegment> segments,
        string schema,
        Func<string?, T?> read,
        AiJobUsage usage,
        ContentStudioAiJobsOptions options,
        CancellationToken cancellationToken)
        where T : class
    {
        string? problem = null;
        string? rejected = null;
        for (int attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            await EnsureAllowedAsync(job, requester, cancellationToken).ConfigureAwait(false);
            try
            {
                AiResolvedConnection connection = await _gate
                    .ResolveConnectionAsync(job, context.ConnectionFingerprint, cancellationToken)
                    .ConfigureAwait(false);
                AiStructuredGenerationResult answer = await StructuredGenerationCall.InvokeAsync(
                        generator,
                        connection,
                        new AiStructuredGenerationRequest(
                            job.CorrelationId.ToString("D"),
                            string.IsNullOrWhiteSpace(job.ModelId) ? connection.ModelId ?? string.Empty : job.ModelId,
                            instructions,
                            segments,
                            schema,
                            MaxOutputTokens: options.EffectiveMaxOutputTokens,
                            Timeout: options.RequestTimeout),
                        rejected,
                        cancellationToken)
                    .ConfigureAwait(false);
                usage.Add(answer);
                if (read(answer.OutputJson) is { } choices)
                    return (choices, null);
                rejected = problem = "The answer was not valid JSON.";
            }
            catch (AiProviderException ex)
            {
                _logger.LogWarning(ex, "Provider failure in field mapping job {JobId}, attempt {Attempt}, kind {Kind}.", job.Id, attempt, ex.Error.Kind);
                rejected = null;
                problem = AiErrorSanitizer.Sanitize(ex.Error.SanitizedMessage);

                // A bad key or model fails every call the same way, so stop paying for more.
                if (!ex.Error.Retryable)
                {
                    throw new PageContentGateException(
                        ex.Error.Kind is AiProviderErrorKind.Configuration or AiProviderErrorKind.InvalidRequest
                            ? GenerationJobFailureKinds.ProviderConfiguration
                            : GenerationJobFailureKinds.ExecutorFailed,
                        problem);
                }
            }
            catch (Exception ex) when (ex is not (OperationCanceledException or PageContentGateException))
            {
                _logger.LogWarning(ex, "Field mapping job {JobId} failed on attempt {Attempt}.", job.Id, attempt);
                rejected = null;
                problem = "The AI provider call failed.";
            }
        }

        return (null, problem);
    }

    /// <summary>Before every call: the requester may still manage mappings, and the connection may still receive this.</summary>
    private async Task EnsureAllowedAsync(GenerationJobDto job, IUser requester, CancellationToken cancellationToken)
    {
        if (!_access.HasSettingsSection(requester)
            || !await _access.CanBrowseAsync(requester, job.SiteRootKey, cancellationToken).ConfigureAwait(false))
        {
            throw new PageContentGateException(GenerationJobFailureKinds.PermissionLost, "The requesting user may no longer change field mappings.");
        }

        if (!await _authorization.HasConsentForAsync(job, AiConsentDataCategory.SemanticGuidance, cancellationToken).ConfigureAwait(false))
            throw new PageContentGateException(GenerationJobFailureKinds.BlockedByPolicy, AiMappingService.ConsentMissing);
    }

    private async Task<IReadOnlyList<AiMappingChoice>> StoreAsync(
        AiMappingType type, IReadOnlyList<AiMappingChoice> choices, IUser requester, CancellationToken cancellationToken)
    {
        if (choices.Count == 0)
            return [];

        // Somebody may have decided while the AI was thinking, also on a composition. That decision stands.
        AiMappingType? now = (await _gaps.FindAsync(type.Type.Key, cancellationToken).ConfigureAwait(false)).SingleOrDefault();
        List<AiMappingChoice> stored = [];
        foreach (AiMappingChoice choice in choices)
        {
            if (now?.Gaps.Any(g => g.Role == choice.Role && g.Candidates.Any(c => c.Alias == choice.PropertyAlias)) != true)
                continue;
            try
            {
                await _mappings.CreateAsync(
                        new SemanticMappingWriteRequest
                        {
                            ScopeKind = SemanticScopeKind.DocumentType,
                            ContentTypeKey = type.Type.Key,
                            Role = choice.Role,
                            Disposition = SemanticMappingDisposition.Property,
                            PropertyAlias = choice.PropertyAlias,
                            ChosenByAi = true,
                        },
                        requester.Key,
                        cancellationToken)
                    .ConfigureAwait(false);
                stored.Add(choice);
            }
            catch (SemanticMappingValidationException ex)
            {
                _logger.LogInformation(ex, "A field choice for {ContentType}/{Role} was not stored.", type.Type.Alias, choice.Role);
            }
        }

        return stored;
    }

    internal static AiMappingJobContext? ReadContext(GenerationJobDto job)
    {
        try
        {
            return JsonSerializer.Deserialize<AiMappingJobContext>(job.JobContextJson);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>One item per page type with a choice, or fewer on a very large site. A run without a choice leaves one too.</summary>
    private static ProposalItemDto[] Items(IReadOnlyList<AiMappingChoices> results, bool incomplete, string? reached)
    {
        AiMappingChoices[] chosen = [.. results.Where(r => r.Chosen.Count > 0)];
        int perItem = 1 + (chosen.Length / ContentStudioPersistenceConstants.MaxProposalItems);
        return
        [
            .. chosen.Chunk(perItem).DefaultIfEmpty([]).Select(types => new ProposalItemDto
            {
                Role = ItemRole,
                EditorKind = ItemEditorKind,
                ProposedValue = string.Join("; ", types.Select(t => $"{t.ContentTypeName}: {string.Join(", ", t.Chosen.Select(c => c.PropertyName))}")),
                ConstraintsJson = JsonSerializer.Serialize(new AiMappingItem(types, incomplete, reached)),
                ItemState = ProposalItemStates.Applied,
            }),
        ];
    }
}

/// <param name="Types">Only page types for which AI chose something.</param>
/// <param name="Incomplete">Some page types were not asked about, or got no usable answer.</param>
/// <param name="Reached">Every page type up to this alias is done.</param>
internal sealed record AiMappingItem(IReadOnlyList<AiMappingChoices> Types, bool Incomplete, string? Reached);
