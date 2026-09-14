namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

public interface IContentGuardReferenceProvider
{
    int Priority { get; }
    string Alias { get; }
    bool CanHandle(PropertyReferenceContext context);
    ReferenceProviderResult Extract(PropertyReferenceContext context);
}
