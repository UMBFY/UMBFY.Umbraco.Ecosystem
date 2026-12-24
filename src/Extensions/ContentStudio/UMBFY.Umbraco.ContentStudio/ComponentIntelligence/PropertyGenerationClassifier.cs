using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.PageContent;

namespace UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

/// <summary>
/// Classifies discovered properties for future generation/composition. Kit-agnostic; never guesses
/// serialization for unsupported editors.
/// </summary>
public static class PropertyGenerationClassifier
{
    public static (string GenerationClass, string Reason) Classify(PropertyCapability property)
    {
        ArgumentNullException.ThrowIfNull(property);

        if (!property.Supported
            || property.Kind is PropertyEditorKind.Unsupported or PropertyEditorKind.Unknown)
        {
            return (
                PropertyGenerationClass.Unsupported,
                property.UnsupportedReason
                ?? "Editor is unsupported; Content Studio will not invent serialization.");
        }

        // Page writing leaves these to a person, so the overview must not promise that AI fills them.
        if (property.Kind is PropertyEditorKind.ShortText or PropertyEditorKind.LongText)
        {
            if (PageContentFieldPlanner.IsAltTextAlias(property.Alias))
                return (PropertyGenerationClass.HumanInputRequired, "Describes a picture, so it is written when the picture is chosen.");
            if (PageContentFieldPlanner.IsTechnical(property.Alias))
                return (PropertyGenerationClass.HumanInputRequired, "Holds an address, a code or a setting, not text for a reader.");
        }

        return property.Kind switch
        {
            PropertyEditorKind.ShortText or PropertyEditorKind.LongText or PropertyEditorKind.RichText
                => (PropertyGenerationClass.AiGeneratable,
                    "Textual editor suitable for schema-driven AI generation with human review."),
            PropertyEditorKind.Boolean or PropertyEditorKind.Numeric or PropertyEditorKind.DateTime
                or PropertyEditorKind.Dropdown or PropertyEditorKind.CheckboxList
                => (PropertyGenerationClass.DeterministicallyConfigurable,
                    "Value can be chosen from configuration or typed constraints without free-form AI prose."),
            PropertyEditorKind.ContentPicker or PropertyEditorKind.MediaPicker or PropertyEditorKind.MultiUrlPicker
                => (PropertyGenerationClass.ReferenceSelectionRequired,
                    "Requires selecting an existing content, media or link reference."),
            PropertyEditorKind.BlockGrid or PropertyEditorKind.BlockList
                => (PropertyGenerationClass.HumanInputRequired,
                    "The items of a list inside a block are written with the block; deeper lists are left for an editor."),
            _ => (PropertyGenerationClass.HumanInputRequired,
                "An editor chooses this value."),
        };
    }
}
