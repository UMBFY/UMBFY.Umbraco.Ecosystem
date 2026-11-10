namespace UMBFY.Ecosystem.Domain.Entities;

/// <summary>
/// The latest anonymous usage report of one website that opted in ("Share anonymous usage statistics"). Keyed by a
/// random id the site generated; no domain, organisation or content. A site that turns the option off and on again
/// gets a new id.
/// </summary>
public sealed class AnonymousUsageReport
{
    public Guid AnonymousId { get; set; }

    public string? UmbracoVersion { get; set; }

    public string? HubVersion { get; set; }

    /// <summary>Production, Staging, Development or Unknown.</summary>
    public required string Environment { get; set; }

    /// <summary>UMBFY packages as a JSON array of <c>{ "id", "version" }</c>.</summary>
    public required string PackagesJson { get; set; }

    public DateTimeOffset FirstSeenUtc { get; set; }

    public DateTimeOffset LastSeenUtc { get; set; }

    public int ReportCount { get; set; }
}
