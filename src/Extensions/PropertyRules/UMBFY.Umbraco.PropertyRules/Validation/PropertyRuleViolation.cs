namespace UMBFY.Umbraco.PropertyRules.Validation;

/// <summary>
/// A conditionally-required property that has no value, found while validating content for
/// publish.
/// <para>
/// Carries the full address of the offending property — document, culture, and the path of
/// block instances down to it — because "a required field is empty" is useless to an editor
/// looking at a page with forty blocks on it.
/// </para>
/// </summary>
public sealed record PropertyRuleViolation
{
    /// <summary>Key of the document being published.</summary>
    public required Guid ContentKey { get; init; }

    /// <summary>Name of the document being published.</summary>
    public string? ContentName { get; init; }

    /// <summary>Culture the violation belongs to, or null for an invariant property.</summary>
    public string? Culture { get; init; }

    /// <summary>Segment the violation belongs to, or null.</summary>
    public string? Segment { get; init; }

    /// <summary>Alias of the empty property.</summary>
    public required string PropertyAlias { get; init; }

    /// <summary>Key of the empty property.</summary>
    public required Guid PropertyKey { get; init; }

    /// <summary>The rule that required it.</summary>
    public required Guid RuleId { get; init; }

    /// <summary>Name of the rule that required it.</summary>
    public required string RuleName { get; init; }

    /// <summary>The message configured on the rule, or the default.</summary>
    public required string Message { get; init; }

    /// <summary>
    /// Human-readable path of block instances from the document down to the property, e.g.
    /// <c>"Journey Cards › Journey Card (2) › Features › Feature Item (1)"</c>. Empty for a
    /// property directly on the document.
    /// </summary>
    public IReadOnlyList<string> BlockPath { get; init; } = Array.Empty<string>();

    /// <summary>True when the property is inside a block's settings rather than its content.</summary>
    public bool InBlockSettings { get; init; }

    /// <summary>
    /// A single line naming the document, culture, block path and property, suitable for a
    /// publish-cancelled message.
    /// </summary>
    public string Describe()
    {
        string location = BlockPath.Count == 0
            ? PropertyAlias
            : string.Join(" › ", BlockPath) + " › " + PropertyAlias;

        if (InBlockSettings)
        {
            location += " (settings)";
        }

        string culture = string.IsNullOrEmpty(Culture) ? string.Empty : $" [{Culture}]";

        return $"{location}{culture}: {Message}";
    }
}
