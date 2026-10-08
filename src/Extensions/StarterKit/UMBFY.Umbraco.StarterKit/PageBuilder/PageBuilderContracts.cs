namespace UMBFY.Umbraco.StarterKit.PageBuilder;

/// <summary>
/// Page composition contract for later Block Grid / page builder phases.
/// </summary>
public interface IPageComposition
{
    string TemplateId { get; }

    IReadOnlyList<string> ComponentIds { get; }
}

/// <summary>
/// Page template contract.
/// </summary>
public interface IPageTemplate
{
    string Id { get; }

    string Name { get; }

    string SchemaVersion { get; }
}

/// <summary>
/// Explicit boundary for future Umbraco Block Grid integration.
/// SK-00 does not register Block Grid element types.
/// </summary>
public interface IBlockGridIntegrationBoundary
{
    /// <summary>
    /// Maps a Starter Kit component id to an Umbraco Block Grid element alias when implemented.
    /// </summary>
    string? TryMapComponentToElementAlias(string componentId);
}
