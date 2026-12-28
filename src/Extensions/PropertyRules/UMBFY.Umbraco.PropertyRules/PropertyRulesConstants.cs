namespace UMBFY.Umbraco.PropertyRules;

/// <summary>
/// Stable identifiers for the Property Rules package. Table names, route prefixes and the
/// package id are persistence and API contract: changing one is a breaking change.
/// </summary>
public static class PropertyRulesConstants
{
    /// <summary>Package id used by the migration plan. Never change.</summary>
    public const string PackageId = "UMBFY.Umbraco.PropertyRules";

    /// <summary>Human readable package title.</summary>
    public const string PackageTitle = "UMBFY Property Rules";

    /// <summary>Configuration section bound to <see cref="Configuration.PropertyRulesOptions"/>.</summary>
    public const string ConfigurationSection = "UMBFY:PropertyRules";

    /// <summary>Management API route prefix, appended to the backoffice management root.</summary>
    public const string ApiRoutePrefix = "umbfy/property-rules";

    /// <summary>Swagger / API explorer group name.</summary>
    public const string ApiGroupName = "UMBFY Property Rules";

    /// <summary>App_Plugins folder served from wwwroot.</summary>
    public const string AppPluginsFolder = "UMBFY.PropertyRules";

    /// <summary>Rule header table.</summary>
    public const string RulesTableName = "umbfyPropertyRules";

    /// <summary>Rule target table (one row per target property of a rule).</summary>
    public const string RuleTargetsTableName = "umbfyPropertyRuleTargets";

    /// <summary>Cache refresher id for distributed rule-cache invalidation.</summary>
    public static readonly Guid CacheRefresherId = new("b6f1d7c2-4a3e-4f58-9d21-0c7e5a8f1b40");

    /// <summary>
    /// Current rule specification schema version. Bumped only when the persisted or exported
    /// shape changes in a way older readers cannot interpret.
    /// </summary>
    public const int RuleSchemaVersion = 1;
}
