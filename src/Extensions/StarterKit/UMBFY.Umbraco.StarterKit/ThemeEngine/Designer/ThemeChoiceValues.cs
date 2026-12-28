using System.Text.Json;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>
/// The form a theme's dropdown values are stored in. <c>Umbraco.DropDown.Flexible</c> holds a pick as a one-item
/// JSON array (<c>["rounded"]</c>); a bare <c>rounded</c> renders, but the backoffice cannot read it and drops it
/// the next time the theme is saved. Everything that writes theme values goes through here. Reading accepts both
/// forms (<see cref="ThemeRecipeProjection.UnwrapChoices"/>).
/// </summary>
internal static class ThemeChoiceValues
{
    /// <summary>A value as the native property <paramref name="alias"/> stores it.</summary>
    public static string? ToStored(string alias, string? value) =>
        NativeThemeProperties.TryGet(alias)?.Kind == NativeThemeValueKind.Choice ? ToStored(value) : value;

    /// <summary>A dropdown's pick as a one-item array. Empty values and arrays are returned unchanged.</summary>
    public static string? ToStored(string? value) =>
        string.IsNullOrWhiteSpace(value) || value.TrimStart().StartsWith('[')
            ? value
            : JsonSerializer.Serialize(new[] { value.Trim() });

    /// <summary>
    /// Puts every dropdown value of a theme, and of the styles in its collections, in the stored form. Goes by the
    /// editor each property actually uses, so a field a site moved to a text box keeps its text. Returns whether
    /// anything changed; a second run changes nothing.
    /// </summary>
    public static bool Normalize(IContent theme, Func<Guid, IContentTypeComposition?> elementType)
    {
        bool changed = false;
        foreach (IProperty property in theme.Properties.Where(p => NativeThemeProperties.Aliases.Contains(p.Alias)).ToArray())
        {
            if (theme.GetValue(property.Alias)?.ToString() is not { } current)
            {
                continue;
            }

            string? stored = IsDropdown(property.PropertyType.PropertyEditorAlias)
                ? ToStored(current)
                : NativeThemeProperties.TryGet(property.Alias)!.Kind == NativeThemeValueKind.Collection
                    ? NormalizeBlocks(current, (type, alias) => IsDropdown(
                        elementType(type)?.CompositionPropertyTypes.FirstOrDefault(p => p.Alias == alias)?.PropertyEditorAlias))
                    : current;

            if (!string.Equals(stored, current, StringComparison.Ordinal))
            {
                theme.SetValue(property.Alias, stored);
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>
    /// The same for the entries of a block value, where Umbraco keeps the array as JSON text. Returns the value
    /// unchanged when nothing needs it or it is not block JSON.
    /// </summary>
    internal static string NormalizeBlocks(string json, Func<Guid, string, bool> isDropdown)
    {
        JsonObject? root;
        try
        {
            root = JsonNode.Parse(json) as JsonObject;
        }
        catch (JsonException)
        {
            return json;
        }

        bool changed = false;
        foreach (JsonObject entry in (root?["contentData"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if (!Guid.TryParse(Text(entry["contentTypeKey"]), out Guid type))
            {
                continue;
            }

            foreach (JsonObject field in (entry["values"] as JsonArray ?? []).OfType<JsonObject>())
            {
                if (Text(field["alias"]) is not { } alias || Text(field["value"]) is not { } value || !isDropdown(type, alias))
                {
                    continue;
                }

                string? stored = ToStored(value);
                if (!string.Equals(stored, value, StringComparison.Ordinal))
                {
                    field["value"] = stored;
                    changed = true;
                }
            }
        }

        return changed ? root!.ToJsonString() : json;
    }

    private static bool IsDropdown(string? editorAlias) =>
        editorAlias is Constants.PropertyEditors.Aliases.DropDownListFlexible or SectionSurfaceColourEditor.EditorAlias;

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue(out string? text) ? text : null;
}
