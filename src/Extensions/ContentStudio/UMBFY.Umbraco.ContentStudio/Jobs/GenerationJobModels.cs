namespace UMBFY.Umbraco.ContentStudio.Jobs;

/// <summary>Masked job view returned by the Management API. Never includes prompts, credentials or raw provider output.</summary>
public sealed class GenerationJobView
{
    public required Guid Id { get; init; }
    public required string State { get; init; }
    public required int Revision { get; init; }
    public required Guid SiteRootKey { get; init; }
    public required Guid ContentKey { get; init; }
    public required string Culture { get; init; }
    public required string ScopeKind { get; init; }
    public required string JobType { get; init; }
    public required IReadOnlyList<string> RequestedRoles { get; init; }
    public required Guid RequestedByPrincipalKey { get; init; }
    public required Guid ProviderConnectionId { get; init; }
    public required string ProviderId { get; init; }
    public required string ModelId { get; init; }
    public required string IdempotencyKey { get; init; }
    public required int AttemptCount { get; init; }
    public required int MaxAttempts { get; init; }
    public required bool CancelRequested { get; init; }
    public string? FailureKind { get; init; }
    public string? FailureMessage { get; init; }
    public required int EstimatedUsage { get; init; }
    public required int ActualUsage { get; init; }
    public required bool UsageEstimated { get; init; }
    public required Guid CorrelationId { get; init; }
    /// <summary>Validated proposal id when Completed; otherwise empty.</summary>
    public required Guid ProposalId { get; init; }
    public required DateTime CreatedUtc { get; init; }
    public DateTime? StartedUtc { get; init; }
    public DateTime? CompletedUtc { get; init; }
    public int Priority { get; init; }

    /// <summary>The connection and model in use, as people know them. Empty for a job from before this was stored.</summary>
    public string AiName { get; init; } = string.Empty;

    /// <summary>The models that did not finish the job because their limit was reached.</summary>
    public IReadOnlyList<string> SwitchedFrom { get; init; } = [];
    public required DateTime ExpiresUtc { get; init; }
}

public sealed class GenerationJobListView
{
    public required IReadOnlyList<GenerationJobView> Items { get; init; }
    public required int Total { get; init; }
    public required int Skip { get; init; }
    public required int Take { get; init; }
}

public sealed class GenerationJobSubmitRequest
{
    public Guid SiteRootKey { get; set; }
    public Guid ContentKey { get; set; }
    public string? Culture { get; set; }
    public string? Segment { get; set; }
    public string ScopeKind { get; set; } = "Improve";
    public string JobType { get; set; } = "generate-fields";
    public IReadOnlyList<string>? RequestedRoles { get; set; }
    public Guid ProviderConnectionId { get; set; }
    public string? ProviderId { get; set; }
    public string? ModelId { get; set; }
    public string? ContentVersionId { get; set; }
    public DateTime? ContentUpdateUtc { get; set; }
    public string? SchemaFingerprint { get; set; }
    public int MappingRevision { get; set; }
    public string? IdempotencyKey { get; set; }
    public int? EstimatedUsage { get; set; }
    /// <summary>Optional editorial brief (customer content). Capped; never logged.</summary>
    public string? Brief { get; set; }
    /// <summary>Bound estimate confirmation (not a credential). Required when <see cref="GenerationJobEstimate.RequiresConfirmation"/>.</summary>
    public string? ConfirmationBound { get; set; }

    /// <summary>When true, resolve Active business profile context when assigned and consented (default false for legacy clients).</summary>
    public bool IncludeBusinessContext { get; set; }

    public string? GenerationObjective { get; set; }

    public IReadOnlyList<Guid>? ExcludedKnowledgeSourceIds { get; set; }

    public string? AudienceHint { get; set; }

    /// <summary>Set by the server only.</summary>
    internal int Priority { get; set; } = GenerationJobPriorities.Interactive;
}

public sealed class GenerationJobEstimate
{
    public required int EstimatedUsage { get; init; }
    public required bool RequiresConfirmation { get; init; }

    /// <summary>The connections and models that continue, in this order, when a limit is reached.</summary>
    public IReadOnlyList<string> ContinuesWith { get; init; } = [];
    public required string ConfirmationBound { get; init; }
    public required DateTime ExpiresUtc { get; init; }
}

public class GenerationJobServiceException : Exception
{
    public GenerationJobServiceException(string message) : base(message)
    {
    }
}

public sealed class GenerationJobDisabledException : GenerationJobServiceException
{
    public GenerationJobDisabledException()
        : base("Generation jobs are disabled for this deployment.")
    {
    }
}

public sealed class GenerationJobValidationException : GenerationJobServiceException
{
    public GenerationJobValidationException(string message) : base(message)
    {
    }
}

public sealed class GenerationJobCapException : GenerationJobServiceException
{
    public GenerationJobCapException(string message) : base(message)
    {
    }
}

public sealed class GenerationJobNotFoundException : GenerationJobServiceException
{
    public GenerationJobNotFoundException()
        : base("Generation job was not found.")
    {
    }
}
