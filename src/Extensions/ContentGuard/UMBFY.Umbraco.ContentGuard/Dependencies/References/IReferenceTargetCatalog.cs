namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

public interface IReferenceTargetCatalog
{
    bool ContentExists(Guid key);
    bool MediaExists(Guid key);
}
