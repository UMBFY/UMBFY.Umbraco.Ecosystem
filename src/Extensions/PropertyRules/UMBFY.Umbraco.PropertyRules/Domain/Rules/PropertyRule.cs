using UMBFY.Umbraco.PropertyRules.Domain.Conditions;
using UMBFY.Umbraco.PropertyRules.Internal;

namespace UMBFY.Umbraco.PropertyRules.Domain.Rules;

/// <summary>
/// A complete, versioned conditional rule for one Document Type or Element Type.
/// Immutable: edits produce a new instance, which keeps evaluation side-effect free.
/// </summary>
public sealed record PropertyRule
{
    /// <summary>Maximum number of targets on one rule, enforced on save and import.</summary>
    public const int MaxTargets = 50;

    /// <summary>Maximum number of leaf conditions on one rule, enforced on save and import.</summary>
    public const int MaxConditions = 50;

    /// <summary>Creates a rule.</summary>
    public PropertyRule(
        Guid id,
        Guid contentTypeKey,
        string name,
        RuleConditionGroup condition,
        IReadOnlyList<RuleTarget> targets)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A rule requires a non-empty id.", nameof(id));
        }

        if (contentTypeKey == Guid.Empty)
        {
            throw new ArgumentException("A rule requires a non-empty content type key.", nameof(contentTypeKey));
        }

        Id = id;
        ContentTypeKey = contentTypeKey;
        Name = Guard.NotNullOrWhiteSpace(name).Trim();
        Condition = Guard.NotNull(condition);
        Targets = Guard.NotNull(targets).ToArray();
    }

    /// <summary>Stable rule id.</summary>
    public Guid Id { get; }

    /// <summary>Specification schema version this rule was written with.</summary>
    public int SchemaVersion { get; init; } = PropertyRulesConstants.RuleSchemaVersion;

    /// <summary>The content type (Document Type or Element Type) the rule belongs to.</summary>
    public Guid ContentTypeKey { get; }

    /// <summary>Content type alias at the time of writing, for display and diagnostics.</summary>
    public string ContentTypeAlias { get; init; } = string.Empty;

    /// <summary>Administrator-facing rule name.</summary>
    public string Name { get; init; }

    /// <summary>Optional description.</summary>
    public string? Description { get; init; }

    /// <summary>Disabled rules are stored and listed but never evaluated.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>
    /// Evaluation order. Lower runs first, so a higher-priority rule applied later wins a
    /// conflict on the same property and axis. Ties break on <see cref="Id"/> so ordering
    /// is deterministic across servers.
    /// </summary>
    public int Priority { get; init; }

    /// <summary>The condition tree.</summary>
    public RuleConditionGroup Condition { get; init; }

    /// <summary>The target properties and their action sets.</summary>
    public IReadOnlyList<RuleTarget> Targets { get; init; }

    /// <summary>When the rule was created.</summary>
    public DateTimeOffset CreatedUtc { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>When the rule was last updated.</summary>
    public DateTimeOffset UpdatedUtc { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Optimistic-concurrency token. Incremented on every stored update; an update that
    /// presents a stale value is rejected rather than overwriting a concurrent edit.
    /// </summary>
    public int Version { get; init; }
}
