using UMBFY.Umbraco.ContentStudio.Discovery.Models;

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
                    "Nested composition is planned in later M4 milestones; M4.1 only catalogues structure."),
            _ => (PropertyGenerationClass.HumanInputRequired,
                "Supported editor requires human configuration in M4.1."),
        };
    }
}
