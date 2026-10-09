using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine;

namespace UMBFY.Umbraco.StarterKit.Api;

/// <summary>
/// Builds token color previews from an effective theme for property editor UIs.
/// </summary>
public interface IThemeColorPreviewService
{
    IReadOnlyList<StarterKitColorPreview> BuildColorPreviews(EffectiveTheme effective);
}

public sealed class ThemeColorPreviewService : IThemeColorPreviewService
{
    public IReadOnlyList<StarterKitColorPreview> BuildColorPreviews(EffectiveTheme effective)
    {
        IReadOnlyDictionary<string, string> light = effective.Tokens.ToFlatTokenMap();
        IReadOnlyDictionary<string, string> dark = effective.Tokens.ToFlatDarkTokenMap();
        List<StarterKitColorPreview> previews = [];

        foreach (string tokenId in DesignTokenIds.All.Where(id => id.StartsWith("color.", StringComparison.Ordinal)))
        {
            if (!light.TryGetValue(tokenId, out string? lightValue))
            {
                continue;
            }

            dark.TryGetValue(tokenId, out string? darkValue);
            previews.Add(new StarterKitColorPreview
            {
                TokenId = tokenId,
                Category = Categorize(tokenId),
                LightValue = lightValue,
                DarkValue = darkValue,
            });
        }

        return previews;
    }

    private static string Categorize(string tokenId) =>
        tokenId switch
        {
            _ when tokenId.StartsWith("color.button.", StringComparison.Ordinal) => "button",
            _ when tokenId.StartsWith("color.status.", StringComparison.Ordinal) => "status",
            _ when tokenId.StartsWith("color.text.", StringComparison.Ordinal) => "text",
            _ when tokenId.StartsWith("color.border.", StringComparison.Ordinal) => "border",
            _ when tokenId.StartsWith("color.surface.", StringComparison.Ordinal) => "surface",
            _ when tokenId.Contains("primary", StringComparison.Ordinal) ||
                   tokenId.Contains("secondary", StringComparison.Ordinal) ||
                   tokenId.Contains("accent", StringComparison.Ordinal) => "brand",
            _ => "custom",
        };
}
