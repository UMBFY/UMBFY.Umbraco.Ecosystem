using System.Globalization;
using System.Text;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Design;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;

/// <summary>
/// Card background: the panel of a block (its look in Design &amp; Motion) with a colour, gradient, image or video of its
/// own, while the block's Background or Section style paints the band around it. The block carries the card's
/// background classes, so every text, link, button and nested card is coloured for the card by the rules that already
/// exist for a whole band; the paint itself moves to the panel (<c>umbfy-panel-painted</c> in umbfy-site.css).
/// A Hero has none: its Background paints the card already.
/// </summary>
public sealed partial class BlockAppearanceMapper
{
    internal const string PaintedPanelClass = "umbfy-panel-painted";

    private bool TryPaintPanel(
        IComponentDescriptor? component,
        IPublishedElement settings,
        BackgroundStyleValue? band,
        string? olderToken,
        List<string> classes,
        StringBuilder style,
        out bool dark)
    {
        dark = false;
        if (component?.Id == StarterKitConstants.HeroComponentId ||
            PublishedValues.Json<BackgroundStyleValue>(settings, SiteBuilderAliases.CardBackground) is not { } card ||
            card.Kind?.ToLowerInvariant() is null or BackgroundStyleValue.KindInherit or BackgroundStyleValue.KindTransparent)
        {
            return false;
        }

        List<string> cardClasses = [];
        StringBuilder cardStyle = new();
        dark = ApplyBackground(card, null, cardClasses, cardStyle);
        if (!cardClasses.Contains("umbfy-has-bg"))
        {
            return false; // for example an image that was deleted: the panel keeps its theme colour
        }

        List<string> bandClasses = [];
        StringBuilder bandStyle = new();
        ApplyBackground(band, olderToken, bandClasses, bandStyle);
        ApplySectionStyle(settings, bandClasses, bandClasses.Contains("umbfy-has-bg"));

        // The style's own class stays (padding, frame, eyebrow); its colours are the band's paint.
        classes.AddRange(bandClasses.Where(c => c.StartsWith("umbfy-section-style--", StringComparison.Ordinal)).Take(1));
        classes.Add(PaintedPanelClass);
        classes.AddRange(cardClasses);

        Dictionary<string, string> cardPaint = Declarations(cardStyle);
        string? scheme = SchemeOf(cardClasses);
        AppendStyle(style, "--umbfy-panel-color", cardPaint.GetValueOrDefault("background-color") ?? (scheme is null ? "transparent" : SchemeBackground(scheme)));
        AppendStyle(style, "--umbfy-panel-image", cardPaint.GetValueOrDefault("background-image") ?? "none");
        foreach ((string property, string value) in cardPaint)
        {
            switch (property)
            {
                case "background-color" or "background-image":
                    break;
                case "background-size" or "background-position" or "background-repeat":
                    AppendStyle(style, "--umbfy-panel-" + property["background-".Length..], value);
                    break;
                default:
                    AppendStyle(style, property, value);
                    break;
            }
        }

        // A component's own band (the brand colour of a CTA Banner) shows when nothing else paints it (umbfy-site.css).
        if (bandClasses.Contains("umbfy-bg-transparent"))
        {
            classes.Add("umbfy-bg-transparent");
        }

        AppendBand(bandClasses, Declarations(bandStyle), classes, style);
        return true;
    }

    /// <summary>The band around the card, as one <c>background</c> value: nothing but the card sits on it.</summary>
    private static void AppendBand(List<string> bandClasses, Dictionary<string, string> paint, List<string> classes, StringBuilder style)
    {
        string? scheme = SchemeOf(bandClasses);
        string? colour = paint.GetValueOrDefault("background-color")
            ?? (scheme is not null ? SchemeBackground(scheme) : null);
        bool styled = scheme is not null && !bandClasses.Contains("umbfy-has-bg"); // a Section style's colours, perhaps with a gradient
        string? image = paint.GetValueOrDefault("background-image");
        if (colour is null && image is null && !styled)
        {
            return;
        }

        string overlay = string.Empty;
        if (bandClasses.Contains("umbfy-has-overlay") && paint.TryGetValue("--umbfy-overlay-opacity", out string? opacity) &&
            double.TryParse(opacity, NumberStyles.Float, CultureInfo.InvariantCulture, out double strength))
        {
            string percent = Math.Round(strength * 100).ToString(CultureInfo.InvariantCulture);
            string tint = "color-mix(in srgb, " + paint.GetValueOrDefault("--umbfy-overlay-color", "#000") + " " + percent + "%, transparent)";
            overlay = "linear-gradient(" + tint + "," + tint + ")";
        }

        string placement = " " + paint.GetValueOrDefault("background-position", "center") + " / " +
            paint.GetValueOrDefault("background-size", "cover") + " " + paint.GetValueOrDefault("background-repeat", "no-repeat");
        string Layers(string picture) =>
            (overlay.Length == 0 ? string.Empty : overlay + ",") + picture + placement + " " + (colour ?? "transparent");

        classes.Add("umbfy-band-painted");
        AppendStyle(style, "--umbfy-band-paint", Layers(image ?? (styled ? "var(--umbfy-section-gradient, none)" : "none")));
        if (paint.GetValueOrDefault("--umbfy-bg-image-sm") is { } phone)
        {
            classes.Add("umbfy-band-has-mobile");
            AppendStyle(style, "--umbfy-band-paint-sm", Layers(phone));
        }

        if (paint.GetValueOrDefault("--umbfy-bg-video") is { } video)
        {
            classes.Add("umbfy-band-has-video");
            AppendStyle(style, "--umbfy-band-video", video);
            AppendStyle(style, "--umbfy-band-overlay", overlay.Length == 0 ? "none" : overlay);
        }
    }

    /// <summary>
    /// The look's shape without its colours: the rules of <c>umbfy-cd--preset-*</c> give a light panel dark text and a dark
    /// one light text, which the card's own background decides here. No look chosen: a card.
    /// </summary>
    private static IEnumerable<string> PaintedPanelClasses(ComponentDesign design)
    {
        const string Preset = "umbfy-cd--preset-";
        yield return "umbfy-cd--panel";
        yield return "umbfy-cd--painted-" + (design.Preset ?? "card");
        foreach (string name in design.CssClasses().Where(c => c != "umbfy-cd--panel" && !c.StartsWith(Preset, StringComparison.Ordinal)))
        {
            yield return name;
        }
    }

    private static string? SchemeOf(List<string> classes) =>
        classes.Find(c => c.StartsWith("umbfy-scheme--", StringComparison.Ordinal) && c != "umbfy-scheme--custom")?["umbfy-scheme--".Length..];

    private static string SchemeBackground(string scheme) => "var(" + ColorSchemes.Var(scheme, "bg") + ")";

    /// <summary>The declarations written by <see cref="ApplyBackground"/>. Addresses never hold a semicolon (SafeUrl).</summary>
    private static Dictionary<string, string> Declarations(StringBuilder style)
    {
        Dictionary<string, string> found = new(StringComparer.Ordinal);
        foreach (string part in style.ToString().Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int colon = part.IndexOf(':', StringComparison.Ordinal);
            if (colon > 0)
            {
                found[part[..colon]] = part[(colon + 1)..];
            }
        }

        return found;
    }
}
