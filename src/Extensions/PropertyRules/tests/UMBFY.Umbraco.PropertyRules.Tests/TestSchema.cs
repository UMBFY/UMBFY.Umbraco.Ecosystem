using UMBFY.Umbraco.PropertyRules.Domain.Schema;

namespace UMBFY.Umbraco.PropertyRules.Tests;

/// <summary>Builds the Journey Card schema from the acceptance scenario.</summary>
internal static class TestSchema
{
    internal static Guid Key(string alias) => FixtureLoader.KeyForAlias(alias);

    internal static PropertyDefinition Property(
        string alias,
        string editorAlias,
        bool mandatory = false,
        bool variesByCulture = false,
        bool inherited = false) => new()
        {
            Key = Key(alias),
            Alias = alias,
            Name = alias,
            EditorAlias = editorAlias,
            IsMandatory = mandatory,
            VariesByCulture = variesByCulture,
            IsInherited = inherited,
            GroupName = "Content",
        };

    /// <summary>The Journey Card Element Type from the specification's acceptance scenario.</summary>
    internal static ContentTypeSchema JourneyCard(params PropertyDefinition[] overrides)
    {
        var properties = new List<PropertyDefinition>
        {
            Property("title", "Umbraco.TextBox"),
            Property("description", "Umbraco.RichText"),
            Property("displayLink", "Umbraco.TrueFalse"),
            Property("link", "Umbraco.MultiUrlPicker"),
            Property("linkTitle", "Umbraco.TextBox"),
            Property("linkIcon", "Umbraco.MediaPicker3"),
        };

        foreach (PropertyDefinition replacement in overrides)
        {
            properties.RemoveAll(property => property.Key == replacement.Key);
            properties.Add(replacement);
        }

        return new ContentTypeSchema
        {
            Key = Key("journeyCard"),
            Alias = "journeyCard",
            Name = "Journey Card",
            IsElement = true,
            Properties = properties,
        };
    }
}
