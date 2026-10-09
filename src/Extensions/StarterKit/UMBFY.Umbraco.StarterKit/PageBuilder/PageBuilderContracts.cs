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
/// Explicit boundary for Umbraco Block Grid integration (SK-05).
/// Maps UMBFY component ids to content/settings Element Type aliases.
/// </summary>
public interface IBlockGridIntegrationBoundary
{
    /// <summary>
    /// Maps a Starter Kit component id to an Umbraco Block Grid content element alias.
    /// </summary>
    string? TryMapComponentToElementAlias(string componentId);

    /// <summary>
    /// Maps a Starter Kit component id to an Umbraco Block Grid settings element alias.
    /// </summary>
    string? TryMapComponentToSettingsAlias(string componentId);

    /// <summary>
    /// Maps an Umbraco content Element Type alias back to a Starter Kit component id.
    /// </summary>
    string? TryMapElementAliasToComponentId(string elementAlias);
}
