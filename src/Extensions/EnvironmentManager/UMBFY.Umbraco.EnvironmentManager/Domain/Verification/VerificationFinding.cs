using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Verification;

public sealed class VerificationFinding
{
    public VerificationFinding(
        string code,
        VerificationFindingSeverity severity,
        SnapshotItemKind? kind,
        string? identity,
        string? expected,
        string? observed,
        string? fieldPath,
        string message,
        IReadOnlyList<string>? evidence = null)
    {
        Code = Ensure.NotEmpty(code, nameof(code));
        Severity = severity;
        Kind = kind;
        Identity = string.IsNullOrWhiteSpace(identity) ? null : identity.Trim();
        Expected = string.IsNullOrWhiteSpace(expected) ? null : expected.Trim();
        Observed = string.IsNullOrWhiteSpace(observed) ? null : observed.Trim();
        FieldPath = string.IsNullOrWhiteSpace(fieldPath) ? null : fieldPath.Trim();
        Message = Ensure.NotEmpty(message, nameof(message));
        Evidence = (evidence ?? Array.Empty<string>()).ToArray();
    }

    public string Code { get; }
    public VerificationFindingSeverity Severity { get; }
    public SnapshotItemKind? Kind { get; }
    public string? Identity { get; }
    public string? Expected { get; }
    public string? Observed { get; }
    public string? FieldPath { get; }
    public string Message { get; }
    public IReadOnlyList<string> Evidence { get; }
}
