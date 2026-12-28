using UMBFY.Umbraco.PropertyRules.Internal;

namespace UMBFY.Umbraco.PropertyRules.Domain.Rules;

/// <summary>
/// A reference to a property definition on a content type.
/// <para>
/// <see cref="PropertyKey"/> is the stable identity and the only field persistence and
/// import/export match on (ADR-0019 D5). <see cref="Alias"/> is carried for readability,
/// diagnostics and alias-fallback import, and is refreshed from the content type whenever a
/// rule is read, so a renamed property keeps working.
/// </para>
/// </summary>
public sealed record PropertyReference
{
    /// <summary>Creates a property reference.</summary>
    /// <param name="propertyKey">The property type key. Must not be empty.</param>
    /// <param name="alias">The property alias at the time the reference was written.</param>
    /// <param name="scope">Which dataset the reference resolves against.</param>
    public PropertyReference(Guid propertyKey, string alias, PropertyScope scope = PropertyScope.CurrentElement)
    {
        if (propertyKey == Guid.Empty)
        {
            throw new ArgumentException("A property reference requires a non-empty property key.", nameof(propertyKey));
        }

        PropertyKey = propertyKey;
        Alias = Guard.NotNullOrWhiteSpace(alias).Trim();
        Scope = scope;
    }

    /// <summary>Stable key of the property type.</summary>
    public Guid PropertyKey { get; }

    /// <summary>Property alias, for display and alias-fallback import only.</summary>
    public string Alias { get; init; }

    /// <summary>Dataset the reference resolves against.</summary>
    public PropertyScope Scope { get; }
}
