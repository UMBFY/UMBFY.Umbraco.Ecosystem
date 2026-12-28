namespace UMBFY.Umbraco.ContentStudio.Discovery.Models;

/// <summary>Schema-aware capability of one property. Never invents serialization for unsupported editors.</summary>
public sealed class PropertyCapability
{
    /// <summary>Umbraco property type key. Empty when unknown (legacy fixtures).</summary>
    public Guid Key { get; init; }

    public required string Alias { get; init; }

    public required string Name { get; init; }

    /// <summary>The help text under the field, when the site has one.</summary>
    public string? Description { get; init; }

    public required Guid DataTypeKey { get; init; }

    /// <summary>Data type update stamp used in binding fingerprints when available.</summary>
    public DateTimeOffset? DataTypeUpdatedUtc { get; init; }

    public required string PropertyEditorAlias { get; init; }

    public required string Kind { get; init; }

    public required bool Supported { get; init; }

    public string? UnsupportedReason { get; init; }

    public bool Mandatory { get; init; }

    public string? ValidationRegExp { get; init; }

    public string? Variations { get; init; }

    public PropertyEditorConstraints? Constraints { get; init; }
}

/// <summary>Configured constraints discovered from the data type, when Umbraco exposes them.</summary>
public sealed class PropertyEditorConstraints
{
    public int? Min { get; init; }

    public int? Max { get; init; }

    public int? MaxChars { get; init; }

    public bool? Multiple { get; init; }

    public IReadOnlyList<string>? AllowedValues { get; init; }

    public IReadOnlyList<string>? AllowedContentTypeAliases { get; init; }

    /// <summary>For a picker that can be set up for several kinds of node: whether it picks pages.</summary>
    public bool? PicksPages { get; init; }
}
