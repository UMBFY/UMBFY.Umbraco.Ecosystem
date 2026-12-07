using UMBFY.Umbraco.PropertyRules.Diagnostics;
using UMBFY.Umbraco.PropertyRules.Domain.Conditions;
using UMBFY.Umbraco.PropertyRules.Domain.Rules;
using UMBFY.Umbraco.PropertyRules.Domain.Schema;

namespace UMBFY.Umbraco.PropertyRules.Serialization;

/// <summary>The outcome of remapping one rule's property references onto a destination type.</summary>
public sealed record PropertyReferenceResolution
{
    /// <summary>The rule with every reference remapped, or null when one could not be resolved.</summary>
    public PropertyRule? Rule { get; init; }

    /// <summary>What was found while remapping. Empty when every reference matched by key.</summary>
    public IReadOnlyList<RuleDiagnostic> Diagnostics { get; init; } = Array.Empty<RuleDiagnostic>();

    /// <summary>True when every reference resolved.</summary>
    public bool Resolved => Rule is not null;
}

/// <summary>
/// Remaps an imported rule's property references onto the destination environment's own
/// property keys.
/// <para>
/// A property type key is stable within an installation but not across installations: the
/// same Document Type created twice, or restored from a different backup, has different
/// property keys. An exported rule therefore carries both the key and the alias, and import
/// resolves by key first and by alias only when the administrator has allowed it.
/// </para>
/// <para>
/// The one thing this must never do is attach a rule to a property that only looks right.
/// An alias that names no property of the destination type, or that somehow names more than
/// one, is refused and the rule is skipped with a reason — silently retargeting a rule at a
/// neighbouring property would change site behaviour in a way nobody asked for and nobody
/// would see. Inherited composition properties resolve the same way: they are part of the
/// destination type's property list, so a rule authored against a composition on one
/// environment lands on the same composition property here.
/// </para>
/// </summary>
public static class PropertyReferenceResolver
{
    /// <summary>
    /// Remaps every property reference in <paramref name="rule"/> onto
    /// <paramref name="schema"/>.
    /// </summary>
    /// <param name="rule">The imported rule, carrying the source environment's keys.</param>
    /// <param name="schema">The destination content type.</param>
    /// <param name="allowAliasFallback">
    /// Whether a reference whose key is unknown here may be matched by alias. Off by
    /// default on the import request, because matching by alias is a judgement an
    /// administrator should make deliberately.
    /// </param>
    public static PropertyReferenceResolution Resolve(
        PropertyRule rule,
        ContentTypeSchema schema,
        bool allowAliasFallback)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(schema);

        var diagnostics = new List<RuleDiagnostic>();
        var failed = false;

        PropertyReference Map(PropertyReference reference)
        {
            // By key: the normal case, and the only one that is unambiguous by construction.
            PropertyDefinition? byKey = schema.Find(reference.PropertyKey);
            if (byKey is not null)
            {
                return new PropertyReference(byKey.Key, byKey.Alias, reference.Scope);
            }

            if (!allowAliasFallback)
            {
                failed = true;
                diagnostics.Add(Finding(
                    DiagnosticCodes.PropertyUnresolved,
                    DiagnosticSeverity.Error,
                    $"\"{schema.Alias}\" has no property with key {reference.PropertyKey}. "
                    + $"The alias in the payload is \"{reference.Alias}\"; enable alias fallback to "
                    + "match by alias instead of skipping the rule.",
                    rule,
                    schema,
                    reference));

                return reference;
            }

            PropertyDefinition[] byAlias = schema.Properties
                .Where(property => string.Equals(
                    property.Alias,
                    reference.Alias,
                    StringComparison.OrdinalIgnoreCase))
                .ToArray();

            if (byAlias.Length == 1)
            {
                diagnostics.Add(Finding(
                    DiagnosticCodes.PropertyMatchedByAlias,
                    DiagnosticSeverity.Warning,
                    $"\"{reference.Alias}\" on \"{schema.Alias}\" was matched by alias, not by key: "
                    + "this environment gives it a different property key. Check it is the property "
                    + "the rule was written for.",
                    rule,
                    schema,
                    new PropertyReference(byAlias[0].Key, byAlias[0].Alias, reference.Scope)));

                return new PropertyReference(byAlias[0].Key, byAlias[0].Alias, reference.Scope);
            }

            failed = true;

            diagnostics.Add(byAlias.Length == 0
                ? Finding(
                    DiagnosticCodes.PropertyUnresolved,
                    DiagnosticSeverity.Error,
                    $"\"{schema.Alias}\" has neither a property with key {reference.PropertyKey} nor one "
                    + $"with the alias \"{reference.Alias}\". The rule was skipped rather than attached "
                    + "to a different property.",
                    rule,
                    schema,
                    reference)
                : Finding(
                    DiagnosticCodes.PropertyAmbiguous,
                    DiagnosticSeverity.Error,
                    $"\"{schema.Alias}\" has {byAlias.Length} properties with the alias "
                    + $"\"{reference.Alias}\", so the rule's destination is ambiguous and it was "
                    + "skipped. Resolve the duplicate alias on the content type first.",
                    rule,
                    schema,
                    reference));

            return reference;
        }

        RuleConditionGroup condition = MapGroup(rule.Condition, Map, depth: 0);

        RuleTarget[] targets = rule.Targets
            .Select(target => new RuleTarget(Map(target.Property), target.OnMatch, target.OnMismatch))
            .ToArray();

        if (failed)
        {
            return new PropertyReferenceResolution { Diagnostics = diagnostics };
        }

        // ContentTypeKey and Id are constructor-only, so the remapped rule is rebuilt
        // rather than copied: the destination's own content type key is part of its identity.
        var remapped = new PropertyRule(rule.Id, schema.Key, rule.Name, condition, targets)
        {
            ContentTypeAlias = schema.Alias,
            Description = rule.Description,
            Enabled = rule.Enabled,
            Priority = rule.Priority,
            Version = rule.Version,
        };

        return new PropertyReferenceResolution
        {
            Rule = remapped,
            Diagnostics = diagnostics,
        };
    }

    private static RuleConditionGroup MapGroup(
        RuleConditionGroup group,
        Func<PropertyReference, PropertyReference> map,
        int depth)
    {
        // The engine bounds condition depth; mirror that bound here so a hand-edited payload
        // cannot drive unbounded recursion during import.
        if (depth > RuleConditionGroup.MaxDepth)
        {
            return group;
        }

        return new RuleConditionGroup(
            group.Logic,
            group.Conditions
                .Select(condition => new RuleCondition(map(condition.Source), condition.Operator, condition.Values))
                .ToArray(),
            group.Groups
                .Select(nested => MapGroup(nested, map, depth + 1))
                .ToArray());
    }

    private static RuleDiagnostic Finding(
        string code,
        DiagnosticSeverity severity,
        string message,
        PropertyRule rule,
        ContentTypeSchema schema,
        PropertyReference reference) =>
        new()
        {
            Code = code,
            Severity = severity,
            Message = message,
            RuleId = rule.Id,
            RuleName = rule.Name,
            ContentTypeKey = schema.Key,
            PropertyKey = reference.PropertyKey,
            PropertyAlias = reference.Alias,
        };
}
