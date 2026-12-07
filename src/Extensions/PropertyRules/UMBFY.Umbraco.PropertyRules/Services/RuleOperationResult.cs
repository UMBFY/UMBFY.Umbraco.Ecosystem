using UMBFY.Umbraco.PropertyRules.Diagnostics;
using UMBFY.Umbraco.PropertyRules.Domain.Rules;

namespace UMBFY.Umbraco.PropertyRules.Services;

/// <summary>Why a rule operation did not succeed.</summary>
public enum RuleOperationStatus
{
    /// <summary>The operation succeeded.</summary>
    Success = 0,

    /// <summary>The rule does not exist.</summary>
    NotFound = 1,

    /// <summary>The content type does not exist.</summary>
    ContentTypeNotFound = 2,

    /// <summary>The rule is not valid and was rejected.</summary>
    Invalid = 3,

    /// <summary>
    /// Another edit landed first. The caller should re-read and re-present, never retry
    /// blindly.
    /// </summary>
    ConcurrencyConflict = 4,

    /// <summary>A configured limit would be exceeded.</summary>
    LimitExceeded = 5,
}

/// <summary>
/// Outcome of a rule operation. Diagnostics are returned on success as well as failure,
/// because a rule can be saveable and still worth warning about.
/// </summary>
public sealed record RuleOperationResult
{
    /// <summary>The outcome.</summary>
    public required RuleOperationStatus Status { get; init; }

    /// <summary>The stored rule, when the operation produced one.</summary>
    public PropertyRule? Rule { get; init; }

    /// <summary>Findings about the rule.</summary>
    public IReadOnlyList<RuleDiagnostic> Diagnostics { get; init; } = Array.Empty<RuleDiagnostic>();

    /// <summary>True when the operation succeeded.</summary>
    public bool Succeeded => Status == RuleOperationStatus.Success;

    /// <summary>A success carrying a rule.</summary>
    public static RuleOperationResult Ok(PropertyRule rule, IReadOnlyList<RuleDiagnostic>? diagnostics = null) =>
        new()
        {
            Status = RuleOperationStatus.Success,
            Rule = rule,
            Diagnostics = diagnostics ?? Array.Empty<RuleDiagnostic>(),
        };

    /// <summary>A failure.</summary>
    public static RuleOperationResult Fail(
        RuleOperationStatus status,
        IReadOnlyList<RuleDiagnostic>? diagnostics = null) =>
        new()
        {
            Status = status,
            Diagnostics = diagnostics ?? Array.Empty<RuleDiagnostic>(),
        };
}
