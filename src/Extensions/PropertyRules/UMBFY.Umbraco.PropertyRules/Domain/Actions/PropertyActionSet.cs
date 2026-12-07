using UMBFY.Umbraco.PropertyRules.Domain.Rules;

namespace UMBFY.Umbraco.PropertyRules.Domain.Actions;

/// <summary>
/// What happens to one target property on one branch of a rule. Every axis defaults to
/// <c>NoChange</c>, so an action set only ever states what it means to change.
/// </summary>
public sealed record PropertyActionSet
{
    /// <summary>An action set that changes nothing.</summary>
    public static PropertyActionSet None { get; } = new();

    /// <summary>Conditional visibility.</summary>
    public VisibilityAction Visibility { get; init; } = VisibilityAction.NoChange;

    /// <summary>Conditional validation.</summary>
    public ValidationAction Validation { get; init; } = ValidationAction.NoChange;

    /// <summary>Conditional editability.</summary>
    public EditabilityAction Editability { get; init; } = EditabilityAction.NoChange;

    /// <summary>
    /// Message shown when <see cref="Validation"/> is
    /// <see cref="ValidationAction.Required"/> and the property is empty. Falls back to a
    /// localized default when not set.
    /// </summary>
    public string? ValidationMessage { get; init; }

    /// <summary>Non-blocking warning shown beneath the property.</summary>
    public string? WarningMessage { get; init; }

    /// <summary>Additional help text shown beneath the property.</summary>
    public string? HelpMessage { get; init; }

    /// <summary>True when this action set would not change anything at all.</summary>
    public bool IsNoOp =>
        Visibility == VisibilityAction.NoChange
        && Validation == ValidationAction.NoChange
        && Editability == EditabilityAction.NoChange
        && string.IsNullOrWhiteSpace(WarningMessage)
        && string.IsNullOrWhiteSpace(HelpMessage);
}
