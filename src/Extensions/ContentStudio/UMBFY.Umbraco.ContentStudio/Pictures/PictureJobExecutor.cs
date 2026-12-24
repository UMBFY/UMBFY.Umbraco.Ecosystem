using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Ai.Egress;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Knowledge;
using UMBFY.Umbraco.ContentStudio.PageContent;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Pictures;

/// <summary>
/// Makes one picture from the reviewer's description and keeps it privately until someone approves it. Never writes to
/// the media library.
/// </summary>
public sealed class PictureJobExecutor : IGenerationJobExecutor
{
    public const string ItemRole = "generated-picture";
    public const string ItemEditorKind = "GeneratedPicture";

    private const int MaxAttempts = 2;

    private readonly IContentStudioAiProviderRegistry _providers;
    private readonly IGeneratedPictureStore _pictures;
    private readonly IProposalStore _proposals;
    private readonly IKnowledgeExtractionUserResolver _users;
    private readonly IContentStudioAccessService _access;
    private readonly BusinessDiscoveryAuthorizationGuard _authorization;
    private readonly PageContentExecutionGate _gate;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _options;
    private readonly ILogger<PictureJobExecutor> _logger;

    public PictureJobExecutor(
        IContentStudioAiProviderRegistry providers,
        IGeneratedPictureStore pictures,
        IProposalStore proposals,
        IKnowledgeExtractionUserResolver users,
        IContentStudioAccessService access,
        BusinessDiscoveryAuthorizationGuard authorization,
        PageContentExecutionGate gate,
        IOptionsMonitor<ContentStudioAiJobsOptions> options,
        ILogger<PictureJobExecutor> logger)
    {
        _providers = providers ?? throw new ArgumentNullException(nameof(providers));
        _pictures = pictures ?? throw new ArgumentNullException(nameof(pictures));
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
            return await GenerateAsync(job, usage, cancellationToken).ConfigureAwait(false);
        }
        catch (PageContentGateException ex)
        {
            return usage.Failed(ex.FailureKind, ex.Message);
        }
    }

    internal static PictureJobContext? ReadContext(GenerationJobDto job)
    {
        try
        {
            return JsonSerializer.Deserialize<PictureJobContext>(job.JobContextJson);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<GenerationJobExecutionResult> GenerateAsync(GenerationJobDto job, AiJobUsage usage, CancellationToken cancellationToken)
    {
        if (job.CancelRequestedUtc is not null)
            return usage.Failed(GenerationJobFailureKinds.Cancelled, "Cancel observed before execution.");
        if (string.IsNullOrWhiteSpace(job.LeaseOwner) || ReadContext(job) is not { } context)
            return usage.Failed(GenerationJobFailureKinds.ExecutorFailed, "The picture request is missing from the job.");
        if (await _users.ResolveAsync(job.RequestedByPrincipalKey, cancellationToken).ConfigureAwait(false) is not { } requester)
            return usage.Failed(GenerationJobFailureKinds.PermissionLost, "Requesting user is no longer available.");
        if (_providers.FindProvider(job.ProviderId) is not { } provider)
            return usage.Failed(GenerationJobFailureKinds.CredentialRemoved, "AI provider package is not installed.");
        if (provider is not IAiImageGenerator generator)
            return usage.Failed(GenerationJobFailureKinds.ProviderConfiguration, "The selected provider cannot make pictures.");

        AiImageGenerationResult answer = await CallAsync(job, context, requester, generator, cancellationToken).ConfigureAwait(false);
        usage.Add(answer);
        if (PictureFormat.Detect(answer.Content) is not { } mediaType)
            return usage.Failed(GenerationJobFailureKinds.ValidationFailed, "The AI service did not return a usable picture.");

        ContentStudioAiJobsOptions options = _options.CurrentValue;
        DateTime now = DateTime.UtcNow;
        await _pictures.SaveAsync(
                new GeneratedPictureDto
                {
                    JobId = job.Id,
                    PlanProposalId = context.PlanProposalId,
                    SectionId = context.SectionId,
                    Slot = context.Slot,
                    Description = context.Description,
                    MediaType = mediaType,
                    Content = answer.Content,
                    CreatedUtc = now,
                    ExpiresUtc = now.AddDays(Math.Min(options.EffectiveRetentionDays, GeneratedPictureService.RetentionDays)),
                },
                cancellationToken)
            .ConfigureAwait(false);

        if (await JobProposalWriter.TrySaveAsync(
                    _proposals,
                    job,
                    [
                        new ProposalItemDto
                        {
                            Role = ItemRole,
                            PropertyAlias = "picture",
                            EditorKind = ItemEditorKind,
                            ProposedValue = context.Description,
                            ItemState = ProposalItemStates.Pending,
                        },
                    ],
                    PicturePrompt.Version,
                    job.SchemaFingerprint,
                    $"picture;plan={context.PlanProposalId:N};bytes={answer.Content.Length}",
                    usage,
                    options.EffectiveRetentionDays,
                    cancellationToken)
                .ConfigureAwait(false))
        {
            return usage.Succeeded(job.ProposalId);
        }

        // Another worker may own the job now and store its own picture, so this one is left to expire. It is not shown
        // until its job has completed.
        return usage.Failed(GenerationJobFailureKinds.WorkerShutdown, "The job lost its lease before the picture was stored.");
    }

    private async Task<AiImageGenerationResult> CallAsync(
        GenerationJobDto job,
        PictureJobContext context,
        IUser requester,
        IAiImageGenerator generator,
        CancellationToken cancellationToken)
    {
        for (int attempt = 1; ; attempt++)
        {
            if (!await _access.CanUpdateAsync(requester, job.ContentKey, cancellationToken).ConfigureAwait(false))
                throw new PageContentGateException(GenerationJobFailureKinds.PermissionLost, "Update permission was revoked for the parent page.");
            if (!await _authorization.HasConsentForAsync(job, AiConsentDataCategory.BriefText, cancellationToken).ConfigureAwait(false))
            {
                throw new PageContentGateException(
                    GenerationJobFailureKinds.BlockedByPolicy,
                    "The AI connection may not receive text entered by editors. Grant consent for briefs under AI connections first.");
            }

            AiResolvedConnection connection = await _gate
                .ResolveConnectionAsync(job, context.ConnectionFingerprint, cancellationToken)
                .ConfigureAwait(false);
            TimeSpan limit = _options.CurrentValue.RequestTimeout;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(limit);
            try
            {
                return await generator.GenerateImageAsync(
                        connection,
                        new AiImageGenerationRequest(
                            job.CorrelationId.ToString("D"), PicturePrompt.Build(context.Description, context.Shape), context.Shape, limit),
                        timeout.Token)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // Not repeated: the service may still finish and charge for the picture.
                throw new PageContentGateException(GenerationJobFailureKinds.ExecutorFailed, "The AI service did not return a picture in time.");
            }
            catch (AiProviderException ex)
            {
                _logger.LogWarning(ex, "Provider failure in picture job {JobId}, attempt {Attempt}, kind {Kind}.", job.Id, attempt, ex.Error.Kind);
                if (ex.Error.Retryable && attempt < MaxAttempts)
                    continue;
                throw new PageContentGateException(
                    ex.Error.Kind is AiProviderErrorKind.Configuration or AiProviderErrorKind.InvalidRequest
                        ? GenerationJobFailureKinds.ProviderConfiguration
                        : GenerationJobFailureKinds.ExecutorFailed,
                    AiErrorSanitizer.Sanitize(ex.Error.SanitizedMessage));
            }
        }
    }
}
