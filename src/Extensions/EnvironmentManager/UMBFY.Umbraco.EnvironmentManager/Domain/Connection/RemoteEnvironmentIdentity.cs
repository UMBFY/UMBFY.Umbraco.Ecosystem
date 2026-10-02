using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Connection;

/// <summary>
/// Logical identity advertised by a remote Environment Manager installation.
/// Distinct from local registration GUID and from the endpoint URL.
/// </summary>
public sealed class RemoteEnvironmentIdentity
{
    public RemoteEnvironmentIdentity(
        string value,
        EnvironmentType? reportedType = null,
        string? displayName = null)
    {
        Value = Ensure.NotEmpty(value, nameof(value));
        if (Value.Length > 128)
        {
            throw new ArgumentException("Remote identity must be 128 characters or fewer.", nameof(value));
        }

        ReportedType = reportedType;
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim();
    }

    public string Value { get; }

    public EnvironmentType? ReportedType { get; }

    public string? DisplayName { get; }

    public bool Matches(string? expected) =>
        !string.IsNullOrWhiteSpace(expected)
        && string.Equals(Value, expected.Trim(), StringComparison.Ordinal);
}
