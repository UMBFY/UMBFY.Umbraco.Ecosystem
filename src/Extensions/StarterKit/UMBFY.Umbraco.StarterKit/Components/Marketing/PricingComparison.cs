namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>
/// The rows of the Comparison Table (0.85), from the plans' own feature lines: no separate matrix to keep in step.
/// </summary>
/// <remarks>
/// A row per distinct feature, in the order the plans first list them; the same line in two plans (ignoring case)
/// is one row. A line written "Storage: 10 GB" is the row "Storage" with the value "10 GB" for that plan. A plan
/// that does not list a feature, or lists it as not included ("- SSO"), shows it as not included.
/// </remarks>
public static class PricingComparison
{
    /// <summary>Longest text before ": " that still reads as a row label rather than a sentence.</summary>
    private const int MaxLabelLength = 40;

    public sealed record Cell(bool Included, string? Value = null);

    public sealed record Row(string Label, IReadOnlyList<Cell> Cells);

    public static IReadOnlyList<Row> Rows(IReadOnlyList<PricingPlan> plans)
    {
        List<string> labels = [];
        Dictionary<string, Cell?[]> cells = new(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < plans.Count; i++)
        {
            foreach (PricingFeature feature in plans[i].Features ?? [])
            {
                (string label, string? value) = Split(feature.Text);
                if (!cells.TryGetValue(label, out Cell?[]? row))
                {
                    row = new Cell?[plans.Count];
                    cells[label] = row;
                    labels.Add(label);
                }

                // The first line for a feature in a plan wins.
                row[i] ??= new Cell(feature.Included, feature.Included ? value : null);
            }
        }

        return [.. labels.Select(label => new Row(label, [.. cells[label].Select(c => c ?? new Cell(false))]))];
    }

    /// <summary>"Storage: 10 GB" → ("Storage", "10 GB"); anything else is a label only.</summary>
    public static (string Label, string? Value) Split(string text)
    {
        int colon = text.IndexOf(": ", StringComparison.Ordinal);
        if (colon is > 0 and <= MaxLabelLength)
        {
            string value = text[(colon + 2)..].Trim();
            if (value.Length > 0)
            {
                return (text[..colon].Trim(), value);
            }
        }

        return (text.Trim(), null);
    }
}
