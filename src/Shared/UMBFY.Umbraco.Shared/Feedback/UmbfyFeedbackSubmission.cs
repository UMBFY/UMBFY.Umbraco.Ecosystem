namespace UMBFY.Umbraco.Shared.Feedback;

/// <summary>Immutable local feedback submission record.</summary>
public sealed class UmbfyFeedbackSubmission
{
    public required Guid Id { get; init; }

    public required UmbfyFeedbackType Type { get; init; }

    public string? PackageId { get; init; }

    public string? PackageVersion { get; init; }

    public required string Title { get; init; }

    public required string Description { get; init; }

    public string? StepsToReproduce { get; init; }

    public string? ExpectedBehavior { get; init; }

    public string? ActualBehavior { get; init; }

    public UmbfyFeedbackSeverity? Severity { get; init; }

    public UmbfyFeedbackCategory? Category { get; init; }

    public string? DocumentationUrl { get; init; }

    public string? SuggestedCorrection { get; init; }

    public string? ProblemUseCase { get; init; }

    public string? ProposedImprovement { get; init; }

    public string? ExpectedBenefit { get; init; }

    public required DateTimeOffset CreatedUtc { get; init; }

    public DateTimeOffset? UpdatedUtc { get; init; }

    public required UmbfyFeedbackStatus Status { get; init; }

    public string? LocalUserKey { get; init; }

    public bool IncludeDiagnostics { get; init; }

    public string? DiagnosticsSnapshotJson { get; init; }

    public UmbfyFeedbackEnvironmentMetadata? Environment { get; init; }

    public IReadOnlyList<UmbfyFeedbackAttachmentMetadata> Attachments { get; init; } = [];

    public int? OptionalRatingStars { get; init; }

    public Guid? RemoteSubmissionId { get; init; }

    public string? LastSyncError { get; init; }

    public int RetryCount { get; init; }

    public DateTimeOffset? NextRetryUtc { get; init; }

    public UmbfyFeedbackSubmission WithStatus(UmbfyFeedbackStatus status, DateTimeOffset? updatedUtc = null) =>
        Copy(status: status, updatedUtc: updatedUtc ?? DateTimeOffset.UtcNow);

    public UmbfyFeedbackSubmission WithAttachments(IReadOnlyList<UmbfyFeedbackAttachmentMetadata> attachments) =>
        Copy(attachments: attachments, updatedUtc: DateTimeOffset.UtcNow);

    public UmbfyFeedbackSubmission WithSyncState(
        UmbfyFeedbackStatus status,
        Guid? remoteSubmissionId,
        string? lastSyncError,
        int retryCount,
        DateTimeOffset? nextRetryUtc,
        DateTimeOffset? updatedUtc = null) =>
        Copy(
            status: status,
            remoteSubmissionId: remoteSubmissionId,
            lastSyncError: lastSyncError,
            retryCount: retryCount,
            nextRetryUtc: nextRetryUtc,
            clearNextRetry: nextRetryUtc is null,
            updatedUtc: updatedUtc ?? DateTimeOffset.UtcNow);

    private UmbfyFeedbackSubmission Copy(
        UmbfyFeedbackStatus? status = null,
        IReadOnlyList<UmbfyFeedbackAttachmentMetadata>? attachments = null,
        Guid? remoteSubmissionId = null,
        bool replaceRemote = false,
        string? lastSyncError = null,
        bool replaceLastSyncError = false,
        int? retryCount = null,
        DateTimeOffset? nextRetryUtc = null,
        bool clearNextRetry = false,
        DateTimeOffset? updatedUtc = null)
    {
        // WithSyncState always passes replace flags via dedicated overload path below.
        return new UmbfyFeedbackSubmission
        {
            Id = Id,
            Type = Type,
            PackageId = PackageId,
            PackageVersion = PackageVersion,
            Title = Title,
            Description = Description,
            StepsToReproduce = StepsToReproduce,
            ExpectedBehavior = ExpectedBehavior,
            ActualBehavior = ActualBehavior,
            Severity = Severity,
            Category = Category,
            DocumentationUrl = DocumentationUrl,
            SuggestedCorrection = SuggestedCorrection,
            ProblemUseCase = ProblemUseCase,
            ProposedImprovement = ProposedImprovement,
            ExpectedBenefit = ExpectedBenefit,
            CreatedUtc = CreatedUtc,
            UpdatedUtc = updatedUtc ?? UpdatedUtc,
            Status = status ?? Status,
            LocalUserKey = LocalUserKey,
            IncludeDiagnostics = IncludeDiagnostics,
            DiagnosticsSnapshotJson = DiagnosticsSnapshotJson,
            Environment = Environment,
            Attachments = attachments ?? Attachments,
            OptionalRatingStars = OptionalRatingStars,
            RemoteSubmissionId = replaceRemote ? remoteSubmissionId : remoteSubmissionId ?? RemoteSubmissionId,
            LastSyncError = replaceLastSyncError ? lastSyncError : lastSyncError ?? LastSyncError,
            RetryCount = retryCount ?? RetryCount,
            NextRetryUtc = clearNextRetry ? null : nextRetryUtc ?? NextRetryUtc,
        };
    }

    private UmbfyFeedbackSubmission Copy(
        UmbfyFeedbackStatus status,
        Guid? remoteSubmissionId,
        string? lastSyncError,
        int retryCount,
        DateTimeOffset? nextRetryUtc,
        bool clearNextRetry,
        DateTimeOffset updatedUtc) =>
        new()
        {
            Id = Id,
            Type = Type,
            PackageId = PackageId,
            PackageVersion = PackageVersion,
            Title = Title,
            Description = Description,
            StepsToReproduce = StepsToReproduce,
            ExpectedBehavior = ExpectedBehavior,
            ActualBehavior = ActualBehavior,
            Severity = Severity,
            Category = Category,
            DocumentationUrl = DocumentationUrl,
            SuggestedCorrection = SuggestedCorrection,
            ProblemUseCase = ProblemUseCase,
            ProposedImprovement = ProposedImprovement,
            ExpectedBenefit = ExpectedBenefit,
            CreatedUtc = CreatedUtc,
            UpdatedUtc = updatedUtc,
            Status = status,
            LocalUserKey = LocalUserKey,
            IncludeDiagnostics = IncludeDiagnostics,
            DiagnosticsSnapshotJson = DiagnosticsSnapshotJson,
            Environment = Environment,
            Attachments = Attachments,
            OptionalRatingStars = OptionalRatingStars,
            RemoteSubmissionId = remoteSubmissionId,
            LastSyncError = lastSyncError,
            RetryCount = retryCount,
            NextRetryUtc = clearNextRetry ? null : nextRetryUtc,
        };
}
