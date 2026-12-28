using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>
/// A theme recipe with its colours replaced by the Colours tab's values on an unsaved draft (0.105), for the
/// backoffice's live colour schemes. Only colours change; everything else is the saved recipe.
/// </summary>
public static partial class DraftColors
{
    private static readonly HashSet<string> BackgroundWords = ["white", "warm", "cool", "tinted"];

    public static ThemeRecipe Apply(ThemeRecipe saved, IReadOnlyDictionary<string, string?> draft)
    {
        RecipeColors s = saved.Colors;
        RecipeColors colors = new()
        {
            // The primary is never empty: an empty or broken draft value keeps the saved one.
            Primary = Hex(draft, "colorPrimary", out string? primary) && primary is not null ? primary : s.Primary,
            PrimaryHover = Pick(draft, "colorPrimaryHover", s.PrimaryHover),
            Secondary = Pick(draft, "colorSecondary", s.Secondary),
            Accent = Pick(draft, "colorAccent", s.Accent),
            Background = Background(draft, s.Background),
            Text = Pick(draft, "colorText", s.Text),
            Heading = Pick(draft, "colorHeading", s.Heading),
            LinkHover = Pick(draft, "colorLinkHover", s.LinkHover),
            Dark = Pick(draft, "colorDark", s.Dark),
        };

        // The recipe has no copy constructor; its own JSON is the complete copy, and Parse normalises it as a save does.
        JsonNode node = JsonNode.Parse(saved.ToJson())!;
        node["colors"] = JsonSerializer.SerializeToNode(colors, ThemeRecipe.Json);
        return ThemeRecipe.Parse(node.ToJsonString()) ?? saved;
    }

    /// <summary>The draft's value when it is a colour, null when the field was emptied (derived), else the saved value.</summary>
    private static string? Pick(IReadOnlyDictionary<string, string?> draft, string alias, string? saved) =>
        !draft.ContainsKey(alias) ? saved : Hex(draft, alias, out string? hex) ? hex : string.IsNullOrWhiteSpace(draft[alias]) ? null : saved;

    private static string Background(IReadOnlyDictionary<string, string?> draft, string saved)
    {
        if (!draft.TryGetValue("colorBackground", out string? raw) || string.IsNullOrWhiteSpace(raw))
        {
            return saved;
        }

        string v = raw.Trim().ToLowerInvariant();
        return BackgroundWords.Contains(v) || HexPattern().IsMatch(v) ? v : saved;
    }

    private static bool Hex(IReadOnlyDictionary<string, string?> draft, string alias, out string? hex)
    {
        hex = draft.TryGetValue(alias, out string? raw) ? raw?.Trim() : null;
        if (hex is not null && HexPattern().IsMatch(hex))
        {
            return true;
        }

        hex = null;
        return false;
    }

    [GeneratedRegex("^#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{6})$")]
    private static partial Regex HexPattern();
}
