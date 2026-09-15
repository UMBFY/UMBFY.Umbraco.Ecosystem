namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

/// <summary>
/// Test/legacy helper that treats every non-empty key as existing for both Content and Media.
/// Do not use in production — it cannot enforce kind-correct generic GUID verification.
/// Prefer <see cref="UmbracoReferenceTargetCatalog"/> (or a test double with known keys).
/// </summary>
public sealed class PassthroughReferenceTargetCatalog : IReferenceTargetCatalog
{
    public bool ContentExists(Guid key) => key != Guid.Empty;
    public bool MediaExists(Guid key) => key != Guid.Empty;
}
