using UMBFY.Umbraco.PropertyRules.Domain.Rules;

namespace UMBFY.Umbraco.PropertyRules.Evaluation;

/// <summary>
/// The settled outcome for one property after every applicable rule has been applied in
/// priority order. Separate from rule configuration and from action sets on purpose: this
/// is what the runtime and the publish validator consume.
/// </summary>
public sealed record ResolvedPropertyState
{
    /// <summary>The property this state belongs to.</summary>
    public required Guid PropertyKey { get; init; }

    /// <summary>Property alias, for messages and diagnostics.</summary>
    public required string Alias { get; init; }

    /// <summary>Which dataset the property lives in.</summary>
    public PropertyScope Scope { get; init; } = PropertyScope.CurrentElement;

    /// <summary>True when a rule hid the property.</summary>
    public bool Hidden { get; init; }

    /// <summary>True when a rule denied writing.</summary>
    public bool WriteDenied { get; init; }

    /// <summary>True when the write denial should read as read-only rather than disabled.</summary>
    public bool ReadOnly { get; init; }

    /// <summary>True when a rule conditionally required a value.</summary>
    public bool Required { get; init; }

    /// <summary>Message to show when <see cref="Required"/> is unmet.</summary>
    public string? ValidationMessage { get; init; }

    /// <summary>Non-blocking warning to show.</summary>
    public string? WarningMessage { get; init; }

    /// <summary>Help text to show.</summary>
    public string? HelpMessage { get; init; }

    /// <summary>
    /// The rule that decided <see cref="Required"/>, so a publish failure can name the rule
    /// an editor needs to understand.
    /// </summary>
    public Guid? RequiredByRuleId { get; init; }

    /// <summary>Name of <see cref="RequiredByRuleId"/>.</summary>
    public string? RequiredByRuleName { get; init; }

    /// <summary>The rule that decided <see cref="Hidden"/>.</summary>
    public Guid? HiddenByRuleId { get; init; }

    /// <summary>
    /// True when the property ends up both hidden and conditionally required. An editor
    /// cannot satisfy that, so the engine downgrades the requirement and reports a
    /// conflict instead of producing an unpublishable document (ADR-0019, section 12).
    /// </summary>
    public bool HiddenAndRequiredConflict { get; init; }
}
