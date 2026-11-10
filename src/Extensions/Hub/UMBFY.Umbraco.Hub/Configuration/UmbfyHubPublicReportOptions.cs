namespace UMBFY.Umbraco.Hub.Configuration;

/// <summary>
/// "Also send this report to UMBFY" for websites that are not connected (<c>UMBFY:Hub:PublicReports</c>). The editor
/// chooses it per report; nothing is sent otherwise. A site owner can turn the option off for everyone.
/// </summary>
public sealed class UmbfyHubPublicReportOptions
{
    public const string SectionName = "UMBFY:Hub:PublicReports";

    /// <summary>The public UMBFY API that receives reports from websites that are not connected.</summary>
    public const string DefaultEndpoint = "https://api.umbfy.com/";

    /// <summary>When false, the option is not offered and nothing is ever sent. Default true.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Base URL of the UMBFY API (https only).</summary>
    public string Endpoint { get; set; } = DefaultEndpoint;

    /// <summary>HTTP timeout in seconds (1–60). Default 15.</summary>
    public int TimeoutSeconds { get; set; } = 15;
}
