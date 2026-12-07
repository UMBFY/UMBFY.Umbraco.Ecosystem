using System.Text.Json.Serialization;

namespace UMBFY.Umbraco.PropertyRules.Serialization;

/// <summary>
/// The persisted and exported wire shape of a rule's condition tree and targets.
/// <para>
/// Separate from the domain model on purpose: the domain model may be refactored freely,
/// but this shape is a storage and import/export contract and may only ever gain optional
/// members. It is also the exact JSON the TypeScript client consumes.
/// </para>
/// </summary>
public sealed class RuleSpecificationDocument
{
    /// <summary>Schema version of this document.</summary>
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; } = PropertyRulesConstants.RuleSchemaVersion;

    /// <summary>The root condition group.</summary>
    [JsonPropertyName("condition")]
    public ConditionGroupDocument Condition { get; set; } = new();

    /// <summary>The target properties.</summary>
    [JsonPropertyName("targets")]
    public List<RuleTargetDocument> Targets { get; set; } = [];
}

/// <summary>Wire shape of a condition group.</summary>
public sealed class ConditionGroupDocument
{
    /// <summary>"and", "or" or "not".</summary>
    [JsonPropertyName("logic")]
    public string Logic { get; set; } = "and";

    /// <summary>Leaf conditions.</summary>
    [JsonPropertyName("conditions")]
    public List<ConditionDocument> Conditions { get; set; } = [];

    /// <summary>Nested groups.</summary>
    [JsonPropertyName("groups")]
    public List<ConditionGroupDocument> Groups { get; set; } = [];
}

/// <summary>Wire shape of one leaf condition.</summary>
public sealed class ConditionDocument
{
    /// <summary>Stable key of the source property. The identity persistence matches on.</summary>
    [JsonPropertyName("propertyKey")]
    public Guid PropertyKey { get; set; }

    /// <summary>Source property alias, for readability and alias-fallback import.</summary>
    [JsonPropertyName("propertyAlias")]
    public string PropertyAlias { get; set; } = string.Empty;

    /// <summary>"currentElement" or "currentBlockSettings".</summary>
    [JsonPropertyName("scope")]
    public string Scope { get; set; } = "currentElement";

    /// <summary>Operator wire name.</summary>
    [JsonPropertyName("operator")]
    public string Operator { get; set; } = "isTrue";

    /// <summary>Literal comparison values, as authored.</summary>
    [JsonPropertyName("values")]
    public List<string> Values { get; set; } = [];
}

/// <summary>Wire shape of one rule target.</summary>
public sealed class RuleTargetDocument
{
    /// <summary>Stable key of the target property.</summary>
    [JsonPropertyName("propertyKey")]
    public Guid PropertyKey { get; set; }

    /// <summary>Target property alias, for readability and alias-fallback import.</summary>
    [JsonPropertyName("propertyAlias")]
    public string PropertyAlias { get; set; } = string.Empty;

    /// <summary>"currentElement" or "currentBlockSettings".</summary>
    [JsonPropertyName("scope")]
    public string Scope { get; set; } = "currentElement";

    /// <summary>Actions applied when the condition matches.</summary>
    [JsonPropertyName("onMatch")]
    public ActionSetDocument OnMatch { get; set; } = new();

    /// <summary>Actions applied when the condition does not match.</summary>
    [JsonPropertyName("onMismatch")]
    public ActionSetDocument OnMismatch { get; set; } = new();
}

/// <summary>Wire shape of one action set.</summary>
public sealed class ActionSetDocument
{
    /// <summary>"noChange", "show" or "hide".</summary>
    [JsonPropertyName("visibility")]
    public string Visibility { get; set; } = "noChange";

    /// <summary>"noChange", "required" or "optional".</summary>
    [JsonPropertyName("validation")]
    public string Validation { get; set; } = "noChange";

    /// <summary>"noChange", "editable", "disabled" or "readOnly".</summary>
    [JsonPropertyName("editability")]
    public string Editability { get; set; } = "noChange";

    /// <summary>Message shown when a conditional requirement is unmet.</summary>
    [JsonPropertyName("validationMessage")]
    public string? ValidationMessage { get; set; }

    /// <summary>Non-blocking warning.</summary>
    [JsonPropertyName("warningMessage")]
    public string? WarningMessage { get; set; }

    /// <summary>Additional help text.</summary>
    [JsonPropertyName("helpMessage")]
    public string? HelpMessage { get; set; }
}
