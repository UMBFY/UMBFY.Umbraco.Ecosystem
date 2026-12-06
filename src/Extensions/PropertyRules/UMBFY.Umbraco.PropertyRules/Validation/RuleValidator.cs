using System.Text.RegularExpressions;
using UMBFY.Umbraco.PropertyRules.Diagnostics;
using UMBFY.Umbraco.PropertyRules.Domain.Actions;
using UMBFY.Umbraco.PropertyRules.Domain.Conditions;
using UMBFY.Umbraco.PropertyRules.Domain.Operators;
using UMBFY.Umbraco.PropertyRules.Domain.Rules;
using UMBFY.Umbraco.PropertyRules.Domain.Schema;
using UMBFY.Umbraco.PropertyRules.Evaluation;

namespace UMBFY.Umbraco.PropertyRules.Validation;

/// <summary>
/// Checks rules against a content type's schema and against each other.
/// <para>
/// Pure: it reports, it never repairs and it never deletes. A rule that references a
/// deleted property stays stored and keeps its configuration, because the property may be
/// about to come back — an administrator decides, not the engine (ADR-0019 D5).
/// </para>
/// </summary>
public static class RuleValidator
{
    /// <summary>Validates one rule against the schema it belongs to.</summary>
    public static IReadOnlyList<RuleDiagnostic> Validate(PropertyRule rule, ContentTypeSchema? schema)
    {
        ArgumentNullException.ThrowIfNull(rule);

        var findings = new List<RuleDiagnostic>();

        if (schema is null)
        {
            findings.Add(Finding(
                DiagnosticCodes.MissingContentType,
                DiagnosticSeverity.Error,
                $"The content type this rule belongs to no longer exists. The rule is kept but never evaluated.",
                rule));
            return findings;
        }

        ValidateShape(rule, findings);
        ValidateConditions(rule, rule.Condition, schema, findings, depth: 1);
        ValidateTargets(rule, schema, findings);

        return findings;
    }

    /// <summary>
    /// Validates a whole content type's rule set: every rule individually, plus the
    /// cross-rule checks that only make sense together — conflicting actions on the same
    /// property, and dependency cycles.
    /// </summary>
    public static IReadOnlyList<RuleDiagnostic> ValidateSet(
        IReadOnlyList<PropertyRule> rules,
        ContentTypeSchema? schema)
    {
        ArgumentNullException.ThrowIfNull(rules);

        var findings = new List<RuleDiagnostic>();

        foreach (PropertyRule rule in rules)
        {
            findings.AddRange(Validate(rule, schema));
        }

        findings.AddRange(FindConflicts(rules, schema));
        findings.AddRange(FindCycles(rules, schema));

        return findings;
    }

    private static void ValidateShape(PropertyRule rule, List<RuleDiagnostic> findings)
    {
        if (rule.Condition.IsEmpty)
        {
            findings.Add(Finding(
                DiagnosticCodes.EmptyCondition,
                DiagnosticSeverity.Warning,
                "This rule has no conditions, so its \"when conditions match\" actions always apply.",
                rule));
        }

        if (rule.Targets.Count == 0)
        {
            findings.Add(Finding(
                DiagnosticCodes.NoTargets,
                DiagnosticSeverity.Warning,
                "This rule has no target properties, so it has no effect.",
                rule));
        }

        if (rule.Condition.Depth() > RuleConditionGroup.MaxDepth)
        {
            findings.Add(Finding(
                DiagnosticCodes.ConditionTooDeep,
                DiagnosticSeverity.Error,
                $"The condition tree is nested deeper than {RuleConditionGroup.MaxDepth} levels. "
                + "Groups beyond that depth are ignored when the rule is evaluated.",
                rule));
        }

        foreach (IGrouping<Guid, RuleTarget> duplicate in rule.Targets
            .GroupBy(target => target.Property.PropertyKey)
            .Where(group => group.Count() > 1))
        {
            RuleTarget first = duplicate.First();
            findings.Add(Finding(
                DiagnosticCodes.DuplicateTarget,
                DiagnosticSeverity.Error,
                $"\"{first.Property.Alias}\" is targeted more than once by this rule. "
                + "Only one of the action sets will take effect.",
                rule,
                first.Property));
        }

        HashSet<Guid> sources = rule.Condition.Flatten()
            .Select(condition => condition.Source.PropertyKey)
            .ToHashSet();

        foreach (RuleTarget target in rule.Targets
            .Where(target => sources.Contains(target.Property.PropertyKey)))
        {
            findings.Add(Finding(
                DiagnosticCodes.SelfReference,
                DiagnosticSeverity.Warning,
                $"\"{target.Property.Alias}\" is both a condition source and a target of this rule. "
                + "Hiding or disabling a property the same rule reads makes the rule's effect hard to predict.",
                rule,
                target.Property));
        }
    }

    private static void ValidateConditions(
        PropertyRule rule,
        RuleConditionGroup group,
        ContentTypeSchema schema,
        List<RuleDiagnostic> findings,
        int depth)
    {
        if (depth > RuleConditionGroup.MaxDepth)
        {
            return;
        }

        foreach (RuleCondition condition in group.Conditions)
        {
            PropertyDefinition? property = schema.Find(condition.Source.PropertyKey);

            if (property is null)
            {
                findings.Add(Finding(
                    DiagnosticCodes.MissingProperty,
                    DiagnosticSeverity.Error,
                    $"The condition source \"{condition.Source.Alias}\" is not a property of "
                    + $"\"{schema.Alias}\" any more. The condition is skipped, which makes this rule "
                    + "evaluate as if the condition did not match.",
                    rule,
                    condition.Source));
                continue;
            }

            if (!OperatorApplicability.IsApplicable(property.EditorAlias, condition.Operator))
            {
                findings.Add(Finding(
                    DiagnosticCodes.OperatorNotApplicable,
                    DiagnosticSeverity.Warning,
                    $"Operator \"{OperatorNames.Name(condition.Operator)}\" is not offered for "
                    + $"\"{property.Alias}\" ({property.EditorAlias}). It still evaluates, but against a "
                    + "normalized projection of the value rather than its native shape.",
                    rule,
                    condition.Source));
            }

            if (condition.Operator == ConditionOperator.MatchesRegex)
            {
                ValidateRegex(rule, condition, findings);
            }

            if (condition.Source.Scope == PropertyScope.CurrentBlockSettings
                && rule.Targets.Any(target => target.Property.Scope == PropertyScope.CurrentElement)
                && !schema.IsElement)
            {
                findings.Add(Finding(
                    DiagnosticCodes.UnsupportedScopeCombination,
                    DiagnosticSeverity.Warning,
                    "A block settings source only resolves inside a block. On a Document Type it is "
                    + "always empty.",
                    rule,
                    condition.Source));
            }
        }

        foreach (RuleConditionGroup child in group.Groups)
        {
            ValidateConditions(rule, child, schema, findings, depth + 1);
        }
    }

    private static void ValidateRegex(
        PropertyRule rule,
        RuleCondition condition,
        List<RuleDiagnostic> findings)
    {
        string? pattern = condition.Values.Count > 0 ? condition.Values[0] : null;

        if (string.IsNullOrEmpty(pattern))
        {
            findings.Add(Finding(
                DiagnosticCodes.InvalidRegex,
                DiagnosticSeverity.Error,
                $"The regular-expression condition on \"{condition.Source.Alias}\" has no pattern, so it never matches.",
                rule,
                condition.Source));
            return;
        }

        if (pattern.Length > OperatorEvaluator.MaxRegexPatternLength)
        {
            findings.Add(Finding(
                DiagnosticCodes.InvalidRegex,
                DiagnosticSeverity.Error,
                $"The regular-expression pattern on \"{condition.Source.Alias}\" is longer than "
                + $"{OperatorEvaluator.MaxRegexPatternLength} characters and is not evaluated.",
                rule,
                condition.Source));
            return;
        }

        try
        {
            // Construct, don't match: this reports an invalid pattern at configuration
            // time instead of silently never matching at edit time.
            _ = new Regex(pattern, RegexOptions.CultureInvariant, OperatorEvaluator.RegexTimeout);
        }
        catch (ArgumentException ex)
        {
            findings.Add(Finding(
                DiagnosticCodes.InvalidRegex,
                DiagnosticSeverity.Error,
                $"The regular-expression pattern on \"{condition.Source.Alias}\" is not valid: {ex.Message}",
                rule,
                condition.Source));
        }
    }

    private static void ValidateTargets(
        PropertyRule rule,
        ContentTypeSchema schema,
        List<RuleDiagnostic> findings)
    {
        foreach (RuleTarget target in rule.Targets)
        {
            PropertyDefinition? property = schema.Find(target.Property.PropertyKey);

            if (property is null)
            {
                findings.Add(Finding(
                    DiagnosticCodes.MissingProperty,
                    DiagnosticSeverity.Error,
                    $"The target \"{target.Property.Alias}\" is not a property of \"{schema.Alias}\" any more. "
                    + "The target is skipped.",
                    rule,
                    target.Property));
                continue;
            }

            CheckBranch(rule, target, target.OnMatch, property, "when the conditions match", findings);
            CheckBranch(rule, target, target.OnMismatch, property, "when the conditions do not match", findings);
        }
    }

    private static void CheckBranch(
        PropertyRule rule,
        RuleTarget target,
        PropertyActionSet actions,
        PropertyDefinition property,
        string branch,
        List<RuleDiagnostic> findings)
    {
        if (actions.Visibility == VisibilityAction.Hide && actions.Validation == ValidationAction.Required)
        {
            findings.Add(Finding(
                DiagnosticCodes.HiddenAndRequired,
                DiagnosticSeverity.Error,
                $"\"{property.Alias}\" would be hidden and required at the same time {branch}. "
                + "An editor cannot fill in a hidden property, so the requirement is dropped and the "
                + "property is only hidden.",
                rule,
                target.Property));
        }

        if (actions.Validation == ValidationAction.Optional && property.IsMandatory)
        {
            findings.Add(Finding(
                DiagnosticCodes.NativeMandatoryConflict,
                DiagnosticSeverity.Warning,
                $"\"{property.Alias}\" is set to Mandatory on the content type, so Umbraco requires it "
                + "whatever this rule says. Clear Mandatory on the property and let this rule decide "
                + "when a value is needed.",
                rule,
                target.Property));
        }

        if (actions.Visibility == VisibilityAction.Hide && property.IsMandatory)
        {
            findings.Add(Finding(
                DiagnosticCodes.NativeMandatoryConflict,
                DiagnosticSeverity.Error,
                $"\"{property.Alias}\" is Mandatory on the content type but this rule hides it {branch}. "
                + "Editors will be unable to publish, because Umbraco still requires a value for a "
                + "property they cannot see. Clear Mandatory on the property first.",
                rule,
                target.Property));
        }
    }

    /// <summary>
    /// Finds pairs of rules that set the same axis of the same property to opposite values
    /// on the same branch. Reported, not rejected: priority still decides deterministically,
    /// but an administrator almost never means to write this.
    /// </summary>
    private static IEnumerable<RuleDiagnostic> FindConflicts(
        IReadOnlyList<PropertyRule> rules,
        ContentTypeSchema? schema)
    {
        var findings = new List<RuleDiagnostic>();

        PropertyRule[] active = rules.Where(rule => rule.Enabled).ToArray();

        var byProperty = active
            .SelectMany(rule => rule.Targets.Select(target => (Rule: rule, Target: target)))
            .GroupBy(pair => pair.Target.Property.PropertyKey);

        foreach (var group in byProperty)
        {
            (PropertyRule Rule, RuleTarget Target)[] entries = group.ToArray();
            if (entries.Length < 2)
            {
                continue;
            }

            string alias = entries[0].Target.Property.Alias;

            if (HasOpposite(entries, actions => actions.Visibility, VisibilityAction.Show, VisibilityAction.Hide)
                || HasOpposite(entries, actions => actions.Validation, ValidationAction.Required, ValidationAction.Optional)
                || HasOpposite(entries, actions => actions.Editability, EditabilityAction.Editable, EditabilityAction.Disabled))
            {
                PropertyRule winner = entries
                    .Select(entry => entry.Rule)
                    .OrderByDescending(rule => rule.Priority)
                    .ThenByDescending(rule => rule.Id)
                    .First();

                findings.Add(new RuleDiagnostic
                {
                    Code = DiagnosticCodes.ConflictingAction,
                    Severity = DiagnosticSeverity.Warning,
                    Message =
                        $"{entries.Length} rules set opposite actions on \"{alias}\". "
                        + $"The highest priority rule wins, so \"{winner.Name}\" decides. "
                        + "Give the rules distinct priorities, or merge them, to make the outcome obvious.",
                    ContentTypeKey = schema?.Key,
                    PropertyKey = group.Key,
                    PropertyAlias = alias,
                    RuleId = winner.Id,
                    RuleName = winner.Name,
                });
            }
        }

        return findings;
    }

    private static bool HasOpposite<TAction>(
        (PropertyRule Rule, RuleTarget Target)[] entries,
        Func<PropertyActionSet, TAction> select,
        TAction a,
        TAction b)
        where TAction : struct, Enum
    {
        bool sawA = false;
        bool sawB = false;

        foreach ((PropertyRule _, RuleTarget target) in entries)
        {
            foreach (PropertyActionSet actions in new[] { target.OnMatch, target.OnMismatch })
            {
                TAction action = select(actions);
                sawA |= action.Equals(a);
                sawB |= action.Equals(b);
            }
        }

        return sawA && sawB;
    }

    private static IEnumerable<RuleDiagnostic> FindCycles(
        IReadOnlyList<PropertyRule> rules,
        ContentTypeSchema? schema)
    {
        RuleDependencyGraph graph = RuleDependencyGraph.Build(rules.Where(rule => rule.Enabled));
        IReadOnlyList<Guid> cyclic = graph.FindCycles();

        if (cyclic.Count == 0)
        {
            return Array.Empty<RuleDiagnostic>();
        }

        string aliases = string.Join(
            ", ",
            cyclic
                .Select(key => schema?.Find(key)?.Alias ?? key.ToString("D"))
                .Order(StringComparer.Ordinal));

        return
        [
            new RuleDiagnostic
            {
                Code = DiagnosticCodes.CircularDependency,
                Severity = DiagnosticSeverity.Warning,
                Message =
                    $"These properties form a loop through the rules that read and change them: {aliases}. "
                    + "Rules are still evaluated once, in priority order, so nothing hangs, but the "
                    + "outcome depends on that order rather than on the loop.",
                ContentTypeKey = schema?.Key,
            },
        ];
    }

    private static RuleDiagnostic Finding(
        string code,
        DiagnosticSeverity severity,
        string message,
        PropertyRule rule,
        PropertyReference? property = null) => new()
        {
            Code = code,
            Severity = severity,
            Message = message,
            RuleId = rule.Id,
            RuleName = rule.Name,
            ContentTypeKey = rule.ContentTypeKey,
            PropertyKey = property?.PropertyKey,
            PropertyAlias = property?.Alias,
        };
}
