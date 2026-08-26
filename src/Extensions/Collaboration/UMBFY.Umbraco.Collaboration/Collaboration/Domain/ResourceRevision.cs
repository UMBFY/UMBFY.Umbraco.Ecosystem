namespace UMBFY.Umbraco.Collaboration.Domain;

/// <summary>
/// Opaque, immutable collaboration revision token. Equality only — no ordering.
/// Does not carry content values or Umbraco-specific types.
/// </summary>
public sealed class ResourceRevision : IEquatable<ResourceRevision>
{
    public const int MaxValueLength = 64;

    private ResourceRevision(string value)
    {
        Value = value;
    }

    public string Value { get; }

    /// <summary>
    /// Creates a revision from a non-empty bounded token. Returns null when invalid.
    /// Never fabricates a revision from missing data.
    /// </summary>
    public static ResourceRevision? TryCreate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string trimmed = value.Trim();
        if (trimmed.Length > MaxValueLength)
        {
            return null;
        }

        return new ResourceRevision(trimmed);
    }

    public static ResourceRevision Create(string value)
    {
        ResourceRevision? revision = TryCreate(value);
        if (revision is null)
        {
            throw new ArgumentException("Revision token is required and must be bounded.", nameof(value));
        }

        return revision;
    }

    public bool Equals(ResourceRevision? other) =>
        other is not null && string.Equals(Value, other.Value, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is ResourceRevision other && Equals(other);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

    public override string ToString() => Value;

    public static bool operator ==(ResourceRevision? left, ResourceRevision? right) =>
        Equals(left, right);

    public static bool operator !=(ResourceRevision? left, ResourceRevision? right) =>
        !Equals(left, right);
}
