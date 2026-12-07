using UMBFY.Umbraco.PropertyRules.Domain.Rules;
using UMBFY.Umbraco.PropertyRules.Domain.ValueNormalization;

namespace UMBFY.Umbraco.PropertyRules.Evaluation;

/// <summary>
/// Supplies the current value of a source property for one dataset — a document variant,
/// a block element instance, or a block's settings instance.
/// <para>
/// The evaluation engine never reaches for content itself, which is what keeps it
/// side-effect free and testable without an Umbraco host.
/// </para>
/// </summary>
public interface IPropertyValueLookup
{
    /// <summary>
    /// Returns the normalized value of a property in this dataset, or
    /// <see cref="NormalizedValue.Empty"/> when the property is absent.
    /// </summary>
    NormalizedValue GetValue(PropertyReference reference);

    /// <summary>
    /// True when the dataset's content type actually declares this property. Lets the
    /// engine distinguish "empty" from "missing", and report the latter as a diagnostic
    /// rather than quietly treating it as empty.
    /// </summary>
    bool HasProperty(PropertyReference reference);
}

/// <summary>A lookup over a prepared dictionary. Used by tests, previews and the contract fixtures.</summary>
public sealed class DictionaryPropertyValueLookup : IPropertyValueLookup
{
    private readonly IReadOnlyDictionary<Guid, object?> _values;

    /// <summary>Creates a lookup over raw values keyed by property key.</summary>
    public DictionaryPropertyValueLookup(IReadOnlyDictionary<Guid, object?> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        _values = values;
    }

    /// <inheritdoc />
    public NormalizedValue GetValue(PropertyReference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        return _values.TryGetValue(reference.PropertyKey, out object? raw)
            ? ValueNormalizer.Normalize(raw)
            : NormalizedValue.Empty;
    }

    /// <inheritdoc />
    public bool HasProperty(PropertyReference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        return _values.ContainsKey(reference.PropertyKey);
    }
}
