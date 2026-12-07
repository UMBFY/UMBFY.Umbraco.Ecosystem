using UMBFY.Umbraco.PropertyRules.Domain.Actions;
using UMBFY.Umbraco.PropertyRules.Domain.Conditions;
using UMBFY.Umbraco.PropertyRules.Domain.Operators;
using UMBFY.Umbraco.PropertyRules.Domain.Rules;
using UMBFY.Umbraco.PropertyRules.Domain.ValueNormalization;

namespace UMBFY.Umbraco.PropertyRules.Evaluation;

/// <summary>
/// Evaluates rules against one dataset and settles the result into
/// <see cref="ResolvedPropertyState"/> per property.
/// <para>
/// Pure and static: no caching, no I/O, no clock. The TypeScript evaluator mirrors it and
/// the shared fixtures assert they agree (ADR-0019 D6).
/// </para>
/// </summary>
public static class RuleEvaluator
{
    /// <summary>Evaluates a single rule's condition tree.</summary>
    public static bool Matches(PropertyRule rule, IPropertyValueLookup lookup)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(lookup);
        return MatchesGroup(rule.Condition, lookup);
    }

    /// <summary>Evaluates a condition group.</summary>
    public static bool MatchesGroup(RuleConditionGroup group, IPropertyValueLookup lookup)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(lookup);

        switch (group.Logic)
        {
            case ConditionLogic.Or:
                // An empty Or group has nothing that can succeed, so it does not match.
                // This is deliberate and the opposite of And: it keeps a half-authored
                // rule from firing.
                return group.Conditions.Any(condition => MatchesCondition(condition, lookup))
                    || group.Groups.Any(child => MatchesGroup(child, lookup));

            case ConditionLogic.Not:
                return !AllMatch(group, lookup);

            case ConditionLogic.And:
            default:
                // An empty And group matches, which makes an "always apply" rule expressible.
                return AllMatch(group, lookup);
        }
    }

    private static bool AllMatch(RuleConditionGroup group, IPropertyValueLookup lookup) =>
        group.Conditions.All(condition => MatchesCondition(condition, lookup))
        && group.Groups.All(child => MatchesGroup(child, lookup));

    /// <summary>Evaluates one leaf condition.</summary>
    public static bool MatchesCondition(RuleCondition condition, IPropertyValueLookup lookup)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentNullException.ThrowIfNull(lookup);

        NormalizedValue value = lookup.GetValue(condition.Source);
        return OperatorEvaluator.Evaluate(condition.Operator, value, condition.Values);
    }

    /// <summary>
    /// Evaluates every rule for a dataset and settles the per-property outcome.
    /// </summary>
    /// <param name="rules">
    /// Candidate rules. Disabled rules are skipped. Order of the input does not matter:
    /// the method sorts by priority then id so two servers reach the same answer.
    /// </param>
    /// <param name="lookup">Values for the dataset being evaluated.</param>
    /// <returns>Resolved state keyed by property key, for properties any rule touched.</returns>
    public static IReadOnlyDictionary<Guid, ResolvedPropertyState> Resolve(
        IEnumerable<PropertyRule> rules,
        IPropertyValueLookup lookup)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(lookup);

        var states = new Dictionary<Guid, ResolvedPropertyState>();

        // Lower priority first, so a higher-priority rule is applied later and therefore
        // wins any axis it sets. Id breaks ties for determinism.
        foreach (PropertyRule rule in rules
            .Where(rule => rule.Enabled)
            .OrderBy(rule => rule.Priority)
            .ThenBy(rule => rule.Id))
        {
            bool matched = MatchesGroup(rule.Condition, lookup);

            foreach (RuleTarget target in rule.Targets)
            {
                PropertyActionSet actions = matched ? target.OnMatch : target.OnMismatch;
                if (actions.IsNoOp && actions.Validation == ValidationAction.NoChange)
                {
                    continue;
                }

                Guid key = target.Property.PropertyKey;
                ResolvedPropertyState current = states.TryGetValue(key, out ResolvedPropertyState? existing)
                    ? existing
                    : new ResolvedPropertyState
                    {
                        PropertyKey = key,
                        Alias = target.Property.Alias,
                        Scope = target.Property.Scope,
                    };

                states[key] = Apply(current, rule, actions);
            }
        }

        // Settle hidden-and-required last, once every rule has had its say. Doing it per
        // rule would misfire when a later rule un-hides the property.
        foreach (Guid key in states.Keys.ToArray())
        {
            ResolvedPropertyState state = states[key];
            if (state is { Hidden: true, Required: true })
            {
                states[key] = state with
                {
                    Required = false,
                    HiddenAndRequiredConflict = true,
                };
            }
        }

        return states;
    }

    private static ResolvedPropertyState Apply(
        ResolvedPropertyState state,
        PropertyRule rule,
        PropertyActionSet actions)
    {
        ResolvedPropertyState next = state;

        switch (actions.Visibility)
        {
            case VisibilityAction.Hide:
                next = next with { Hidden = true, HiddenByRuleId = rule.Id };
                break;
            case VisibilityAction.Show:
                next = next with { Hidden = false, HiddenByRuleId = null };
                break;
            case VisibilityAction.NoChange:
            default:
                break;
        }

        switch (actions.Editability)
        {
            case EditabilityAction.Disabled:
                next = next with { WriteDenied = true, ReadOnly = false };
                break;
            case EditabilityAction.ReadOnly:
                next = next with { WriteDenied = true, ReadOnly = true };
                break;
            case EditabilityAction.Editable:
                next = next with { WriteDenied = false, ReadOnly = false };
                break;
            case EditabilityAction.NoChange:
            default:
                break;
        }

        switch (actions.Validation)
        {
            case ValidationAction.Required:
                next = next with
                {
                    Required = true,
                    ValidationMessage = string.IsNullOrWhiteSpace(actions.ValidationMessage)
                        ? next.ValidationMessage
                        : actions.ValidationMessage,
                    RequiredByRuleId = rule.Id,
                    RequiredByRuleName = rule.Name,
                };
                break;
            case ValidationAction.Optional:
                // Clearing a conditional requirement clears its message too, otherwise a
                // stale message would linger on a property that is no longer required.
                next = next with
                {
                    Required = false,
                    ValidationMessage = null,
                    RequiredByRuleId = null,
                    RequiredByRuleName = null,
                };
                break;
            case ValidationAction.NoChange:
            default:
                break;
        }

        if (!string.IsNullOrWhiteSpace(actions.WarningMessage))
        {
            next = next with { WarningMessage = actions.WarningMessage };
        }

        if (!string.IsNullOrWhiteSpace(actions.HelpMessage))
        {
            next = next with { HelpMessage = actions.HelpMessage };
        }

        return next;
    }
}
