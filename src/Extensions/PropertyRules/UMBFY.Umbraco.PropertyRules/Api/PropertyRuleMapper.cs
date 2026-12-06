using System.Globalization;
using UMBFY.Umbraco.PropertyRules.Api.Models;
using UMBFY.Umbraco.PropertyRules.Diagnostics;
using UMBFY.Umbraco.PropertyRules.Domain.Conditions;
using UMBFY.Umbraco.PropertyRules.Domain.Operators;
using UMBFY.Umbraco.PropertyRules.Domain.Rules;
using UMBFY.Umbraco.PropertyRules.Domain.Schema;
using UMBFY.Umbraco.PropertyRules.Serialization;
using UMBFY.Umbraco.PropertyRules.Validation;

namespace UMBFY.Umbraco.PropertyRules.Api;

/// <summary>Maps between domain types and API models.</summary>
public static class PropertyRuleMapper
{
    /// <summary>Projects a rule to its response model.</summary>
    public static PropertyRuleResponseModel Map(PropertyRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return new PropertyRuleResponseModel
        {
            Id = rule.Id,
            ContentTypeKey = rule.ContentTypeKey,
            ContentTypeAlias = rule.ContentTypeAlias,
            Name = rule.Name,
            Description = rule.Description,
            Enabled = rule.Enabled,
            Priority = rule.Priority,
            SchemaVersion = rule.SchemaVersion,
            Specification = RuleSpecificationMapper.ToDocument(rule),
            CreatedUtc = rule.CreatedUtc,
            UpdatedUtc = rule.UpdatedUtc,
            Version = rule.Version,
            ConditionSummary = Summarize(rule.Condition),
            TargetAliases = rule.Targets.Select(target => target.Property.Alias).Distinct().ToArray(),
        };
    }

    /// <summary>
    /// Rebuilds a rule from a write model. Returns null when the model carries no usable
    /// content type or name, which the controller turns into a 400 rather than storing a
    /// rule nobody can find.
    /// </summary>
    public static PropertyRule? Map(PropertyRuleWriteModel model, Guid? idOverride = null)
    {
        ArgumentNullException.ThrowIfNull(model);

        if (model.ContentTypeKey == Guid.Empty || string.IsNullOrWhiteSpace(model.Name))
        {
            return null;
        }

        RuleSpecificationDocument specification = model.Specification ?? new RuleSpecificationDocument();

        RuleTarget[] targets = specification.Targets
            .Select(RuleSpecificationMapper.ToDomain)
            .Where(target => target is not null)
            .Select(target => target!)
            .ToArray();

        return new PropertyRule(
            idOverride ?? model.Id ?? Guid.NewGuid(),
            model.ContentTypeKey,
            model.Name,
            RuleSpecificationMapper.ToDomain(specification.Condition),
            targets)
        {
            Description = model.Description,
            Enabled = model.Enabled,
            Priority = model.Priority,
            Version = model.Version,
        };
    }

    /// <summary>Projects a diagnostic to its model.</summary>
    public static RuleDiagnosticModel Map(RuleDiagnostic diagnostic)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);

        return new RuleDiagnosticModel
        {
            Code = diagnostic.Code,
            Severity = diagnostic.Severity switch
            {
                DiagnosticSeverity.Error => "error",
                DiagnosticSeverity.Warning => "warning",
                _ => "info",
            },
            Message = diagnostic.Message,
            RuleId = diagnostic.RuleId,
            RuleName = diagnostic.RuleName,
            ContentTypeKey = diagnostic.ContentTypeKey,
            PropertyKey = diagnostic.PropertyKey,
            PropertyAlias = diagnostic.PropertyAlias,
        };
    }

    /// <summary>Projects a content type schema to its model, including per-property operators.</summary>
    public static ContentTypeSchemaResponseModel Map(ContentTypeSchema schema)
    {
        ArgumentNullException.ThrowIfNull(schema);

        return new ContentTypeSchemaResponseModel
        {
            Key = schema.Key,
            Alias = schema.Alias,
            Name = schema.Name,
            Icon = schema.Icon,
            IsElement = schema.IsElement,
            VariesByCulture = schema.VariesByCulture,
            Properties = schema.Properties.Select(Map).ToArray(),
        };
    }

    /// <summary>Projects a property definition to its model.</summary>
    public static PropertyDefinitionModel Map(PropertyDefinition property)
    {
        ArgumentNullException.ThrowIfNull(property);

        return new PropertyDefinitionModel
        {
            Key = property.Key,
            Alias = property.Alias,
            Name = property.Name,
            Description = property.Description,
            EditorAlias = property.EditorAlias,
            EditorUiAlias = property.EditorUiAlias,
            GroupName = property.GroupName,
            SortOrder = property.SortOrder,
            IsMandatory = property.IsMandatory,
            VariesByCulture = property.VariesByCulture,
            IsInherited = property.IsInherited,

            // Sending the applicable operators with each property means the rule builder
            // never has to guess, and an editor added by a third party gets the universal
            // set rather than an empty dropdown.
            Operators = OperatorApplicability
                .For(property.EditorAlias)
                .Select(OperatorNames.Name)
                .ToArray(),
        };
    }

    /// <summary>
    /// Renders a condition tree as one readable line for the rule list, e.g.
    /// <c>"displayLink is true AND (title is not empty OR subtitle contains 'x')"</c>.
    /// </summary>
    public static string Summarize(RuleConditionGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);
        return Summarize(group, depth: 0, isRoot: true);
    }

    private static string Summarize(RuleConditionGroup group, int depth, bool isRoot)
    {
        if (depth > RuleConditionGroup.MaxDepth)
        {
            return "…";
        }

        if (group.IsEmpty)
        {
            return isRoot ? "Always" : string.Empty;
        }

        var parts = new List<string>();
        parts.AddRange(group.Conditions.Select(Describe));
        parts.AddRange(group.Groups
            .Select(child => Summarize(child, depth + 1, isRoot: false))
            .Where(text => !string.IsNullOrEmpty(text)));

        string joiner = group.Logic == ConditionLogic.Or ? " OR " : " AND ";
        string body = string.Join(joiner, parts);

        if (group.Logic == ConditionLogic.Not)
        {
            return $"NOT ({body})";
        }

        // Only parenthesise a nested group with more than one part: wrapping a single
        // condition adds noise without removing ambiguity.
        return isRoot || parts.Count <= 1 ? body : $"({body})";
    }

    private static string Describe(RuleCondition condition)
    {
        string alias = condition.Source.Alias;
        string op = Readable(condition.Operator);

        if (condition.Values.Count == 0)
        {
            return $"{alias} {op}";
        }

        if (condition.Operator == ConditionOperator.Between && condition.Values.Count >= 2)
        {
            return $"{alias} {op} '{condition.Values[0]}' and '{condition.Values[1]}'";
        }

        string values = string.Join(
            ", ",
            condition.Values.Take(3).Select(value => $"'{Shorten(value)}'"));

        if (condition.Values.Count > 3)
        {
            values += string.Format(
                CultureInfo.InvariantCulture,
                " +{0} more",
                condition.Values.Count - 3);
        }

        return $"{alias} {op} {values}";
    }

    private static string Shorten(string value) =>
        value.Length <= 30 ? value : value[..27] + "…";

    private static string Readable(ConditionOperator op) => op switch
    {
        ConditionOperator.IsEmpty => "is empty",
        ConditionOperator.IsNotEmpty => "is not empty",
        ConditionOperator.Equals => "is",
        ConditionOperator.NotEquals => "is not",
        ConditionOperator.IsTrue => "is true",
        ConditionOperator.IsFalse => "is false",
        ConditionOperator.Contains => "contains",
        ConditionOperator.NotContains => "does not contain",
        ConditionOperator.StartsWith => "starts with",
        ConditionOperator.EndsWith => "ends with",
        ConditionOperator.MatchesRegex => "matches",
        ConditionOperator.GreaterThan => "is greater than",
        ConditionOperator.GreaterThanOrEqual => "is at least",
        ConditionOperator.LessThan => "is less than",
        ConditionOperator.LessThanOrEqual => "is at most",
        ConditionOperator.Between => "is between",
        ConditionOperator.Before => "is before",
        ConditionOperator.After => "is after",
        ConditionOperator.ContainsAny => "contains any of",
        ConditionOperator.ContainsAll => "contains all of",
        ConditionOperator.ContainsNone => "contains none of",
        ConditionOperator.CountEquals => "has exactly",
        ConditionOperator.CountGreaterThan => "has more than",
        ConditionOperator.CountLessThan => "has fewer than",
        _ => OperatorNames.Name(op),
    };
}
