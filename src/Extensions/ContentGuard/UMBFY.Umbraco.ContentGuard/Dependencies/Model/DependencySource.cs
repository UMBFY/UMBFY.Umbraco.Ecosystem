namespace UMBFY.Umbraco.ContentGuard.Dependencies.Model;

public sealed record DependencySource(
    Guid ContentKey,
    string PropertyAlias,
    string? Culture = null,
    string? Segment = null);
