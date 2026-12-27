using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Umbraco.Cms.Core.IO;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Validation;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Serialization;

namespace UMBFY.Umbraco.StarterKit.PropertyEditors;

/// <summary>
/// A dedicated, single-selection dropdown storage editor for dynamic section surfaces. Inherit Umbraco's
/// array schema and storage conversion so existing section scheme values require no content migration.
/// Unlike fixed dropdowns, validate the selection's grammar rather than membership in a finite list.
/// </summary>
[DataEditor(EditorAlias, ValueEditorIsReusable = true)]
public sealed class SectionSurfaceColourEditor(
    IDataValueEditorFactory dataValueEditorFactory,
    IIOHelper ioHelper,
    IConfigurationEditorJsonSerializer configurationEditorJsonSerializer)
    : DropDownFlexiblePropertyEditor(dataValueEditorFactory, ioHelper, configurationEditorJsonSerializer)
{
    public const string EditorAlias = "Umbfy.StarterKit.SectionSurfaceColour";

    protected override IDataValueEditor CreateValueEditor()
    {
        var editor = DataValueEditorFactory.Create<MultipleValueEditor>(Attribute ?? throw new InvalidOperationException("Missing section surface editor metadata."));
        editor.Validators.Clear();
        editor.Validators.Add(new SectionSurfaceColourValidator());
        return editor;
    }
}

internal sealed class SectionSurfaceColourValidator : IValueValidator
{
    public IEnumerable<ValidationResult> Validate(
        object? value, string? valueType, object? dataTypeConfiguration, PropertyValidationContext validationContext)
    {
        if (IsValid(value))
        {
            yield break;
        }

        yield return new ValidationResult("Select one theme colour, a valid HEX colour, or a shade of either.", ["value"]);
    }

    private static bool IsValid(object? value)
    {
        // Management API validation supplies a string array. ContentService publishing validates the
        // persisted JSON string instead; older importers may have written a scalar scheme id.
        if (value is null)
        {
            return true;
        }

        if (value is string raw)
        {
            if (string.IsNullOrWhiteSpace(raw) || SectionSurfaceColours.Normalize(raw) is not null)
            {
                return true;
            }

            try
            {
                using JsonDocument json = JsonDocument.Parse(raw);
                return IsValid(json.RootElement);
            }
            catch (JsonException)
            {
                return false;
            }
        }

        if (value is JsonElement element)
        {
            return element.ValueKind == JsonValueKind.Array &&
                (element.GetArrayLength() == 0 ||
                    (element.GetArrayLength() == 1 && element[0].ValueKind == JsonValueKind.String &&
                        SectionSurfaceColours.Normalize(element[0].GetString()) is not null));
        }

        if (value is IEnumerable<string> choices)
        {
            string[] selected = choices.ToArray();
            return selected.Length == 0 ||
                (selected.Length == 1 && SectionSurfaceColours.Normalize(selected[0]) is not null);
        }

        return false;
    }
}
