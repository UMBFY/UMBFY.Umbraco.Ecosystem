namespace UMBFY.Umbraco.PropertyRules.Diagnostics;

/// <summary>How serious a diagnostic is.</summary>
public enum DiagnosticSeverity
{
    /// <summary>Informational; the rule works.</summary>
    Info = 0,

    /// <summary>The rule works but behaves in a way the administrator probably did not intend.</summary>
    Warning = 1,

    /// <summary>The rule cannot be evaluated as written, in whole or in part.</summary>
    Error = 2,
}

/// <summary>
/// Stable diagnostic codes. Documented and asserted in tests, so they are safe to
/// reference from support material and to filter on in the UI.
/// </summary>
public static class DiagnosticCodes
{
    /// <summary>The rule's content type no longer exists.</summary>
    public const string MissingContentType = "missingContentType";

    /// <summary>A referenced property no longer exists on the content type.</summary>
    public const string MissingProperty = "missingProperty";

    /// <summary>A condition names an operator this version does not know.</summary>
    public const string UnsupportedOperator = "unsupportedOperator";

    /// <summary>An operator is not applicable to the source property's editor.</summary>
    public const string OperatorNotApplicable = "operatorNotApplicable";

    /// <summary>A regular-expression pattern is invalid or too long.</summary>
    public const string InvalidRegex = "invalidRegex";

    /// <summary>The rule has no conditions, so it always applies its match branch.</summary>
    public const string EmptyCondition = "emptyCondition";

    /// <summary>The rule has no targets, so it can never do anything.</summary>
    public const string NoTargets = "noTargets";

    /// <summary>The same property is targeted more than once by this rule.</summary>
    public const string DuplicateTarget = "duplicateTarget";

    /// <summary>A property is both a source and a target of the same rule.</summary>
    public const string SelfReference = "selfReference";

    /// <summary>Two rules set the same axis of the same property to opposite values.</summary>
    public const string ConflictingAction = "conflictingAction";

    /// <summary>A target would end up hidden and conditionally required at the same time.</summary>
    public const string HiddenAndRequired = "hiddenAndRequired";

    /// <summary>Rules form a cycle through their source and target properties.</summary>
    public const string CircularDependency = "circularDependency";

    /// <summary>
    /// The target property is already mandatory in the content type, so Umbraco enforces
    /// it unconditionally and a conditional-optional action cannot relax it.
    /// </summary>
    public const string NativeMandatoryConflict = "nativeMandatoryConflict";

    /// <summary>The condition tree is nested deeper than the engine evaluates.</summary>
    public const string ConditionTooDeep = "conditionTooDeep";

    /// <summary>The stored specification JSON could not be read.</summary>
    public const string MalformedSpecification = "malformedSpecification";

    /// <summary>A source and target combination crosses scopes in a way V1 does not support.</summary>
    public const string UnsupportedScopeCombination = "unsupportedScopeCombination";

    /// <summary>
    /// An imported property reference was matched by alias rather than by key, because the
    /// destination environment gives the property a different key.
    /// </summary>
    public const string PropertyMatchedByAlias = "propertyMatchedByAlias";

    /// <summary>
    /// An imported property reference could not be resolved here at all: neither its key
    /// nor its alias names a property of the destination content type.
    /// </summary>
    public const string PropertyUnresolved = "propertyUnresolved";

    /// <summary>
    /// An imported property reference could be read as more than one destination property,
    /// so it is refused rather than guessed at.
    /// </summary>
    public const string PropertyAmbiguous = "propertyAmbiguous";

    /// <summary>Two rules in one import payload carry the same id.</summary>
    public const string DuplicateImportId = "duplicateImportId";

    /// <summary>
    /// Two rules in one import payload, or an imported rule and a stored one, would leave
    /// the same property both hidden and required.
    /// </summary>
    public const string CrossRuleConflict = "crossRuleConflict";

    /// <summary>The import was rejected as a batch, so nothing was written.</summary>
    public const string ImportRejected = "importRejected";
}

/// <summary>
/// One finding about a rule. Carries enough identity for the UI to deep-link to the rule
/// and the offending property, and never carries a content value.
/// </summary>
public sealed record RuleDiagnostic
{
    /// <summary>Stable code from <see cref="DiagnosticCodes"/>.</summary>
    public required string Code { get; init; }

    /// <summary>Severity.</summary>
    public required DiagnosticSeverity Severity { get; init; }

    /// <summary>
    /// Actionable description. Names schema elements (aliases, rule names) only; never a
    /// content value, so diagnostics can be logged without leaking editorial data.
    /// </summary>
    public required string Message { get; init; }

    /// <summary>The rule the finding belongs to, when it is rule-specific.</summary>
    public Guid? RuleId { get; init; }

    /// <summary>Name of <see cref="RuleId"/>.</summary>
    public string? RuleName { get; init; }

    /// <summary>The content type the finding belongs to.</summary>
    public Guid? ContentTypeKey { get; init; }

    /// <summary>The property the finding is about, when it is property-specific.</summary>
    public Guid? PropertyKey { get; init; }

    /// <summary>Alias of <see cref="PropertyKey"/>.</summary>
    public string? PropertyAlias { get; init; }
}
