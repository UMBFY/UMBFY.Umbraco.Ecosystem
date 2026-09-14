namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

public sealed class PassthroughReferenceTargetCatalog : IReferenceTargetCatalog
{
    public bool ContentExists(Guid key) => key != Guid.Empty;
    public bool MediaExists(Guid key) => key != Guid.Empty;
}
