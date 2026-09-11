using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class CatalogPackage
{
    public required string PackageId { get; set; }

    public required string Name { get; set; }

    public string? Description { get; set; }

    public string? LatestStableVersion { get; set; }

    public string? DocumentationUrl { get; set; }

    public CatalogPackageStatus Status { get; set; } = CatalogPackageStatus.Active;

    public string? SupportedUmbracoVersions { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }
}
