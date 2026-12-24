using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Ai.Egress;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Knowledge;
using UMBFY.Umbraco.ContentStudio.PageContent;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;

namespace UMBFY.Umbraco.ContentStudio.Translation;

internal sealed record TranslationJobContext(string SourceCulture, string TargetCulture, bool ReplaceExisting, string ConnectionFingerprint);

/// <summary>
/// Translates the texts of one page and stores them as a proposal. A text that fails is reported and does not lose the
/// others. Never writes Umbraco content.
/// </summary>
public sealed class TranslationJobExecutor : IGenerationJobExecutor
{
    public const string ItemRole = "translation";
    public const string ItemEditorKind = "Translation";

    private const int MaxAttempts = 3;
    private const int GlossaryEntries = 30;
    private const int GlossaryMaxChars = 60;
    private static readonly TimeSpan SaveReserve = TimeSpan.FromSeconds(10);

    private readonly TranslationSource _source;
    private readonly IContentStudioAiProviderRegistry _providers;
    private readonly IProposalStore _proposals;
    private readonly IKnowledgeExtractionUserResolver _users;
    private readonly BusinessDiscoveryAuthorizationGuard _authorization;
    private readonly PageContentExecutionGate _gate;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _options;
    private readonly ILogger<TranslationJobExecutor> _logger;

    public TranslationJobExecutor(
        TranslationSource source,
        IContentStudioAiProviderRegistry providers,
        IProposalStore proposals,
        IKnowledgeExtractionUserResolver users,
        BusinessDiscoveryAuthorizationGuard authorization,
        PageContentExecutionGate gate,
        IOptionsMonitor<ContentStudioAiJobsOptions> options,
        ILogger<TranslationJobExecutor> logger)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _providers = providers ?? throw new ArgumentNullException(nameof(providers));
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _users = users ?? throw new ArgumentNullException(nameof(users));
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
            return await TranslateAsync(job, usage, cancellationToken).ConfigureAwait(false);
        }
        catch (PageContentGateException ex)
        {
            return usage.Failed(ex.FailureKind, ex.Message);
        }
        catch (PagePlanningForbiddenException ex)
        {
            return usage.Failed(GenerationJobFailureKinds.PermissionLost, ex.Message);
        }
        catch (PagePlanningNotFoundException)
        {
            return usage.Failed(GenerationJobFailureKinds.ValidationFailed, "The page no longer exists.");
        }
        catch (PagePlanningException ex)
        {
            return usage.Failed(GenerationJobFailureKinds.ValidationFailed, ex.Message);
        }
    }

    internal static TranslationJobContext? ReadContext(GenerationJobDto job)
    {
        try
        {
            return JsonSerializer.Deserialize<TranslationJobContext>(job.JobContextJson);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<GenerationJobExecutionResult> TranslateAsync(GenerationJobDto job, AiJobUsage usage, CancellationToken cancellationToken)
    {
        long started = Stopwatch.GetTimestamp();
        if (job.CancelRequestedUtc is not null)
            return usage.Failed(GenerationJobFailureKinds.Cancelled, "Cancel observed before execution.");
        if (string.IsNullOrWhiteSpace(job.LeaseOwner) || ReadContext(job) is not { } context)
            return usage.Failed(GenerationJobFailureKinds.ExecutorFailed, "The translation request is missing from the job.");
        if (await _users.ResolveAsync(job.RequestedByPrincipalKey, cancellationToken).ConfigureAwait(false) is not { } requester)
            return usage.Failed(GenerationJobFailureKinds.PermissionLost, "Requesting user is no longer available.");
        if (_providers.FindProvider(job.ProviderId) is not { } provider)
            return usage.Failed(GenerationJobFailureKinds.CredentialRemoved, "AI provider package is not installed.");
        if (provider is not IAiStructuredGenerator generator)
            return usage.Failed(GenerationJobFailureKinds.ProviderConfiguration, "The selected provider cannot return structured output.");

        TranslationSnapshot page = await _source
            .LoadAsync(
                requester, job.SiteRootKey, job.ContentKey, context.SourceCulture, context.TargetCulture, context.ReplaceExisting, cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyList<TranslationText> texts = page.ToTranslate(context.ReplaceExisting);
        IReadOnlyList<TranslationPart> parts = TranslationPrompt.Parts(texts);
        IReadOnlyList<string> keep = await _source.KeepTermsAsync(job.SiteRootKey, cancellationToken).ConfigureAwait(false);
        bool sameLanguage = context.SourceCulture.Split('-')[0].Equals(context.TargetCulture.Split('-')[0], StringComparison.OrdinalIgnoreCase);
        ContentStudioAiJobsOptions options = _options.CurrentValue;

        var done = new Dictionary<string, string>(StringComparer.Ordinal);
        var glossary = new List<(string, string)>();
        string? problem = null;
        foreach (IReadOnlyList<TranslationPart> call in TranslationPrompt.Calls(parts))
        {
            // Stop early and keep what is translated, instead of losing all of it to the job's time limit.
            if (done.Count > 0 && Stopwatch.GetElapsedTime(started) + options.RequestTimeout + SaveReserve > options.JobTimeout)
            {
                problem = "The job ran out of time. Translate again to continue with the missing texts.";
                break;
            }

            IReadOnlyList<TranslationPart> open = call;
            string? rejected = null;
            for (int attempt = 1; attempt <= MaxAttempts && open.Count > 0; attempt++)
            {
                await _source
                    .EnsureAllowedAsync(requester, job.ContentKey, context.SourceCulture, context.TargetCulture, cancellationToken)
                    .ConfigureAwait(false);
                if (!await _authorization.HasConsentForAsync(job, AiConsentDataCategory.PageText, cancellationToken).ConfigureAwait(false))
                {
                    throw new PageContentGateException(
                        GenerationJobFailureKinds.BlockedByPolicy,
                        "The AI connection may not receive the full text of a page. Grant consent for page text under AI connections first.");
                }

                try
                {
                    AiStructuredGenerationResult answer = await CallAsync(
                            job, context, page.Page.SourceName!, open, keep, glossary, generator, rejected, options, cancellationToken)
                        .ConfigureAwait(false);
                    usage.Add(answer);
                    (IReadOnlyDictionary<string, string> accepted, rejected) = TranslationPrompt.Read(open, answer.OutputJson, sameLanguage);
                    foreach (TranslationPart part in open.Where(p => accepted.ContainsKey(p.Id)))
                    {
                        done[part.Id] = accepted[part.Id];
                        if (part.Text.Kind == Discovery.Models.PropertyEditorKind.ShortText && part.Source.Length <= GlossaryMaxChars && glossary.Count < GlossaryEntries)
                            glossary.Add((part.Source.Trim(), accepted[part.Id].Trim()));
                    }

                    open = [.. open.Where(p => !accepted.ContainsKey(p.Id))];
                }
                catch (AiProviderException ex)
                {
                    _logger.LogWarning(ex, "Provider failure in translation job {JobId}, attempt {Attempt}, kind {Kind}.", job.Id, attempt, ex.Error.Kind);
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
                catch (Exception ex) when (ex is not (OperationCanceledException or PageContentGateException or PagePlanningException))
                {
                    _logger.LogWarning(ex, "Translation job {JobId} failed on attempt {Attempt}.", job.Id, attempt);
                    rejected = null;
                    problem = "The AI provider call failed.";
                }
            }

            if (open.Count > 0)
                problem = rejected ?? problem;
        }

        TranslationText[] translated = [.. texts.Select(t => Assemble(t, parts, done, keep, problem))];
        if (translated.All(t => t.Translation.Length == 0))
            return usage.Failed(GenerationJobFailureKinds.ValidationFailed, problem ?? "There is nothing to translate.");

        await _source.EnsureAllowedAsync(requester, job.ContentKey, context.SourceCulture, context.TargetCulture, cancellationToken).ConfigureAwait(false);
        return await JobProposalWriter.TrySaveAsync(
                _proposals,
                job,
                Items(context.SourceCulture, translated),
                PagePlanPromptTemplates.TranslationVersion,
                page.SchemaFingerprint,
                $"translation;translated={translated.Count(t => t.Translation.Length > 0)};failed={translated.Count(t => t.Translation.Length == 0)}",
                usage,
                options.EffectiveRetentionDays,
                cancellationToken)
            .ConfigureAwait(false)
            ? usage.Succeeded(job.ProposalId)
            : usage.Failed(GenerationJobFailureKinds.WorkerShutdown, "The job lost its lease before the translation was stored.");
    }

    private async Task<AiStructuredGenerationResult> CallAsync(
        GenerationJobDto job,
        TranslationJobContext context,
        string pageName,
        IReadOnlyList<TranslationPart> parts,
        IReadOnlyList<string> keep,
        IReadOnlyList<(string, string)> glossary,
        IAiStructuredGenerator generator,
        string? rejected,
        ContentStudioAiJobsOptions options,
        CancellationToken cancellationToken)
    {
        AiResolvedConnection connection = await _gate
            .ResolveConnectionAsync(job, context.ConnectionFingerprint, cancellationToken)
            .ConfigureAwait(false);
        return await StructuredGenerationCall.InvokeAsync(
                generator,
                connection,
                new AiStructuredGenerationRequest(
                    job.CorrelationId.ToString("D"),
                    string.IsNullOrWhiteSpace(job.ModelId) ? connection.ModelId ?? string.Empty : job.ModelId,
                    TranslationPrompt.Instructions(context.SourceCulture, context.TargetCulture),
                    TranslationPrompt.Segments(pageName, parts, keep, glossary),
                    TranslationPrompt.Schema(parts),
                    MaxOutputTokens: options.EffectiveMaxOutputTokens,
                    Timeout: options.RequestTimeout),
                rejected,
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>A text is complete only when all of its parts are; half a translated article is worse than none.</summary>
    private static TranslationText Assemble(
        TranslationText text,
        IReadOnlyList<TranslationPart> parts,
        IReadOnlyDictionary<string, string> done,
        IReadOnlyList<string> keep,
        string? problem)
    {
        TranslationPart[] own = [.. parts.Where(p => ReferenceEquals(p.Text, text))];
        if (own.Any(p => !done.ContainsKey(p.Id)))
            return text with { FailureMessage = Shorten(problem ?? "No valid answer.") };

        TextTemplate template = TranslationPrompt.Template(text);
        Dictionary<int, string> byIndex = own.ToDictionary(p => p.Index, p => done[p.Id]);
        var result = new StringBuilder();
        for (int i = 0; i < template.Parts.Count; i++)
            result.Append(byIndex.TryGetValue(i, out string? translated) ? translated : template.Original(i));
        text = text with { Translation = result.ToString() };
        return text with { Findings = TranslationPrompt.Check(text, keep) };
    }

    /// <summary>One item per block, joined when a very long page has more blocks than a proposal may have items.</summary>
    internal static IReadOnlyList<ProposalItemDto> Items(string sourceCulture, IReadOnlyList<TranslationText> texts)
    {
        IGrouping<string, TranslationText>[] groups = [.. texts.GroupBy(t => t.GroupId)];
        int size = (int)Math.Ceiling(groups.Length / (double)ContentStudioPersistenceConstants.MaxProposalItems);
        return
        [
            .. groups.Chunk(Math.Max(size, 1)).Select(chunk => new ProposalItemDto
            {
                Role = ItemRole,
                PropertyAlias = chunk[0].Key,
                EditorKind = ItemEditorKind,
                ProposedValue = string.Empty,
                ConstraintsJson = JsonSerializer.Serialize(new TranslationGroup(sourceCulture, [.. chunk.SelectMany(g => g)])),
                ItemState = chunk.SelectMany(g => g).Any(t => t.Translation.Length > 0) ? ProposalItemStates.Pending : ProposalItemStates.Unsupported,
            }),
        ];
    }

    private static string Shorten(string text) => text.Length <= 512 ? text : text[..512];
}
