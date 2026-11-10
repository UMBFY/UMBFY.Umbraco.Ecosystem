using UMBFY.Umbraco.Shared.Feedback;
using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.Hub.Api.Models;

public sealed class HubSupportOptionsResponseModel
{
    public HubSupportPackageOptionResponseModel[] Packages { get; init; } = [];

    public string[] FeedbackTypes { get; init; } =
    [
        nameof(UmbfyFeedbackType.Bug),
        nameof(UmbfyFeedbackType.FeatureRequest),
        nameof(UmbfyFeedbackType.GeneralFeedback),
        nameof(UmbfyFeedbackType.DocumentationIssue),
    ];

    public string[] Severities { get; init; } =
    [
        nameof(UmbfyFeedbackSeverity.Low),
        nameof(UmbfyFeedbackSeverity.Medium),
        nameof(UmbfyFeedbackSeverity.High),
        nameof(UmbfyFeedbackSeverity.Critical),
    ];

    public string[] Categories { get; init; } =
    [
        nameof(UmbfyFeedbackCategory.Usability),
        nameof(UmbfyFeedbackCategory.Performance),
        nameof(UmbfyFeedbackCategory.Documentation),
        nameof(UmbfyFeedbackCategory.Support),
        nameof(UmbfyFeedbackCategory.Feature),
        nameof(UmbfyFeedbackCategory.Other),
    ];

    public bool CanSubmitFeedback { get; init; }

    public bool CanViewSubmissions { get; init; }

    public bool CanIncludeDiagnostics { get; init; }

    /// <summary>"Also send this report to UMBFY" can be offered (site not connected, option on).</summary>
    public bool CanSendToUmbfy { get; init; }

    public string[] AvailableActions { get; init; } =
    [
        "ReportIssue",
        "RequestFeature",
        "Feedback",
        "Rate",
        "MySubmissions",
    ];
}

public sealed class HubSupportPackageOptionResponseModel
{
    public required string PackageId { get; init; }

    public required string Name { get; init; }

    public string? Version { get; init; }

    public string? DocumentationUrl { get; init; }

    public bool DiagnosticsAvailable { get; init; }

    public static HubSupportPackageOptionResponseModel From(UmbfyPackageInfo package, bool diagnosticsAvailable) =>
        new()
        {
            PackageId = package.Id,
            Name = package.Name,
            Version = package.Version,
            DocumentationUrl = package.DocumentationUrl,
            DiagnosticsAvailable = diagnosticsAvailable,
        };
}

public sealed class HubFeedbackSubmitRequestModel
{
    public string Type { get; init; } = nameof(UmbfyFeedbackType.GeneralFeedback);

    public string? PackageId { get; init; }

    public string? Title { get; init; }

    public string? Description { get; init; }

    public string? StepsToReproduce { get; init; }

    public string? ExpectedBehavior { get; init; }

    public string? ActualBehavior { get; init; }

    public string? Severity { get; init; }

    public string? Category { get; init; }

    public string? DocumentationUrl { get; init; }

    public string? SuggestedCorrection { get; init; }

    public string? ProblemUseCase { get; init; }

    public string? ProposedImprovement { get; init; }

    public string? ExpectedBenefit { get; init; }

    public bool IncludeDiagnostics { get; init; }

    public int? OptionalRatingStars { get; init; }

    /// <summary>Also send this report to UMBFY (site not connected). See <c>UmbfyFeedbackSubmitRequest.SendToUmbfy</c>.</summary>
    public bool SendToUmbfy { get; init; }

    /// <summary>Optional reply address for that send.</summary>
    public string? ContactEmail { get; init; }
}

public sealed class HubFeedbackResponseModel
{
    public Guid Id { get; init; }

    public string Type { get; init; } = string.Empty;

    public string? PackageId { get; init; }

    public string? PackageVersion { get; init; }

    public string Title { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public string? StepsToReproduce { get; init; }

    public string? ExpectedBehavior { get; init; }

    public string? ActualBehavior { get; init; }

    public string? Severity { get; init; }

    public string? Category { get; init; }

    public string? DocumentationUrl { get; init; }

    public string? SuggestedCorrection { get; init; }

    public string? ProblemUseCase { get; init; }

    public string? ProposedImprovement { get; init; }

    public string? ExpectedBenefit { get; init; }

    public DateTimeOffset CreatedUtc { get; init; }

    public DateTimeOffset? UpdatedUtc { get; init; }

    public string Status { get; init; } = string.Empty;

    public bool IncludeDiagnostics { get; init; }

    public string? DiagnosticsSnapshotJson { get; init; }

    public HubFeedbackEnvironmentResponseModel? Environment { get; init; }

    public HubFeedbackAttachmentResponseModel[] Attachments { get; init; } = [];

    public int? OptionalRatingStars { get; init; }

    public string? SubmissionMode { get; init; }

    public string? SubmissionMessage { get; init; }

    public static HubFeedbackResponseModel From(
        UmbfyFeedbackSubmission submission,
        string? submissionMode = null,
        string? submissionMessage = null) =>
        new()
        {
            Id = submission.Id,
            Type = submission.Type.ToString(),
            PackageId = submission.PackageId,
            PackageVersion = submission.PackageVersion,
            Title = submission.Title,
            Description = submission.Description,
            StepsToReproduce = submission.StepsToReproduce,
            ExpectedBehavior = submission.ExpectedBehavior,
            ActualBehavior = submission.ActualBehavior,
            Severity = submission.Severity?.ToString(),
            Category = submission.Category?.ToString(),
            DocumentationUrl = submission.DocumentationUrl,
            SuggestedCorrection = submission.SuggestedCorrection,
            ProblemUseCase = submission.ProblemUseCase,
            ProposedImprovement = submission.ProposedImprovement,
            ExpectedBenefit = submission.ExpectedBenefit,
            CreatedUtc = submission.CreatedUtc,
            UpdatedUtc = submission.UpdatedUtc,
            Status = submission.Status.ToString(),
            IncludeDiagnostics = submission.IncludeDiagnostics,
            DiagnosticsSnapshotJson = submission.DiagnosticsSnapshotJson,
            Environment = submission.Environment is null
                ? null
                : new HubFeedbackEnvironmentResponseModel
                {
                    UmbracoVersion = submission.Environment.UmbracoVersion,
                    DotnetVersion = submission.Environment.DotnetVersion,
                    HubVersion = submission.Environment.HubVersion,
                    OsDescription = submission.Environment.OsDescription,
                    InstalledPackages = submission.Environment.InstalledPackages.ToArray(),
                },
            Attachments = submission.Attachments.Select(attachment => new HubFeedbackAttachmentResponseModel
            {
                Id = attachment.Id,
                FileName = attachment.FileName,
                ContentType = attachment.ContentType,
                SizeBytes = attachment.SizeBytes,
            }).ToArray(),
            OptionalRatingStars = submission.OptionalRatingStars,
            SubmissionMode = submissionMode,
            SubmissionMessage = submissionMessage,
        };
}

public sealed class HubFeedbackEnvironmentResponseModel
{
    public string? UmbracoVersion { get; init; }

    public string? DotnetVersion { get; init; }

    public string? HubVersion { get; init; }

    public string? OsDescription { get; init; }

    public string[] InstalledPackages { get; init; } = [];
}

public sealed class HubFeedbackAttachmentResponseModel
{
    public required string Id { get; init; }

    public required string FileName { get; init; }

    public required string ContentType { get; init; }

    public long SizeBytes { get; init; }
}

public sealed class HubFeedbackListResponseModel
{
    public HubFeedbackResponseModel[] Items { get; init; } = [];

    public int Total { get; init; }

    public int Skip { get; init; }

    public int Take { get; init; }
}

public sealed class HubRatingResponseModel
{
    public required string PackageId { get; init; }

    public bool NotRated { get; init; }

    public int? Stars { get; init; }

    public string? Comment { get; init; }

    public DateTimeOffset? UpdatedUtc { get; init; }

    public string? SubmissionMode { get; init; }

    public string? SubmissionMessage { get; init; }
}

public sealed class HubRatingSaveRequestModel
{
    public int Stars { get; init; }

    public string? Comment { get; init; }
}

public sealed class HubDiagnosticsListResponseModel
{
    public HubDiagnosticsSnapshotResponseModel[] Items { get; init; } = [];
}

public sealed class HubDiagnosticsSnapshotResponseModel
{
    public required string PackageId { get; init; }

    public string? PackageName { get; init; }

    public DateTimeOffset GeneratedUtc { get; init; }

    public string Disclaimer { get; init; } = string.Empty;

    public HubDiagnosticsEntryResponseModel[] Entries { get; init; } = [];
}

public sealed class HubDiagnosticsEntryResponseModel
{
    public required string Key { get; init; }

    public required string Label { get; init; }

    public required string Value { get; init; }
}
