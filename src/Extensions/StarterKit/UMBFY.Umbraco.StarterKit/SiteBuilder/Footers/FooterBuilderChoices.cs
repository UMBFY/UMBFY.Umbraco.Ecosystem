namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;

/// <summary>
/// The stored values of the Footer Builder dropdowns. They are part of saved content, so values are only ever
/// added. Anything unknown (a value from a newer version, or a typo in a kit) reads as the first choice.
/// </summary>
public static class FooterBuilderChoices
{
    public static IReadOnlyList<string> ColumnWidths { get; } = ["equal", "wide-first", "wide-middle", "wide-last"];

    public static IReadOnlyList<string> PhoneLayouts { get; } = ["stack", "two", "center"];

    public static IReadOnlyList<string> ContactStyles { get; } = ["list", "large"];

    public static IReadOnlyList<string> SocialStyles { get; } = ["outline", "filled", "text"];

    public static IReadOnlyList<string> Alignments { get; } = ["start", "center", "end"];

    public static IReadOnlyList<string> LinkLayouts { get; } = ["list", "inline"];

    public static IReadOnlyList<string> ImageSizes { get; } = ["small", "medium", "large"];

    public static IReadOnlyList<string> TextStyles { get; } = ["standard", "statement"];

    public static IReadOnlyList<string> VerticalAlignments { get; } = ["start", "center", "end", "stretch"];

    /// <summary>The stored value when it is one of <paramref name="choices"/>, else the first choice.</summary>
    public static string Pick(IReadOnlyList<string> choices, string? value)
    {
        string normalized = value?.Trim().ToLowerInvariant() ?? string.Empty;
        foreach (string choice in choices)
        {
            if (string.Equals(choice, normalized, StringComparison.Ordinal))
            {
                return choice;
            }
        }

        return choices[0];
    }
}
