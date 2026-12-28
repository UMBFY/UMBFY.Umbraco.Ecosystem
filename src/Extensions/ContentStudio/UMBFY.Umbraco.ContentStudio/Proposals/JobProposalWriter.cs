using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Proposals;

/// <summary>What the AI calls of one job used, and the job results that report it.</summary>
internal sealed class AiJobUsage
{
    public int Input { get; private set; }
    public int Output { get; private set; }
    public int Calls { get; private set; }
    public bool Estimated { get; private set; }
    public string? ModelUsed { get; private set; }

    public void Add(AiStructuredGenerationResult answer) => Add(answer.Usage, answer.ModelUsed);

    public void Add(AiImageGenerationResult answer) => Add(answer.Usage, answer.ModelUsed);

    private void Add(AiUsageReport used, string? model)
    {
        Input += used.InputTokens ?? 0;
        Output += used.OutputTokens ?? 0;
        Estimated |= used.Estimated;
        ModelUsed = model;
        Calls++;
    }

    public GenerationJobExecutionResult Succeeded(Guid proposalId) => new()
    {
        Succeeded = true,
        ProposalId = proposalId,
        AlreadyCompleted = true,
        InputTokens = Input,
        OutputTokens = Output,
        UsageEstimated = Estimated,
    };

    public GenerationJobExecutionResult Failed(string kind, string message) => new()
    {
        Succeeded = false,
        FailureKind = kind,
        FailureMessageScrubbed = message.Length <= 512 ? message : message[..512],
        ProposalId = Guid.Empty,
        InputTokens = Input,
        OutputTokens = Output,
        UsageEstimated = Estimated,
    };
}

/// <summary>Stores a job's result as a proposal to review, and completes the job in the same transaction.</summary>
internal static class JobProposalWriter
{
    /// <remarks>
    /// The caller fills in what the items contain. Ids, order and shared columns are set here. Pass <c>applied</c> when
    /// the result is in use already and needs no review.
    /// </remarks>
    public static Task<bool> TrySaveAsync(
        IProposalStore proposals,
        GenerationJobDto job,
        IReadOnlyList<ProposalItemDto> items,
        string promptVersion,
        string schemaFingerprint,
        string auditDetail,
        AiJobUsage usage,
        int retentionDays,
        CancellationToken cancellationToken,
        Guid supersedes = default,
        bool applied = false)
    {
        DateTime now = DateTime.UtcNow;
        Guid proposalId = Guid.NewGuid();
        string modelId = string.IsNullOrWhiteSpace(usage.ModelUsed) ? job.ModelId ?? string.Empty : usage.ModelUsed;
        for (int i = 0; i < items.Count; i++)
        {
            ProposalItemDto item = items[i];
            item.Id = Guid.NewGuid();
            item.ProposalId = proposalId;
            item.Culture = job.Culture;
            item.BindingFingerprint = schemaFingerprint;
            item.BeforeValueHash = GenerationOutputValidator.HashValue(null);
            item.BeforeValue = string.Empty;
            item.SortOrder = i;
        }

        job.ProposalId = proposalId;
        job.ActualTokens = usage.Input + usage.Output;
        job.UsageEstimated = usage.Estimated;
        job.CompletedUtc = now;
        job.PromptTemplateVersion = promptVersion;
        job.SchemaFingerprint = schemaFingerprint;

        return proposals.TryCreateReadyForReviewAndCompleteJobAsync(
            new ProposalDto
            {
                Id = proposalId,
                JobId = job.Id,
                State = applied ? ProposalStates.Applied : ProposalStates.ReadyForReview,
                Revision = 1,
                SiteRootKey = job.SiteRootKey,
                ContentKey = job.ContentKey,
                Culture = job.Culture,
                Segment = job.Segment,
                ContentVersionId = job.ContentVersionId,
                ContentUpdateUtc = job.ContentUpdateUtc,
                SchemaFingerprint = schemaFingerprint,
                MappingRevision = job.MappingRevision,
                PromptTemplateVersion = promptVersion,
                ProviderId = job.ProviderId,
                ModelId = modelId,
                SupersedesProposalId = supersedes,
                CorrelationId = job.CorrelationId,
                CreatedUtc = now,
                UpdatedUtc = now,
                ExpiresUtc = now.AddDays(retentionDays),
            },
            items,
            job,
            job.LeaseOwner,
            job.Revision,
            new GenerationJobAuditDto
            {
                Id = Guid.NewGuid(),
                OccurredUtc = now,
                ActorKey = Guid.Empty,
                Action = GenerationJobAuditActions.JobCompleted,
                JobId = job.Id,
                CorrelationId = job.CorrelationId,
                Detail = $"proposal={proposalId:N};{auditDetail};calls={usage.Calls}",
            },
            new GenerationUsageDto
            {
                Id = Guid.NewGuid(),
                JobId = job.Id,
                AttemptNumber = job.AttemptCount,
                SiteRootKey = job.SiteRootKey,
                PrincipalKey = job.RequestedByPrincipalKey,
                DayUtc = now.Date,
                ProviderId = job.ProviderId,
                ModelId = modelId,
                InputTokens = usage.Input,
                OutputTokens = usage.Output,
                Estimated = usage.Estimated,
                CreatedUtc = now,
            },
            cancellationToken);
    }
}
