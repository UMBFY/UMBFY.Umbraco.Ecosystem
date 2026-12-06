namespace UMBFY.Umbraco.PropertyRules.Configuration;

/// <summary>
/// Optional configuration, bound from <c>UMBFY:PropertyRules</c>. Every value has a
/// production-safe default, so the package needs no appsettings entry to work.
/// </summary>
public sealed class PropertyRulesOptions
{
    /// <summary>
    /// Master switch. When false the runtime applies no rules and the publish validator
    /// stands down, but stored rules are untouched. Useful for isolating a problem on a
    /// live site without uninstalling.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Enforce conditional-required rules when content is published. Turning this off
    /// leaves the editor affordances in place but stops blocking publishes.
    /// </summary>
    public bool EnforceOnPublish { get; set; } = true;

    /// <summary>
    /// How long a content type's compiled rule set is held in memory. Invalidation is
    /// event-driven, so this is only a backstop against a missed notification.
    /// </summary>
    public TimeSpan CacheDuration { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Maximum rules accepted for one content type. Guards the editor against a rule set
    /// large enough to make every keystroke expensive.
    /// </summary>
    public int MaxRulesPerContentType { get; set; } = 200;

    /// <summary>Maximum rules accepted in one import payload.</summary>
    public int MaxImportRules { get; set; } = 500;

    /// <summary>Maximum serialized size, in bytes, of a single import payload.</summary>
    public int MaxImportBytes { get; set; } = 2 * 1024 * 1024;
}
