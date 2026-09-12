using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

/// <summary>Foundation product catalog entry (UMBFY source of truth).</summary>
public sealed class Product
{
    public Guid Id { get; set; }

    public required string Sku { get; set; }

    public required string Code { get; set; }

    public required string Name { get; set; }

    public string? Description { get; set; }

    public ProductCatalogStatus Status { get; set; } = ProductCatalogStatus.Draft;

    public string? PackageId { get; set; }

    public string? DocumentationUrl { get; set; }

    public string? IconUrl { get; set; }

    public int SortOrder { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }
}
