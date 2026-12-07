namespace UMBFY.Umbraco.PropertyRules.Domain.Operators;

/// <summary>
/// The closed set of condition operators. Persisted by name (see
/// <see cref="OperatorNames"/>), so entries may be added but never renamed or removed.
/// </summary>
public enum ConditionOperator
{
    // Presence — valid for every value kind.
    /// <summary>Value is null, empty, whitespace or an empty collection.</summary>
    IsEmpty = 0,

    /// <summary>Inverse of <see cref="IsEmpty"/>.</summary>
    IsNotEmpty = 1,

    // Equality — valid for every value kind, compared after normalization.
    /// <summary>Normalized equality.</summary>
    Equals = 10,

    /// <summary>Inverse of <see cref="Equals"/>.</summary>
    NotEquals = 11,

    // Boolean.
    /// <summary>Boolean-normalized value is true.</summary>
    IsTrue = 20,

    /// <summary>Boolean-normalized value is false.</summary>
    IsFalse = 21,

    // Text.
    /// <summary>Case-insensitive substring match.</summary>
    Contains = 30,

    /// <summary>Inverse of <see cref="Contains"/>.</summary>
    NotContains = 31,

    /// <summary>Case-insensitive prefix match.</summary>
    StartsWith = 32,

    /// <summary>Case-insensitive suffix match.</summary>
    EndsWith = 33,

    /// <summary>Bounded regular-expression match.</summary>
    MatchesRegex = 34,

    // Numeric and date — ordered comparisons.
    /// <summary>Strictly greater than.</summary>
    GreaterThan = 40,

    /// <summary>Greater than or equal.</summary>
    GreaterThanOrEqual = 41,

    /// <summary>Strictly less than.</summary>
    LessThan = 42,

    /// <summary>Less than or equal.</summary>
    LessThanOrEqual = 43,

    /// <summary>Inclusive range between the first and second comparison values.</summary>
    Between = 44,

    /// <summary>Strictly before (dates).</summary>
    Before = 45,

    /// <summary>Strictly after (dates).</summary>
    After = 46,

    // Collections and pickers.
    /// <summary>Collection shares at least one item with the comparison values.</summary>
    ContainsAny = 50,

    /// <summary>Collection contains every comparison value.</summary>
    ContainsAll = 51,

    /// <summary>Collection shares no item with the comparison values.</summary>
    ContainsNone = 52,

    /// <summary>Item count equals the comparison value.</summary>
    CountEquals = 53,

    /// <summary>Item count is greater than the comparison value.</summary>
    CountGreaterThan = 54,

    /// <summary>Item count is less than the comparison value.</summary>
    CountLessThan = 55,
}

/// <summary>
/// Wire names for <see cref="ConditionOperator"/>. These strings are the persisted and
/// exported contract and are shared verbatim with the TypeScript evaluator.
/// </summary>
public static class OperatorNames
{
    private static readonly Dictionary<ConditionOperator, string> ToName = new()
    {
        [ConditionOperator.IsEmpty] = "isEmpty",
        [ConditionOperator.IsNotEmpty] = "isNotEmpty",
        [ConditionOperator.Equals] = "equals",
        [ConditionOperator.NotEquals] = "notEquals",
        [ConditionOperator.IsTrue] = "isTrue",
        [ConditionOperator.IsFalse] = "isFalse",
        [ConditionOperator.Contains] = "contains",
        [ConditionOperator.NotContains] = "notContains",
        [ConditionOperator.StartsWith] = "startsWith",
        [ConditionOperator.EndsWith] = "endsWith",
        [ConditionOperator.MatchesRegex] = "matchesRegex",
        [ConditionOperator.GreaterThan] = "greaterThan",
        [ConditionOperator.GreaterThanOrEqual] = "greaterThanOrEqual",
        [ConditionOperator.LessThan] = "lessThan",
        [ConditionOperator.LessThanOrEqual] = "lessThanOrEqual",
        [ConditionOperator.Between] = "between",
        [ConditionOperator.Before] = "before",
        [ConditionOperator.After] = "after",
        [ConditionOperator.ContainsAny] = "containsAny",
        [ConditionOperator.ContainsAll] = "containsAll",
        [ConditionOperator.ContainsNone] = "containsNone",
        [ConditionOperator.CountEquals] = "countEquals",
        [ConditionOperator.CountGreaterThan] = "countGreaterThan",
        [ConditionOperator.CountLessThan] = "countLessThan",
    };

    private static readonly Dictionary<string, ConditionOperator> FromName =
        ToName.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.OrdinalIgnoreCase);

    /// <summary>Wire name of an operator.</summary>
    public static string Name(ConditionOperator op) =>
        ToName.TryGetValue(op, out string? name)
            ? name
            : throw new ArgumentOutOfRangeException(nameof(op), op, "Unknown operator.");

    /// <summary>Parses a wire name. Unknown names are rejected rather than defaulted.</summary>
    public static bool TryParse(string? name, out ConditionOperator op)
    {
        op = default;
        return !string.IsNullOrWhiteSpace(name) && FromName.TryGetValue(name.Trim(), out op);
    }

    /// <summary>All wire names, ordered for stable API output.</summary>
    public static IReadOnlyList<string> All { get; } = ToName.Values.OrderBy(n => n, StringComparer.Ordinal).ToArray();
}
