namespace UMBFY.Umbraco.ContentGuard.WhereUsed;

public sealed record WhereUsedSourceMetadata(
    Guid Key,
    WhereUsedSourceKind Kind,
    string Name,
    string? ContentTypeAlias,
    WhereUsedSourceState State,
    IReadOnlyDictionary<string, string> PropertyNamesByAlias,
    bool VariesByCulture = false,
    IReadOnlySet<string>? AvailableCultures = null,
    IReadOnlySet<string>? PublishedCultures = null);
