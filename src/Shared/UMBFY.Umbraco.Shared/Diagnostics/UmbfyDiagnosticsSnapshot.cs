namespace UMBFY.Umbraco.Shared.Diagnostics;

/// <summary>Sanitized diagnostics snapshot for a single package.</summary>
public sealed class UmbfyDiagnosticsSnapshot
{
    public const string DefaultDisclaimer = "No credentials or connection strings are included.";

    public required string PackageId { get; init; }

    public string? PackageName { get; init; }

    public required DateTimeOffset GeneratedUtc { get; init; }

    public IReadOnlyList<UmbfyDiagnosticsEntry> Entries { get; init; } = [];

    public string Disclaimer { get; init; } = DefaultDisclaimer;
}
