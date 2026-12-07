using UMBFY.Umbraco.PropertyRules.Domain.Rules;
using UMBFY.Umbraco.PropertyRules.Domain.Schema;
using UMBFY.Umbraco.PropertyRules.Domain.ValueNormalization;
using UMBFY.Umbraco.PropertyRules.Internal;

namespace UMBFY.Umbraco.PropertyRules.Evaluation;

/// <summary>
/// A lookup that resolves a rule's property *key* to a value held by *alias*.
/// <para>
/// Rules reference properties by stable key (ADR-0019 D5) while content values — in a
/// document, and in a block's <c>values</c> array — are keyed by alias. This translates
/// between the two using the content type's schema, which is also how a renamed property
/// keeps resolving.
/// </para>
/// </summary>
public sealed class SchemaPropertyValueLookup : IPropertyValueLookup
{
    private readonly ContentTypeSchema _schema;
    private readonly Func<string, object?> _valueByAlias;
    private readonly IPropertyValueLookup? _blockSettings;

    /// <summary>Creates the lookup.</summary>
    /// <param name="schema">Schema of the dataset's content type.</param>
    /// <param name="valueByAlias">Reads a raw value for a property alias.</param>
    /// <param name="blockSettings">
    /// Lookup for the current block's settings dataset, when there is one. Conditions scoped
    /// to <see cref="PropertyScope.CurrentBlockSettings"/> resolve against it; outside a
    /// block, or on a block with no settings type, they resolve to empty.
    /// </param>
    public SchemaPropertyValueLookup(
        ContentTypeSchema schema,
        Func<string, object?> valueByAlias,
        IPropertyValueLookup? blockSettings = null)
    {
        _schema = Guard.NotNull(schema);
        _valueByAlias = Guard.NotNull(valueByAlias);
        _blockSettings = blockSettings;
    }

    /// <inheritdoc />
    public NormalizedValue GetValue(PropertyReference reference)
    {
        Guard.NotNull(reference);

        if (reference.Scope == PropertyScope.CurrentBlockSettings)
        {
            return _blockSettings?.GetValue(AsElementScope(reference))
                ?? NormalizedValue.Empty;
        }

        PropertyDefinition? property = _schema.Find(reference.PropertyKey);
        return property is null
            ? NormalizedValue.Empty
            : ValueNormalizer.Normalize(_valueByAlias(property.Alias));
    }

    /// <inheritdoc />
    public bool HasProperty(PropertyReference reference)
    {
        Guard.NotNull(reference);

        return reference.Scope == PropertyScope.CurrentBlockSettings
            ? _blockSettings?.HasProperty(AsElementScope(reference)) ?? false
            : _schema.Find(reference.PropertyKey) is not null;
    }

    /// <summary>
    /// Re-scopes a block-settings reference to the settings dataset's own terms. Inside the
    /// settings lookup the property is an ordinary element property, so forwarding the
    /// original scope would recurse.
    /// </summary>
    private static PropertyReference AsElementScope(PropertyReference reference) =>
        new(reference.PropertyKey, reference.Alias, PropertyScope.CurrentElement);
}
