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

    public UmbfyFeedbackSubmission WithStatus(UmbfyFeedbackStatus status, DateTimeOffset? updatedUtc = null) =>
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
            UpdatedUtc = updatedUtc ?? DateTimeOffset.UtcNow,
            Status = status,
            LocalUserKey = LocalUserKey,
            IncludeDiagnostics = IncludeDiagnostics,
            DiagnosticsSnapshotJson = DiagnosticsSnapshotJson,
            Environment = Environment,
            Attachments = Attachments,
            OptionalRatingStars = OptionalRatingStars,
        };

    public UmbfyFeedbackSubmission WithAttachments(IReadOnlyList<UmbfyFeedbackAttachmentMetadata> attachments) =>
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
            UpdatedUtc = DateTimeOffset.UtcNow,
            Status = Status,
            LocalUserKey = LocalUserKey,
            IncludeDiagnostics = IncludeDiagnostics,
            DiagnosticsSnapshotJson = DiagnosticsSnapshotJson,
            Environment = Environment,
            Attachments = attachments,
            OptionalRatingStars = OptionalRatingStars,
        };
}
