namespace UMBFY.Umbraco.PropertyRules.Configuration;

/// <summary>
/// What happens when the package cannot finish validating a publish — a rule set that will
/// not load, a schema read that throws, a value that cannot be parsed.
/// <para>
/// There is no safe default in the abstract, only a choice of which failure a site
/// prefers. Letting the publish through means a document can go live missing a value an
/// administrator declared mandatory, and nobody is told. Blocking means a fault in this
/// package can stop publishing until it is fixed. Because the conditional mandatory is a
/// real validation rule and not a hint, the default is to block: an unenforced requirement
/// is a silent data-quality failure, and a blocked publish is a loud, diagnosable one.
/// Saving a draft is never affected either way.
/// </para>
/// </summary>
public enum ValidationFailurePolicy
{
    /// <summary>
    /// Cancel the publish and tell the editor that the rules could not be checked. The
    /// default.
    /// </summary>
    Block = 0,

    /// <summary>
    /// Log the fault and let the publish through. Choose this when an editor being able to
    /// publish matters more than the conditional requirements being enforced.
    /// </summary>
    Allow = 1,
}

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
    /// What to do when rule enforcement cannot be completed for a publish. Defaults to
    /// <see cref="ValidationFailurePolicy.Block"/>: a requirement that silently stops being
    /// enforced is worse than a publish that fails loudly. Draft saving is unaffected by
    /// either setting.
    /// </summary>
    public ValidationFailurePolicy OnValidationFailure { get; set; } = ValidationFailurePolicy.Block;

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
