namespace UMBFY.Ecosystem.Infrastructure.Options;

public sealed class EcosystemReleaseOptions
{
    public const string SectionName = "Ecosystem:Releases";

    /// <summary>CI/operator token for publishing release metadata. Empty disables endpoint.</summary>
    public string PublishToken { get; set; } = string.Empty;

    public bool EnableDemoReleaseSeed { get; set; }

    /// <summary>Hub/client cache hint in minutes for update evaluations.</summary>
    public int UpdateCacheMinutes { get; set; } = 180;
}
