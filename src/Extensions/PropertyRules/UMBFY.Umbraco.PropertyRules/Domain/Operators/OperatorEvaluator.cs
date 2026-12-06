using System.Globalization;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.PropertyRules.Domain.ValueNormalization;

namespace UMBFY.Umbraco.PropertyRules.Domain.Operators;

/// <summary>
/// Applies one <see cref="ConditionOperator"/> to a normalized value. Side-effect free and
/// deterministic; the TypeScript evaluator mirrors it operator for operator.
/// </summary>
public static class OperatorEvaluator
{
    /// <summary>
    /// Longest input a regex operator will examine. A pattern with catastrophic
    /// backtracking is quadratic or worse in input length, so the input is capped as well
    /// as the match timeout.
    /// </summary>
    public const int MaxRegexInputLength = 2048;

    /// <summary>Longest author-supplied regex pattern accepted.</summary>
    public const int MaxRegexPatternLength = 512;

    /// <summary>Wall-clock ceiling for one regex match.</summary>
    public static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// Evaluates an operator. Returns false for a comparison that cannot be made — a
    /// missing comparison value, an unparseable number, an invalid pattern — so an
    /// ill-formed condition never accidentally matches and reveals or requires a property.
    /// </summary>
    public static bool Evaluate(
        ConditionOperator op,
        NormalizedValue value,
        IReadOnlyList<string> comparisons)
    {
        ArgumentNullException.ThrowIfNull(value);
        comparisons ??= Array.Empty<string>();

        switch (op)
        {
            case ConditionOperator.IsEmpty:
                return value.IsEmpty;
            case ConditionOperator.IsNotEmpty:
                return !value.IsEmpty;

            case ConditionOperator.IsTrue:
                return AsBoolean(value) == true;
            case ConditionOperator.IsFalse:
                return AsBoolean(value) == false;

            case ConditionOperator.Equals:
                return EqualsAny(value, comparisons);
            case ConditionOperator.NotEquals:
                return comparisons.Count > 0 && !EqualsAny(value, comparisons);

            case ConditionOperator.Contains:
                return TextOperand(comparisons) is { } needle
                    && value.AsText().Contains(needle, StringComparison.OrdinalIgnoreCase);
            case ConditionOperator.NotContains:
                return TextOperand(comparisons) is { } notNeedle
                    && !value.AsText().Contains(notNeedle, StringComparison.OrdinalIgnoreCase);
            case ConditionOperator.StartsWith:
                return TextOperand(comparisons) is { } prefix
                    && value.AsText().StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
            case ConditionOperator.EndsWith:
                return TextOperand(comparisons) is { } suffix
                    && value.AsText().EndsWith(suffix, StringComparison.OrdinalIgnoreCase);
            case ConditionOperator.MatchesRegex:
                return MatchesRegex(value, comparisons);

            case ConditionOperator.GreaterThan:
                return Compare(value, comparisons) is { } gt && gt > 0;
            case ConditionOperator.GreaterThanOrEqual:
                return Compare(value, comparisons) is { } gte && gte >= 0;
            case ConditionOperator.LessThan:
                return Compare(value, comparisons) is { } lt && lt < 0;
            case ConditionOperator.LessThanOrEqual:
                return Compare(value, comparisons) is { } lte && lte <= 0;
            case ConditionOperator.After:
                return CompareDates(value, comparisons) is { } after && after > 0;
            case ConditionOperator.Before:
                return CompareDates(value, comparisons) is { } before && before < 0;
            case ConditionOperator.Between:
                return Between(value, comparisons);

            case ConditionOperator.ContainsAny:
                return comparisons.Count > 0
                    && value.AsItems().Any(item => ContainsItem(comparisons, item));
            case ConditionOperator.ContainsAll:
                return comparisons.Count > 0
                    && comparisons.All(expected => ContainsItem(value.AsItems(), expected));
            case ConditionOperator.ContainsNone:
                return comparisons.Count > 0
                    && !value.AsItems().Any(item => ContainsItem(comparisons, item));

            case ConditionOperator.CountEquals:
                return CountOperand(comparisons) is { } ce && value.AsItems().Count == ce;
            case ConditionOperator.CountGreaterThan:
                return CountOperand(comparisons) is { } cg && value.AsItems().Count > cg;
            case ConditionOperator.CountLessThan:
                return CountOperand(comparisons) is { } cl && value.AsItems().Count < cl;

            default:
                return false;
        }
    }

    /// <summary>
    /// Boolean projection. A True/False property is boolean; an empty value is treated as
    /// false, which is what an editor sees for an unticked checkbox that has never been
    /// saved. Any other filled-in value is true, matching the editor's own truthiness.
    /// </summary>
    private static bool? AsBoolean(NormalizedValue value) => value.Kind switch
    {
        NormalizedValueKind.Boolean => value.Boolean,
        NormalizedValueKind.Empty => false,
        NormalizedValueKind.Number => value.Number != 0m,
        _ => true,
    };

    private static bool EqualsAny(NormalizedValue value, IReadOnlyList<string> comparisons)
    {
        if (comparisons.Count == 0)
        {
            // "equals nothing" is only true for an empty value, which keeps the operator
            // total rather than silently false.
            return value.IsEmpty;
        }

        foreach (string comparison in comparisons)
        {
            if (ValueEquals(value, comparison))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ValueEquals(NormalizedValue value, string? comparison)
    {
        NormalizedValue other = ValueNormalizer.Normalize(comparison);

        if (value.IsEmpty || other.IsEmpty)
        {
            return value.IsEmpty && other.IsEmpty;
        }

        // Compare on the richer of the two shapes so "1" equals a real boolean true and
        // "5.0" equals the number 5.
        if (value.Kind == NormalizedValueKind.Boolean || other.Kind == NormalizedValueKind.Boolean)
        {
            return AsBoolean(value) == AsBoolean(other);
        }

        if (value.Kind == NormalizedValueKind.Number && other.Kind == NormalizedValueKind.Number)
        {
            return value.Number == other.Number;
        }

        if (value.Kind == NormalizedValueKind.Date && other.Kind == NormalizedValueKind.Date)
        {
            return value.Date == other.Date;
        }

        if (value.Kind == NormalizedValueKind.Collection || other.Kind == NormalizedValueKind.Collection)
        {
            IReadOnlyList<string> left = value.AsItems();
            IReadOnlyList<string> right = other.AsItems();
            return left.Count == right.Count
                && left.SequenceEqual(right, StringComparer.OrdinalIgnoreCase);
        }

        return string.Equals(value.AsText(), other.AsText(), StringComparison.OrdinalIgnoreCase);
    }

    private static string? TextOperand(IReadOnlyList<string> comparisons) =>
        comparisons.Count > 0 && !string.IsNullOrEmpty(comparisons[0]) ? comparisons[0] : null;

    private static int? CountOperand(IReadOnlyList<string> comparisons) =>
        comparisons.Count > 0
        && int.TryParse(comparisons[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int count)
            ? count
            : null;

    private static bool MatchesRegex(NormalizedValue value, IReadOnlyList<string> comparisons)
    {
        string? pattern = TextOperand(comparisons);
        if (pattern is null || pattern.Length > MaxRegexPatternLength)
        {
            return false;
        }

        string input = value.AsText();
        if (input.Length > MaxRegexInputLength)
        {
            // Refuse rather than truncate: a truncated match is a different answer, and
            // silently answering a different question is worse than answering none.
            return false;
        }

        try
        {
            return Regex.IsMatch(
                input,
                pattern,
                RegexOptions.CultureInvariant | RegexOptions.IgnoreCase,
                RegexTimeout);
        }
        catch (ArgumentException)
        {
            // Invalid pattern. Reported separately by the diagnostics pass.
            return false;
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }

    /// <summary>
    /// Ordered comparison. Numbers compare numerically, dates chronologically; anything
    /// else falls back to ordinal text so a dropdown of sizes still orders predictably.
    /// Returns null when no comparison is possible.
    /// </summary>
    private static int? Compare(NormalizedValue value, IReadOnlyList<string> comparisons)
    {
        if (comparisons.Count == 0 || value.IsEmpty)
        {
            return null;
        }

        NormalizedValue other = ValueNormalizer.Normalize(comparisons[0]);
        if (other.IsEmpty)
        {
            return null;
        }

        if (value.Kind == NormalizedValueKind.Number && other.Kind == NormalizedValueKind.Number)
        {
            return value.Number!.Value.CompareTo(other.Number!.Value);
        }

        if (value.Kind == NormalizedValueKind.Date && other.Kind == NormalizedValueKind.Date)
        {
            return value.Date!.Value.CompareTo(other.Date!.Value);
        }

        return string.Compare(value.AsText(), other.AsText(), StringComparison.OrdinalIgnoreCase);
    }

    private static int? CompareDates(NormalizedValue value, IReadOnlyList<string> comparisons)
    {
        if (comparisons.Count == 0 || value.Kind != NormalizedValueKind.Date)
        {
            return null;
        }

        NormalizedValue other = ValueNormalizer.Normalize(comparisons[0]);
        return other.Kind == NormalizedValueKind.Date
            ? value.Date!.Value.CompareTo(other.Date!.Value)
            : null;
    }

    private static bool Between(NormalizedValue value, IReadOnlyList<string> comparisons)
    {
        if (comparisons.Count < 2 || value.IsEmpty)
        {
            return false;
        }

        NormalizedValue low = ValueNormalizer.Normalize(comparisons[0]);
        NormalizedValue high = ValueNormalizer.Normalize(comparisons[1]);

        if (value.Kind == NormalizedValueKind.Number
            && low.Kind == NormalizedValueKind.Number
            && high.Kind == NormalizedValueKind.Number)
        {
            // Inclusive, and tolerant of the bounds being authored the wrong way round.
            decimal min = Math.Min(low.Number!.Value, high.Number!.Value);
            decimal max = Math.Max(low.Number!.Value, high.Number!.Value);
            return value.Number!.Value >= min && value.Number!.Value <= max;
        }

        if (value.Kind == NormalizedValueKind.Date
            && low.Kind == NormalizedValueKind.Date
            && high.Kind == NormalizedValueKind.Date)
        {
            DateTimeOffset min = low.Date!.Value <= high.Date!.Value ? low.Date!.Value : high.Date!.Value;
            DateTimeOffset max = low.Date!.Value <= high.Date!.Value ? high.Date!.Value : low.Date!.Value;
            return value.Date!.Value >= min && value.Date!.Value <= max;
        }

        return false;
    }

    private static bool ContainsItem(IReadOnlyList<string> haystack, string needle) =>
        haystack.Any(candidate => string.Equals(candidate, needle, StringComparison.OrdinalIgnoreCase));
}
