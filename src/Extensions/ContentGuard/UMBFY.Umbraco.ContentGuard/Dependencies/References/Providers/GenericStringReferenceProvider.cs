using Umbraco.Cms.Core;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.References.Providers;

public sealed class GenericStringReferenceProvider : IContentGuardReferenceProvider
{
    public int Priority => ContentGuardReferencePriorities.GenericString;
    public string Alias => "UMBFY.ContentGuard.GenericString";

    public bool CanHandle(PropertyReferenceContext context) =>
        context.RawValue is string s
        && s.TrimStart().StartsWith("umb://", StringComparison.OrdinalIgnoreCase);

    public ReferenceProviderResult Extract(PropertyReferenceContext context)
    {
        if (context.RawValue is not string raw)
            return ReferenceProviderResult.NotHandled;

        var text = raw.Trim();
        if (!UdiParser.TryParse(text, out var udi) || udi is not GuidUdi guidUdi || guidUdi.Guid == Guid.Empty)
            return ReferenceProviderResult.NotHandled;

        ReferenceTargetHint hint;
        if (string.Equals(guidUdi.EntityType, Constants.UdiEntityType.Media, StringComparison.OrdinalIgnoreCase))
            hint = ReferenceTargetHint.Media;
        else if (string.Equals(guidUdi.EntityType, Constants.UdiEntityType.Document, StringComparison.OrdinalIgnoreCase)
                 || string.Equals(guidUdi.EntityType, "content", StringComparison.OrdinalIgnoreCase))
            hint = ReferenceTargetHint.Content;
        else
            return ReferenceProviderResult.NotHandled;

        return ReferenceProviderResult.Supplemental([
            new ReferenceCandidate(
                text,
                ReferenceIdentityKind.Udi,
                hint,
                "$",
                ReferenceConfidence.Authoritative,
                Alias),
        ]);
    }
}
