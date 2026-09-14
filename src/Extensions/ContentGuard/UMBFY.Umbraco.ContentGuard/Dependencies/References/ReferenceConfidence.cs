namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

/// <summary>
/// Confidence that discovered data is an Umbraco content/media reference.
/// Generic Low/Medium candidates never become dependency edges.
/// </summary>
public enum ReferenceConfidence
{
    Low = 0,
    Medium = 1,
    High = 2,
    Authoritative = 3,
}
