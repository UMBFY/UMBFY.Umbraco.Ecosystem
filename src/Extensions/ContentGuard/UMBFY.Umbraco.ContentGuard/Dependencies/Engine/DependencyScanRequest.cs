namespace UMBFY.Umbraco.ContentGuard.Dependencies.Engine;

public sealed record DependencyScanValue(string? Culture, object? Value);

public sealed record DependencyScanProperty(
    string Alias,
    string PropertyEditorAlias,
    IReadOnlyList<DependencyScanValue> Values,
    bool VariesByCulture = false);

public sealed record DependencyScanRequest(
    Guid ContentKey,
    IReadOnlyList<DependencyScanProperty> Properties);
