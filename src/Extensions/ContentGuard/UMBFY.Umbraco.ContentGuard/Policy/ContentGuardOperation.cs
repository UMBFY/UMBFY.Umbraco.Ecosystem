namespace UMBFY.Umbraco.ContentGuard.Policy;

/// <summary>
/// Distinguishes confirmation tickets across Content Guard operations.
/// A Safe Delete ticket must never authorize Publish Guard and vice versa.
/// </summary>
public enum ContentGuardOperation
{
    SafeDelete = 0,
    Publish = 1,
}
