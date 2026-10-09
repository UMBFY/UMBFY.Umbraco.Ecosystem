using System.Globalization;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.Core;

namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Validates design token documents for supported values and stable identifiers.
/// </summary>
public sealed partial class DesignTokenValidator
{
    private static readonly Regex HexColor = HexColorPattern();
    private static readonly Regex CssLength = CssLengthPattern();

    public DesignTokenValidationResult Validate(DesignTokens tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);

        List<string> errors = [];

        if (!string.Equals(tokens.SchemaVersion, StarterKitSchemaVersions.DesignTokens, StringComparison.Ordinal))
        {
            errors.Add($"Unsupported design token schema version '{tokens.SchemaVersion}'.");
        }

        ValidateColor(tokens.Colors.Background, DesignTokenIds.ColorBackground, errors);
        ValidateColor(tokens.Colors.Surface, DesignTokenIds.ColorSurface, errors);
        ValidateColor(tokens.Colors.Foreground, DesignTokenIds.ColorForeground, errors);
        ValidateColor(tokens.Colors.Muted, DesignTokenIds.ColorMuted, errors);
        ValidateColor(tokens.Colors.Border, DesignTokenIds.ColorBorder, errors);
        ValidateColor(tokens.Colors.Accent, DesignTokenIds.ColorAccent, errors);
        ValidateColor(tokens.Colors.AccentForeground, DesignTokenIds.ColorAccentForeground, errors);

        if (string.IsNullOrWhiteSpace(tokens.Typography.SansFamily))
        {
            errors.Add($"{DesignTokenIds.FontFamilySans} must not be empty.");
        }

        if (string.IsNullOrWhiteSpace(tokens.Typography.DisplayFamily))
        {
            errors.Add($"{DesignTokenIds.FontFamilyDisplay} must not be empty.");
        }

        ValidateCssLength(tokens.Typography.BaseSize, DesignTokenIds.FontSizeBase, errors);
        ValidateCssLength(tokens.Typography.LargeSize, DesignTokenIds.FontSizeLg, errors);
        ValidateCssLength(tokens.Typography.ExtraLargeSize, DesignTokenIds.FontSizeXl, errors);

        if (tokens.Typography.RegularWeight is < 100 or > 900)
        {
            errors.Add($"{DesignTokenIds.FontWeightRegular} must be between 100 and 900.");
        }

        if (tokens.Typography.BoldWeight is < 100 or > 900)
        {
            errors.Add($"{DesignTokenIds.FontWeightBold} must be between 100 and 900.");
        }

        ValidateCssLength(tokens.Spacing.Space1, DesignTokenIds.Space1, errors);
        ValidateCssLength(tokens.Spacing.Space2, DesignTokenIds.Space2, errors);
        ValidateCssLength(tokens.Spacing.Space3, DesignTokenIds.Space3, errors);
        ValidateCssLength(tokens.Spacing.Space4, DesignTokenIds.Space4, errors);
        ValidateCssLength(tokens.Spacing.Space6, DesignTokenIds.Space6, errors);
        ValidateCssLength(tokens.Spacing.Space8, DesignTokenIds.Space8, errors);

        ValidateCssLength(tokens.Containers.Narrow, DesignTokenIds.ContainerNarrow, errors);
        ValidateCssLength(tokens.Containers.Default, DesignTokenIds.ContainerDefault, errors);
        ValidateCssLength(tokens.Containers.Wide, DesignTokenIds.ContainerWide, errors);

        ValidateCssLength(tokens.Breakpoints.Small, DesignTokenIds.BreakpointSm, errors);
        ValidateCssLength(tokens.Breakpoints.Medium, DesignTokenIds.BreakpointMd, errors);
        ValidateCssLength(tokens.Breakpoints.Large, DesignTokenIds.BreakpointLg, errors);
        ValidateCssLength(tokens.Breakpoints.ExtraLarge, DesignTokenIds.BreakpointXl, errors);

        foreach (KeyValuePair<string, string> extension in tokens.Extensions)
        {
            if (string.IsNullOrWhiteSpace(extension.Key))
            {
                errors.Add("Extension token ids must not be empty.");
                continue;
            }

            if (DesignTokenIds.All.Contains(extension.Key, StringComparer.Ordinal))
            {
                errors.Add($"Extension token id '{extension.Key}' collides with a built-in token id.");
            }

            if (string.IsNullOrWhiteSpace(extension.Value))
            {
                errors.Add($"Extension token '{extension.Key}' must not be empty.");
            }
        }

        return errors.Count == 0
            ? DesignTokenValidationResult.Success()
            : DesignTokenValidationResult.Failure(errors);
    }

    private static void ValidateColor(string value, string tokenId, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(value) || !HexColor.IsMatch(value))
        {
            errors.Add($"{tokenId} must be a #RGB or #RRGGBB hex color.");
        }
    }

    private static void ValidateCssLength(string value, string tokenId, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(value) || !CssLength.IsMatch(value))
        {
            errors.Add($"{tokenId} must be a CSS length (px, rem, em, or %).");
        }
    }

    [GeneratedRegex("^#([0-9A-Fa-f]{3}|[0-9A-Fa-f]{6})$", RegexOptions.CultureInvariant)]
    private static partial Regex HexColorPattern();

    [GeneratedRegex(@"^\d+(\.\d+)?(px|rem|em|%)$", RegexOptions.CultureInvariant)]
    private static partial Regex CssLengthPattern();
}

/// <summary>
/// Result of design token validation.
/// </summary>
public sealed class DesignTokenValidationResult
{
    private DesignTokenValidationResult(bool isValid, IReadOnlyList<string> errors)
    {
        IsValid = isValid;
        Errors = errors;
    }

    public bool IsValid { get; }

    public IReadOnlyList<string> Errors { get; }

    public string FailureMessage =>
        Errors.Count == 0
            ? string.Empty
            : string.Join(CultureInfo.InvariantCulture.TextInfo.ListSeparator + " ", Errors);

    public static DesignTokenValidationResult Success() => new(true, Array.Empty<string>());

    public static DesignTokenValidationResult Failure(IReadOnlyList<string> errors) =>
        new(false, errors);
}
