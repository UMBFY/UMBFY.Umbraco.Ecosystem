using System.Globalization;

namespace UMBFY.Umbraco.PropertyRules.Domain.ValueNormalization;

/// <summary>The value shape an operator sees after normalization.</summary>
public enum NormalizedValueKind
{
    /// <summary>No value: null, empty string, whitespace, or an empty collection.</summary>
    Empty = 0,

    /// <summary>A boolean.</summary>
    Boolean = 1,

    /// <summary>A number, held as <see cref="decimal"/> so integers and decimals compare exactly.</summary>
    Number = 2,

    /// <summary>A date and time, normalized to UTC.</summary>
    Date = 3,

    /// <summary>Text.</summary>
    Text = 4,

    /// <summary>An ordered collection of item keys (picker selections, tags, block udis).</summary>
    Collection = 5,
}

/// <summary>
/// A property value reduced to a comparable shape. Normalization is the contract shared
/// with the TypeScript evaluator: both sides must produce the same
/// <see cref="NormalizedValue"/> for the same raw input, which the shared fixtures assert.
/// </summary>
public sealed record NormalizedValue
{
    private NormalizedValue(NormalizedValueKind kind)
    {
        Kind = kind;
        Items = Array.Empty<string>();
    }

    /// <summary>The normalized shape.</summary>
    public NormalizedValueKind Kind { get; private init; }

    /// <summary>Set when <see cref="Kind"/> is <see cref="NormalizedValueKind.Boolean"/>.</summary>
    public bool? Boolean { get; private init; }

    /// <summary>Set when <see cref="Kind"/> is <see cref="NormalizedValueKind.Number"/>.</summary>
    public decimal? Number { get; private init; }

    /// <summary>Set when <see cref="Kind"/> is <see cref="NormalizedValueKind.Date"/>. Always UTC.</summary>
    public DateTimeOffset? Date { get; private init; }

    /// <summary>Set when <see cref="Kind"/> is <see cref="NormalizedValueKind.Text"/>.</summary>
    public string? Text { get; private init; }

    /// <summary>Set when <see cref="Kind"/> is <see cref="NormalizedValueKind.Collection"/>.</summary>
    public IReadOnlyList<string> Items { get; private init; }

    /// <summary>The shared empty value.</summary>
    public static NormalizedValue Empty { get; } = new(NormalizedValueKind.Empty);

    /// <summary>Creates a boolean value.</summary>
    public static NormalizedValue FromBoolean(bool value) =>
        new(NormalizedValueKind.Boolean) { Boolean = value };

    /// <summary>Creates a numeric value.</summary>
    public static NormalizedValue FromNumber(decimal value) =>
        new(NormalizedValueKind.Number) { Number = value };

    /// <summary>Creates a date value, converted to UTC.</summary>
    public static NormalizedValue FromDate(DateTimeOffset value) =>
        new(NormalizedValueKind.Date) { Date = value.ToUniversalTime() };

    /// <summary>Creates a text value. Whitespace-only text normalizes to <see cref="Empty"/>.</summary>
    public static NormalizedValue FromText(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? Empty
            : new NormalizedValue(NormalizedValueKind.Text) { Text = value };

    /// <summary>
    /// Creates a collection value. Null and whitespace items are dropped and items are
    /// trimmed; an empty result normalizes to <see cref="Empty"/>.
    /// </summary>
    public static NormalizedValue FromCollection(IEnumerable<string?>? items)
    {
        if (items is null)
        {
            return Empty;
        }

        string[] cleaned = items
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Select(item => item!.Trim())
            .ToArray();

        return cleaned.Length == 0
            ? Empty
            : new NormalizedValue(NormalizedValueKind.Collection) { Items = cleaned };
    }

    /// <summary>True when the value carries nothing an editor would consider filled in.</summary>
    public bool IsEmpty => Kind == NormalizedValueKind.Empty;

    /// <summary>
    /// Canonical numeric text form. Trailing zeros are stripped because <see cref="decimal"/>
    /// preserves the scale it was parsed with (<c>"3.50"</c> stays <c>3.50</c>) while
    /// JavaScript numbers do not. Without this, the text projection of the same stored value
    /// would differ between the two evaluators and <c>contains</c> on a numeric property
    /// would disagree. 29 placeholders covers decimal's full significant range.
    /// </summary>
    private const string NumberFormat = "0.#############################";

    /// <summary>
    /// Text projection used by the text operators, so a number or date can still be
    /// matched with <c>contains</c>. Uses invariant culture, the canonical numeric form and
    /// a round-trip date format so the projection is identical on both sides of the contract.
    /// </summary>
    public string AsText() => Kind switch
    {
        NormalizedValueKind.Empty => string.Empty,
        NormalizedValueKind.Boolean => Boolean!.Value ? "true" : "false",
        NormalizedValueKind.Number => Number!.Value.ToString(NumberFormat, CultureInfo.InvariantCulture),
        NormalizedValueKind.Date => Date!.Value.ToString("yyyy-MM-ddTHH:mm:ss.FFFFFFFK", CultureInfo.InvariantCulture),
        NormalizedValueKind.Text => Text!,
        NormalizedValueKind.Collection => string.Join(",", Items),
        _ => string.Empty,
    };

    /// <summary>
    /// Collection projection used by the collection operators, so a single value behaves
    /// as a one-item collection.
    /// </summary>
    public IReadOnlyList<string> AsItems() => Kind switch
    {
        NormalizedValueKind.Empty => Array.Empty<string>(),
        NormalizedValueKind.Collection => Items,
        _ => new[] { AsText() },
    };
}
