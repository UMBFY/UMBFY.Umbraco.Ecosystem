namespace UMBFY.Ecosystem.Domain.Entities;

/// <summary>Foundation product catalog entry (no enforcement).</summary>
public sealed class Product
{
    public Guid Id { get; set; }

    public required string Sku { get; set; }

    public required string Name { get; set; }

    public string? Description { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }
}
