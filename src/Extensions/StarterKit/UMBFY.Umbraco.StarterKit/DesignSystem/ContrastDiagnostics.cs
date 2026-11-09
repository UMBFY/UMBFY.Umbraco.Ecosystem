namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// WCAG 2.2 AA contrast diagnostics for text/background pairs.
/// Warnings are informational — they do not prove a complete component is accessible.
/// </summary>
public static class ContrastDiagnostics
{
    public sealed record Finding(
        string ForegroundTokenId,
        string BackgroundTokenId,
        string ForegroundValue,
        string BackgroundValue,
        double? Ratio,
        bool MeetsAaNormalText,
        string Message);

    public static IReadOnlyList<Finding> Evaluate(DesignTokens tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        IReadOnlyDictionary<string, string> flat = tokens.ToFlatTokenMap();
        List<(string Fg, string Bg)> pairs =
        [
            (DesignTokenIds.ColorTextPrimary, DesignTokenIds.ColorSurfacePage),
            (DesignTokenIds.ColorTextPrimary, DesignTokenIds.ColorSurfacePrimary),
            (DesignTokenIds.ColorTextHeading, DesignTokenIds.ColorSurfacePage),
            (DesignTokenIds.ColorTextMuted, DesignTokenIds.ColorSurfacePage),
            (DesignTokenIds.ColorButtonPrimaryFg, DesignTokenIds.ColorButtonPrimaryBg),
            (DesignTokenIds.ColorTextInverse, DesignTokenIds.ColorSurfaceInverse),
            (DesignTokenIds.ColorTextLink, DesignTokenIds.ColorSurfacePage),
            (DesignTokenIds.ColorTextLinkHover, DesignTokenIds.ColorSurfacePage),
        ];

        List<Finding> findings = [];
        foreach ((string fgId, string bgId) in pairs)
        {
            if (!flat.TryGetValue(fgId, out string? fg) || !flat.TryGetValue(bgId, out string? bg))
            {
                continue;
            }

            double? ratio = CssValueValidation.TryGetContrastRatio(fg, bg);
            bool meets = ratio is >= 4.5;
            findings.Add(new Finding(
                fgId,
                bgId,
                fg,
                bg,
                ratio,
                meets,
                ratio is null
                    ? $"Unable to compute contrast for {fgId} on {bgId} (non-hex colors)."
                    : meets
                        ? $"PASS AA normal text: {fgId} on {bgId} ({CssValueValidation.FormatRatio(ratio.Value)}:1)."
                        : $"WARN AA normal text: {fgId} on {bgId} ({CssValueValidation.FormatRatio(ratio.Value)}:1) is below 4.5:1."));
        }

        return findings;
    }
}
