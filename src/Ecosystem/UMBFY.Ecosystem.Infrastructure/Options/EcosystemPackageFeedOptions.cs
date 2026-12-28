namespace UMBFY.Ecosystem.Infrastructure.Options;

/// <summary>
/// Where the catalogue learns what has actually been published.
/// </summary>
/// <remarks>
/// The catalogue was a hardcoded list, which drifts the moment a package ships or is renamed: at the
/// time this was written it carried Hub, which is not on nuget.org, and omitted Shared, which is.
/// A feed cannot be wrong about what exists.
/// </remarks>
public sealed class EcosystemPackageFeedOptions
{
    public const string SectionName = "Ecosystem:PackageFeed";

    /// <summary>Off by default: a platform that cannot reach the feed should not keep trying.</summary>
    public bool Enabled { get; set; }

    /// <summary>The NuGet search service. The public gallery unless an organization mirrors it.</summary>
    public string SearchUrl { get; set; } = "https://azuresearch-usnc.nuget.org/query";

    /// <summary>
    /// Only packages whose id starts with this are considered, so a sync can never pull a stranger's
    /// package into the catalogue because its name happened to match.
    /// </summary>
    public string PackageIdPrefix { get; set; } = "UMBFY.Umbraco.";

    /// <summary>Include prereleases, so a package in preview is still visible to an operator.</summary>
    public bool IncludePrerelease { get; set; } = true;

    /// <summary>
    /// Create a draft product for a package that has none. Off by default: not every published
    /// package is something to sell -- UMBFY.Umbraco.Shared is a contracts library -- and the
    /// product form picks its package id from the synced list anyway, so making one by hand costs
    /// a click and cannot pick an id that no installation reports.
    /// </summary>
    public bool CreateDraftProducts { get; set; }

    /// <summary>How often the background sync runs. Published packages do not change by the minute.</summary>
    public TimeSpan Interval { get; set; } = TimeSpan.FromHours(6);
}
