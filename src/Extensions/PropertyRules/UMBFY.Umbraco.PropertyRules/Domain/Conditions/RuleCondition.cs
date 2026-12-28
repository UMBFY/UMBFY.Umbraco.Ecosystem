using UMBFY.Umbraco.PropertyRules.Domain.Operators;
using UMBFY.Umbraco.PropertyRules.Domain.Rules;
using UMBFY.Umbraco.PropertyRules.Internal;

namespace UMBFY.Umbraco.PropertyRules.Domain.Conditions;

/// <summary>A single comparison of one source property against zero or more literal values.</summary>
public sealed record RuleCondition
{
    /// <summary>Creates a condition.</summary>
    public RuleCondition(
        PropertyReference source,
        ConditionOperator op,
        IReadOnlyList<string>? values = null)
    {
        Source = Guard.NotNull(source);
        Operator = op;
        Values = values is null ? Array.Empty<string>() : values.ToArray();
    }

    /// <summary>The property whose value is compared.</summary>
    public PropertyReference Source { get; }

    /// <summary>The comparison to apply.</summary>
    public ConditionOperator Operator { get; }

    /// <summary>
    /// Literal comparison values, as authored text. They are normalized at evaluation time
    /// against the shape of the source value, so <c>"1"</c> compares equal to a boolean true.
    /// </summary>
    public IReadOnlyList<string> Values { get; }
}

/// <summary>
/// A nestable group of conditions. A group holds leaf conditions and child groups, both
/// combined by <see cref="Logic"/>.
/// </summary>
public sealed record RuleConditionGroup
{
    /// <summary>Hard ceiling on nesting depth, enforced on save and on import.</summary>
    public const int MaxDepth = 5;

    /// <summary>Creates a condition group.</summary>
    public RuleConditionGroup(
        ConditionLogic logic,
        IReadOnlyList<RuleCondition>? conditions = null,
        IReadOnlyList<RuleConditionGroup>? groups = null)
    {
        Logic = logic;
        Conditions = conditions is null ? Array.Empty<RuleCondition>() : conditions.ToArray();
        Groups = groups is null ? Array.Empty<RuleConditionGroup>() : groups.ToArray();
    }

    /// <summary>How the children combine.</summary>
    public ConditionLogic Logic { get; }

    /// <summary>Leaf conditions in this group.</summary>
    public IReadOnlyList<RuleCondition> Conditions { get; }

    /// <summary>Nested groups in this group.</summary>
    public IReadOnlyList<RuleConditionGroup> Groups { get; }

    /// <summary>True when the group has nothing to evaluate.</summary>
    public bool IsEmpty => Conditions.Count == 0 && Groups.Count == 0;

    /// <summary>Nesting depth of this group, counting itself as 1.</summary>
    public int Depth() => Groups.Count == 0 ? 1 : 1 + Groups.Max(group => group.Depth());

    /// <summary>Every leaf condition in this group and its descendants, in document order.</summary>
    public IEnumerable<RuleCondition> Flatten()
    {
        foreach (RuleCondition condition in Conditions)
        {
            yield return condition;
        }

        foreach (RuleConditionGroup group in Groups)
        {
            foreach (RuleCondition condition in group.Flatten())
            {
                yield return condition;
            }
        }
    }
}
