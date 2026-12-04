using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;

namespace UMBFY.Umbraco.ContentStudio.Health.Semantics;

/// <summary>Plausible editor kinds per semantic role. Validation failures are shown, never silently corrected.</summary>
public static class SemanticRoleCompatibility
{
    public static bool IsKnownRole(string role) =>
        SemanticRole.All.Contains(role, StringComparer.Ordinal);

    public static bool IsPropertyRole(string role) =>
        SemanticRole.PropertyRoles.Contains(role, StringComparer.Ordinal);

    public static bool IsKindPlausible(string role, string kind) =>
        role switch
        {
            SemanticRole.PageHeading or SemanticRole.SupportingHeading or SemanticRole.CtaText
                or SemanticRole.ImageAltText =>
                kind is PropertyEditorKind.ShortText or PropertyEditorKind.LongText,
            SemanticRole.MainContent =>
                kind is PropertyEditorKind.RichText or PropertyEditorKind.LongText or PropertyEditorKind.BlockGrid,
            SemanticRole.SeoTitle or SemanticRole.SocialTitle =>
                kind is PropertyEditorKind.ShortText or PropertyEditorKind.LongText or PropertyEditorKind.Unknown,
            SemanticRole.SeoDescription or SemanticRole.SocialDescription =>
                kind is PropertyEditorKind.LongText or PropertyEditorKind.ShortText or PropertyEditorKind.Unknown,
            SemanticRole.CanonicalUrl =>
                kind is PropertyEditorKind.ShortText or PropertyEditorKind.LongText or PropertyEditorKind.MultiUrlPicker
                    or PropertyEditorKind.Unknown,
            SemanticRole.Robots =>
                kind is PropertyEditorKind.Boolean or PropertyEditorKind.Dropdown or PropertyEditorKind.ShortText
                    or PropertyEditorKind.Unknown,
            SemanticRole.SocialImage => kind is PropertyEditorKind.MediaPicker,
            SemanticRole.CtaDestination =>
                kind is PropertyEditorKind.MultiUrlPicker or PropertyEditorKind.ContentPicker
                    or PropertyEditorKind.ShortText,
            _ => false,
        };
}
