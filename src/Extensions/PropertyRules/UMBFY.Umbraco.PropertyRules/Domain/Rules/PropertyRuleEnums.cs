namespace UMBFY.Umbraco.PropertyRules.Domain.Rules;

/// <summary>How a condition group combines its children.</summary>
public enum ConditionLogic
{
    /// <summary>All children must match. An empty group matches.</summary>
    And = 0,

    /// <summary>At least one child must match. An empty group does not match.</summary>
    Or = 1,

    /// <summary>Negates the result of an inner And over the children.</summary>
    Not = 2,
}

/// <summary>Which dataset a property reference is resolved against.</summary>
public enum PropertyScope
{
    /// <summary>
    /// The dataset currently being edited: the document, or the block element whose
    /// content is open. The only scope V1 persists for both sources and targets.
    /// </summary>
    CurrentElement = 0,

    /// <summary>The settings dataset of the current block, where the block exposes one.</summary>
    CurrentBlockSettings = 1,
}

/// <summary>Conditional visibility outcome for a target property.</summary>
public enum VisibilityAction
{
    /// <summary>Leave visibility to Umbraco.</summary>
    NoChange = 0,

    /// <summary>Do not deny visibility (the engine removes any rule it previously added).</summary>
    Show = 1,

    /// <summary>Deny visibility via the native property view guard.</summary>
    Hide = 2,
}

/// <summary>Conditional validation outcome for a target property.</summary>
public enum ValidationAction
{
    /// <summary>Leave validation to Umbraco.</summary>
    NoChange = 0,

    /// <summary>Require a value; empty raises a validation message and blocks publish.</summary>
    Required = 1,

    /// <summary>Do not add a conditional requirement, and clear any this engine added.</summary>
    Optional = 2,
}

/// <summary>Conditional editability outcome for a target property.</summary>
public enum EditabilityAction
{
    /// <summary>Leave editability to Umbraco.</summary>
    NoChange = 0,

    /// <summary>Do not deny writing (the engine removes any rule it previously added).</summary>
    Editable = 1,

    /// <summary>Deny writing via the native property write guard.</summary>
    Disabled = 2,

    /// <summary>
    /// Deny writing via the native property write guard, presented as read-only.
    /// Umbraco exposes a single write guard, so Disabled and ReadOnly deny identically;
    /// they differ only in the message surfaced to the editor.
    /// </summary>
    ReadOnly = 3,
}
