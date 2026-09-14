namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

public interface IContentGuardReferenceResolver
{
    ResolvedReference? Resolve(ReferenceCandidate candidate, PropertyReferenceContext context);
}
