namespace UMBFY.Umbraco.PropertyRules.Domain.Schema;

/// <summary>
/// A property *definition* on a content type — not a content value. This is what the
/// property picker lists and what the validator checks rule references against.
/// </summary>
public sealed record PropertyDefinition
{
    /// <summary>Stable property type key.</summary>
    public required Guid Key { get; init; }

    /// <summary>Property alias.</summary>
    public required string Alias { get; init; }

    /// <summary>Editor-facing name.</summary>
    public required string Name { get; init; }

    /// <summary>Property description, shown in the picker.</summary>
    public string? Description { get; init; }

    /// <summary>Property editor UI alias, e.g. <c>Umb.PropertyEditorUi.Toggle</c>.</summary>
    public string? EditorUiAlias { get; init; }

    /// <summary>Property editor schema alias, e.g. <c>Umbraco.TrueFalse</c>.</summary>
    public required string EditorAlias { get; init; }

    /// <summary>Icon of the data type, for the picker.</summary>
    public string? Icon { get; init; }

    /// <summary>Tab or group the property belongs to, for grouping in the picker.</summary>
    public string? GroupName { get; init; }

    /// <summary>Group alias.</summary>
    public string? GroupAlias { get; init; }

    /// <summary>Sort order inside the group.</summary>
    public int SortOrder { get; init; }

    /// <summary>
    /// True when the content type itself marks the property mandatory. A conditional
    /// "optional" action cannot relax this, so the validator warns about the combination
    /// rather than letting the administrator believe it works.
    /// </summary>
    public bool IsMandatory { get; init; }

    /// <summary>True when the property varies by culture.</summary>
    public bool VariesByCulture { get; init; }

    /// <summary>True when the property varies by segment.</summary>
    public bool VariesBySegment { get; init; }

    /// <summary>
    /// True when the property comes from a composition rather than being declared on the
    /// content type directly. Shown in the picker so an administrator understands why a
    /// property appears on several types.
    /// </summary>
    public bool IsInherited { get; init; }

    /// <summary>Alias of the content type that declares the property.</summary>
    public string? DeclaringContentTypeAlias { get; init; }
}

/// <summary>A content type and the properties a rule may reference.</summary>
public sealed record ContentTypeSchema
{
    /// <summary>Content type key.</summary>
    public required Guid Key { get; init; }

    /// <summary>Content type alias.</summary>
    public required string Alias { get; init; }

    /// <summary>Content type name.</summary>
    public required string Name { get; init; }

    /// <summary>Content type icon.</summary>
    public string? Icon { get; init; }

    /// <summary>True for an Element Type (a type usable inside Block List / Block Grid).</summary>
    public bool IsElement { get; init; }

    /// <summary>True when the content type varies by culture.</summary>
    public bool VariesByCulture { get; init; }

    /// <summary>Properties, including inherited ones, in group then sort order.</summary>
    public IReadOnlyList<PropertyDefinition> Properties { get; init; } = Array.Empty<PropertyDefinition>();

    /// <summary>Finds a property by key.</summary>
    public PropertyDefinition? Find(Guid key) =>
        Properties.FirstOrDefault(property => property.Key == key);

    /// <summary>Finds a property by alias, case-insensitively. Used only for alias-fallback import.</summary>
    public PropertyDefinition? FindByAlias(string alias) =>
        Properties.FirstOrDefault(property =>
            string.Equals(property.Alias, alias, StringComparison.OrdinalIgnoreCase));
}
