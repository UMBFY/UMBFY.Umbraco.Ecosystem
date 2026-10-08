using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact;

/// <summary>An explicit destructive structural change within a finding.</summary>
public sealed class DestructiveChange
{
    public DestructiveChange(string code, string description, string? evidencePath = null)
    {
        Code = Ensure.NotEmpty(code, nameof(code));
        Description = Ensure.NotEmpty(description, nameof(description));
        EvidencePath = evidencePath;
    }

    public string Code { get; }
    public string Description { get; }
    public string? EvidencePath { get; }
}
