namespace UMBFY.Umbraco.Shared.Ecosystem;

/// <summary>Optional remote Ecosystem client options. Disabled by default.</summary>
public sealed class UmbfyEcosystemOptions
{
    public const string SectionName = "UMBFY:Ecosystem";

    /// <summary>When false (default), only local persistence is used.</summary>
    public bool Enabled { get; set; }

    /// <summary>Optional HTTPS base URL for remote submission.</summary>
    public string? BaseUrl { get; set; }

    /// <summary>Bounded HTTP timeout in seconds. Default 15.</summary>
    public int TimeoutSeconds { get; set; } = 15;
}
