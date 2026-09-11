namespace UMBFY.Umbraco.Shared.Diagnostics;

/// <summary>Single non-secret diagnostics key/value for Hub display and feedback.</summary>
public sealed class UmbfyDiagnosticsEntry
{
    public required string Key { get; init; }

    public required string Label { get; init; }

    public required string Value { get; init; }

    public UmbfyDiagnosticsSensitivity Sensitivity { get; init; } = UmbfyDiagnosticsSensitivity.Public;
}
