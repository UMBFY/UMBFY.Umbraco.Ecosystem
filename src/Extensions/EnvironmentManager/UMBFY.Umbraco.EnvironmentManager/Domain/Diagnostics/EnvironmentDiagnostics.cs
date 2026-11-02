namespace UMBFY.Umbraco.EnvironmentManager.Domain.Diagnostics;

/// <summary>Per-environment diagnostic capability flags and last-probe messages.</summary>
public sealed class EnvironmentDiagnostics
{
    public EnvironmentDiagnostics(
        Guid environmentId,
        DiagnosticCheck connection,
        DiagnosticCheck authentication,
        DiagnosticCheck identity,
        DiagnosticCheck protocol,
        DiagnosticCheck snapshot,
        DiagnosticCheck promotion,
        DiagnosticCheck verification,
        DiagnosticCheck recovery,
        IReadOnlyList<string> discoveredCapabilities,
        IReadOnlyList<string> localCapabilities)
    {
        EnvironmentId = environmentId;
        Connection = connection;
        Authentication = authentication;
        Identity = identity;
        Protocol = protocol;
        Snapshot = snapshot;
        Promotion = promotion;
        Verification = verification;
        Recovery = recovery;
        DiscoveredCapabilities = (discoveredCapabilities ?? Array.Empty<string>()).ToArray();
        LocalCapabilities = (localCapabilities ?? Array.Empty<string>()).ToArray();
    }

    public Guid EnvironmentId { get; }
    public DiagnosticCheck Connection { get; }
    public DiagnosticCheck Authentication { get; }
    public DiagnosticCheck Identity { get; }
    public DiagnosticCheck Protocol { get; }
    public DiagnosticCheck Snapshot { get; }
    public DiagnosticCheck Promotion { get; }
    public DiagnosticCheck Verification { get; }
    public DiagnosticCheck Recovery { get; }
    public IReadOnlyList<string> DiscoveredCapabilities { get; }
    public IReadOnlyList<string> LocalCapabilities { get; }
}

public sealed class DiagnosticCheck
{
    public DiagnosticCheck(bool available, string status, string? message = null)
    {
        Available = available;
        Status = status ?? string.Empty;
        Message = string.IsNullOrWhiteSpace(message) ? null : message.Trim();
    }

    public bool Available { get; }
    public string Status { get; }
    public string? Message { get; }
}
