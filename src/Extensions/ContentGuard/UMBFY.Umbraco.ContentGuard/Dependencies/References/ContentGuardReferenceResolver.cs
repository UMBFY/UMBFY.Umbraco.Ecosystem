using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using Umbraco.Cms.Core;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

public sealed class ContentGuardReferenceResolver : IContentGuardReferenceResolver
{
    private readonly IReferenceTargetCatalog _catalog;
    private readonly ContentGuardReferenceOptions _options;

    public ContentGuardReferenceResolver(
        IReferenceTargetCatalog catalog,
        IOptions<ContentGuardReferenceOptions>? options = null)
    {
        _catalog = catalog;
        _options = options?.Value ?? new ContentGuardReferenceOptions();
    }

    public ResolvedReference? Resolve(ReferenceCandidate candidate, PropertyReferenceContext context)
    {
        if (candidate.KnownTargetKey is Guid known && known != Guid.Empty)
        {
            var kind = MapHint(candidate.KnownTargetKind ?? candidate.TargetHint);
            return new ResolvedReference(
                known,
                kind,
                kind == DependencyTargetKind.Media ? DependencyType.MediaReference : DependencyType.ContentReference,
                candidate);
        }

        if (candidate.Confidence < _options.MinimumConfidence)
            return null;

        return candidate.IdentityKind switch
        {
            ReferenceIdentityKind.Udi => ResolveUdi(candidate),
            ReferenceIdentityKind.Guid => ResolveGuid(candidate),
            _ => null,
        };
    }

    private static ResolvedReference? ResolveUdi(ReferenceCandidate candidate)
    {
        if (!UdiParser.TryParse(candidate.RawIdentity, out var udi) || udi is not GuidUdi guidUdi)
            return null;
        if (guidUdi.Guid == Guid.Empty)
            return null;

        if (string.Equals(guidUdi.EntityType, Constants.UdiEntityType.Media, StringComparison.OrdinalIgnoreCase))
            return new ResolvedReference(guidUdi.Guid, DependencyTargetKind.Media, DependencyType.MediaReference, candidate);

        if (string.Equals(guidUdi.EntityType, Constants.UdiEntityType.Document, StringComparison.OrdinalIgnoreCase)
            || string.Equals(guidUdi.EntityType, "content", StringComparison.OrdinalIgnoreCase))
            return new ResolvedReference(guidUdi.Guid, DependencyTargetKind.Content, DependencyType.ContentReference, candidate);

        return null;
    }

    private ResolvedReference? ResolveGuid(ReferenceCandidate candidate)
    {
        if (!Guid.TryParse(candidate.RawIdentity, out var key) || key == Guid.Empty)
            return null;

        // High-confidence named fields create edges without requiring a live catalog hit,
        // matching Content Picker scanner semantics (missing targets remain indexed).
        if (candidate.TargetHint == ReferenceTargetHint.Media && candidate.Confidence >= ReferenceConfidence.High)
            return new ResolvedReference(key, DependencyTargetKind.Media, DependencyType.MediaReference, candidate);

        if (candidate.TargetHint == ReferenceTargetHint.Content && candidate.Confidence >= ReferenceConfidence.High)
            return new ResolvedReference(key, DependencyTargetKind.Content, DependencyType.ContentReference, candidate);

        return null;
    }

    private static DependencyTargetKind MapHint(ReferenceTargetHint hint) =>
        hint == ReferenceTargetHint.Media ? DependencyTargetKind.Media : DependencyTargetKind.Content;
}
