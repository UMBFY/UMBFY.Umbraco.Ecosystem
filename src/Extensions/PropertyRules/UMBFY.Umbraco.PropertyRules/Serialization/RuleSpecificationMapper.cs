using System.Text.Json;
using UMBFY.Umbraco.PropertyRules.Domain.Actions;
using UMBFY.Umbraco.PropertyRules.Domain.Conditions;
using UMBFY.Umbraco.PropertyRules.Domain.Operators;
using UMBFY.Umbraco.PropertyRules.Domain.Rules;

namespace UMBFY.Umbraco.PropertyRules.Serialization;

/// <summary>
/// Converts between the domain model and the wire document, and serializes the document.
/// <para>
/// Unknown enum names are mapped to the safest value rather than throwing, so a rule
/// written by a newer package version still loads with reduced behaviour instead of taking
/// the whole content type's rule set down. Unknown operators are the exception: they are
/// surfaced as a diagnostic by <c>RuleValidator</c> and never silently become a
/// different comparison.
/// </para>
/// </summary>
public static class RuleSpecificationMapper
{
    /// <summary>JSON options used for stored and exported rule payloads.</summary>
    public static JsonSerializerOptions SerializerOptions { get; } = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Serializes a specification document.</summary>
    public static string Serialize(RuleSpecificationDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return JsonSerializer.Serialize(document, SerializerOptions);
    }

    /// <summary>
    /// Deserializes a specification document. Returns null for null, empty or malformed
    /// JSON, which the caller reports as an invalid rule.
    /// </summary>
    public static RuleSpecificationDocument? Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<RuleSpecificationDocument>(json, SerializerOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Projects a rule's condition tree and targets to the wire document.</summary>
    public static RuleSpecificationDocument ToDocument(PropertyRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return new RuleSpecificationDocument
        {
            SchemaVersion = rule.SchemaVersion,
            Condition = ToDocument(rule.Condition),
            Targets = rule.Targets.Select(ToDocument).ToList(),
        };
    }

    private static ConditionGroupDocument ToDocument(RuleConditionGroup group) => new()
    {
        Logic = LogicName(group.Logic),
        Conditions = group.Conditions.Select(condition => new ConditionDocument
        {
            PropertyKey = condition.Source.PropertyKey,
            PropertyAlias = condition.Source.Alias,
            Scope = ScopeName(condition.Source.Scope),
            Operator = OperatorNames.Name(condition.Operator),
            Values = condition.Values.ToList(),
        }).ToList(),
        Groups = group.Groups.Select(ToDocument).ToList(),
    };

    private static RuleTargetDocument ToDocument(RuleTarget target) => new()
    {
        PropertyKey = target.Property.PropertyKey,
        PropertyAlias = target.Property.Alias,
        Scope = ScopeName(target.Property.Scope),
        OnMatch = ToDocument(target.OnMatch),
        OnMismatch = ToDocument(target.OnMismatch),
    };

    private static ActionSetDocument ToDocument(PropertyActionSet actions) => new()
    {
        Visibility = VisibilityName(actions.Visibility),
        Validation = ValidationName(actions.Validation),
        Editability = EditabilityName(actions.Editability),
        ValidationMessage = actions.ValidationMessage,
        WarningMessage = actions.WarningMessage,
        HelpMessage = actions.HelpMessage,
    };

    /// <summary>
    /// Rebuilds a condition group from the wire document. A condition whose operator name
    /// is unrecognised, or whose property key is empty, is dropped from the tree; the
    /// validator reports it so the administrator sees a diagnostic rather than a rule that
    /// quietly compares the wrong way.
    /// </summary>
    public static RuleConditionGroup ToDomain(ConditionGroupDocument document, int depth = 0)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (depth >= RuleConditionGroup.MaxDepth)
        {
            return new RuleConditionGroup(ConditionLogic.And);
        }

        var conditions = new List<RuleCondition>();
        foreach (ConditionDocument condition in document.Conditions)
        {
            if (condition.PropertyKey == Guid.Empty
                || !OperatorNames.TryParse(condition.Operator, out ConditionOperator op))
            {
                continue;
            }

            conditions.Add(new RuleCondition(
                new PropertyReference(
                    condition.PropertyKey,
                    string.IsNullOrWhiteSpace(condition.PropertyAlias) ? "unknown" : condition.PropertyAlias,
                    ParseScope(condition.Scope)),
                op,
                condition.Values));
        }

        var groups = document.Groups
            .Select(group => ToDomain(group, depth + 1))
            .Where(group => !group.IsEmpty)
            .ToArray();

        return new RuleConditionGroup(ParseLogic(document.Logic), conditions, groups);
    }

    /// <summary>
    /// Rebuilds a target from the wire document, or null when the property key is missing.
    /// </summary>
    public static RuleTarget? ToDomain(RuleTargetDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (document.PropertyKey == Guid.Empty)
        {
            return null;
        }

        return new RuleTarget(
            new PropertyReference(
                document.PropertyKey,
                string.IsNullOrWhiteSpace(document.PropertyAlias) ? "unknown" : document.PropertyAlias,
                ParseScope(document.Scope)),
            ToDomain(document.OnMatch),
            ToDomain(document.OnMismatch));
    }

    private static PropertyActionSet ToDomain(ActionSetDocument? document)
    {
        if (document is null)
        {
            return PropertyActionSet.None;
        }

        return new PropertyActionSet
        {
            Visibility = ParseVisibility(document.Visibility),
            Validation = ParseValidation(document.Validation),
            Editability = ParseEditability(document.Editability),
            ValidationMessage = Trimmed(document.ValidationMessage),
            WarningMessage = Trimmed(document.WarningMessage),
            HelpMessage = Trimmed(document.HelpMessage),
        };
    }

    private static string? Trimmed(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string LogicName(ConditionLogic logic) => logic switch
    {
        ConditionLogic.Or => "or",
        ConditionLogic.Not => "not",
        _ => "and",
    };

    private static ConditionLogic ParseLogic(string? name) => name?.Trim().ToLowerInvariant() switch
    {
        "or" => ConditionLogic.Or,
        "not" => ConditionLogic.Not,
        _ => ConditionLogic.And,
    };

    private static string ScopeName(PropertyScope scope) => scope switch
    {
        PropertyScope.CurrentBlockSettings => "currentBlockSettings",
        _ => "currentElement",
    };

    private static PropertyScope ParseScope(string? name) => name?.Trim() switch
    {
        "currentBlockSettings" => PropertyScope.CurrentBlockSettings,
        _ => PropertyScope.CurrentElement,
    };

    private static string VisibilityName(VisibilityAction action) => action switch
    {
        VisibilityAction.Show => "show",
        VisibilityAction.Hide => "hide",
        _ => "noChange",
    };

    private static VisibilityAction ParseVisibility(string? name) => name?.Trim() switch
    {
        "show" => VisibilityAction.Show,
        "hide" => VisibilityAction.Hide,
        _ => VisibilityAction.NoChange,
    };

    private static string ValidationName(ValidationAction action) => action switch
    {
        ValidationAction.Required => "required",
        ValidationAction.Optional => "optional",
        _ => "noChange",
    };

    private static ValidationAction ParseValidation(string? name) => name?.Trim() switch
    {
        "required" => ValidationAction.Required,
        "optional" => ValidationAction.Optional,
        _ => ValidationAction.NoChange,
    };

    private static string EditabilityName(EditabilityAction action) => action switch
    {
        EditabilityAction.Editable => "editable",
        EditabilityAction.Disabled => "disabled",
        EditabilityAction.ReadOnly => "readOnly",
        _ => "noChange",
    };

    private static EditabilityAction ParseEditability(string? name) => name?.Trim() switch
    {
        "editable" => EditabilityAction.Editable,
        "disabled" => EditabilityAction.Disabled,
        "readOnly" => EditabilityAction.ReadOnly,
        _ => EditabilityAction.NoChange,
    };
}
