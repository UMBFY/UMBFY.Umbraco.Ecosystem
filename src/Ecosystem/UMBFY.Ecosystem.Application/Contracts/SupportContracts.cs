using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Application.Contracts;

public sealed class SupportSubmissionCreateRequest
{
    public required Guid ClientSubmissionId { get; init; }

    public string? PackageId { get; init; }

    public string? PackageVersion { get; init; }

    public SupportSubmissionType Type { get; init; }

    public required string Title { get; init; }

    public required string Description { get; init; }

    public SupportSeverity? Severity { get; init; }

    public bool DiagnosticsIncluded { get; init; }

    public string? DiagnosticsJson { get; init; }
}
