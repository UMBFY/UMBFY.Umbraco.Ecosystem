namespace UMBFY.Umbraco.StarterKit.PropertyRules;

/// <summary>
/// UMBFY Property Rules' import payload, as this package writes it. These shapes mirror that package's export
/// document so its importer reads the file unchanged; they are deliberately plain records rather than its own
/// types, because this package does not reference it (ADR-0002).
/// </summary>
/// <param name="FormatVersion">The export format this file is written in.</param>
/// <param name="ExportedUtc">When the file was written.</param>
/// <param name="Rules">The rules to import.</param>
public sealed record RulesExport(int FormatVersion, DateTimeOffset ExportedUtc, IReadOnlyList<ExportedRule> Rules);

/// <summary>One rule in the payload.</summary>
public sealed record ExportedRule(
    Guid Id,
    Guid ContentTypeKey,
    string ContentTypeAlias,
    string Name,
    string Description,
    bool Enabled,
    int Priority,
    RuleSpecification Specification);

/// <summary>A rule's condition tree and the properties it acts on.</summary>
public sealed record RuleSpecification(int SchemaVersion, RuleConditionGroup Condition, IReadOnlyList<RuleTarget> Targets);

/// <summary>A group of conditions combined with "and", "or" or "not".</summary>
public sealed record RuleConditionGroup(string Logic, IReadOnlyList<RuleCondition> Conditions, IReadOnlyList<RuleConditionGroup> Groups);

/// <summary>One leaf condition: a property, a comparison, and the values compared against.</summary>
public sealed record RuleCondition(Guid PropertyKey, string PropertyAlias, string Scope, string Operator, IReadOnlyList<string> Values);

/// <summary>One property a rule acts on, with what happens on a match and what happens otherwise.</summary>
public sealed record RuleTarget(Guid PropertyKey, string PropertyAlias, string Scope, RuleActions OnMatch, RuleActions OnMismatch);

/// <summary>What one branch of a target does: visibility, whether it is required, and whether it can be edited.</summary>
public sealed record RuleActions(string Visibility, string Validation, string Editability);
