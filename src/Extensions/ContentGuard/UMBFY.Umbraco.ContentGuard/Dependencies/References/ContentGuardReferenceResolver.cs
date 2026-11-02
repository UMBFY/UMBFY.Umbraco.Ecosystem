using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using Umbraco.Cms.Core;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

/// <summary>
/// Proves reference candidates according to an explicit trust model:
/// <list type="bullet">
/// <item><description>Authoritative UDIs retain typed edges even when the target is currently missing (broken-reference detection).</description></item>
/// <item><description>Explicit custom/specialized candidates with <see cref="ReferenceCandidate.KnownTargetKey"/> are trusted as provided.</description></item>
/// <item><description>Generic heuristic GUID candidates (e.g. JSON <c>contentKey</c>/<c>mediaKey</c>) must verify the expected target kind via <see cref="IReferenceTargetCatalog"/>.</description></item>
/// </list>
/// </summary>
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
        // Specialized / custom providers that already proved a target.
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
            ReferenceIdentityKind.Udi => ResolveAuthoritativeUdi(candidate),
            ReferenceIdentityKind.Guid => ResolveGenericGuid(candidate),
            _ => null,
        };
    }

    /// <summary>
    /// Document/media UDIs are authoritative typed identities. Missing targets are retained so
    /// Content Guard can surface broken references (same semantics as built-in scanners).
    /// </summary>
    private static ResolvedReference? ResolveAuthoritativeUdi(ReferenceCandidate candidate)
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

    /// <summary>
    /// Generic named GUID heuristics require live catalog verification of the expected kind.
    /// A contentKey that only exists as Media (or nowhere) does not become a Content edge.
    /// </summary>
    private ResolvedReference? ResolveGenericGuid(ReferenceCandidate candidate)
    {
        if (!Guid.TryParse(candidate.RawIdentity, out var key) || key == Guid.Empty)
            return null;

        if (candidate.Confidence < ReferenceConfidence.High)
            return null;

        return candidate.TargetHint switch
        {
            ReferenceTargetHint.Content when _catalog.ContentExists(key)
                => new ResolvedReference(key, DependencyTargetKind.Content, DependencyType.ContentReference, candidate),
            ReferenceTargetHint.Media when _catalog.MediaExists(key)
                => new ResolvedReference(key, DependencyTargetKind.Media, DependencyType.MediaReference, candidate),
            _ => null,
        };
    }

    private static DependencyTargetKind MapHint(ReferenceTargetHint hint) =>
        hint == ReferenceTargetHint.Media ? DependencyTargetKind.Media : DependencyTargetKind.Content;
}
