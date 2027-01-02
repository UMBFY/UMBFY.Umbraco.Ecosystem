using System.Text;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using Microsoft.AspNetCore.Http;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Design;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;

/// <summary>
/// Render-ready, theme-agnostic appearance for one block. Everything is expressed as UMBFY utility
/// classes or <c>var(--umbfy-*)</c> token references, so any theme (and any future theme) styles
/// the block without component-specific CSS.
/// </summary>
public sealed record BlockAppearance(
    string VariantId,
    IReadOnlyList<string> Classes,
    string? InlineStyle,
    string? AnchorId,
    bool Hidden)
{
    public string ClassAttribute => string.Join(' ', Classes);

    public static BlockAppearance Default(string variantId) => new(variantId, [], null, null, false);
}

/// <summary>
/// Maps a block's settings element (written with the UMBFY appearance editors) to
/// <see cref="BlockAppearance"/>. Unknown, legacy, or unsafe values are ignored rather than rendered.
/// </summary>
public interface IBlockAppearanceMapper
{
    BlockAppearance Map(IComponentDescriptor? component, IPublishedElement? settings);

    /// <summary>Resolves a stored variant value (including legacy values) to a supported variant id.</summary>
    string ResolveVariant(IComponentDescriptor? component, string? stored);
}

public sealed partial class BlockAppearanceMapper : IBlockAppearanceMapper
{
    /// <summary>Legacy variant values written by schema v4 dropdowns, mapped to registry ids.</summary>
    private static readonly IReadOnlyDictionary<string, string> LegacyVariantAliases =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["split"] = "split-left",
            ["mediaBackground"] = "background",
            ["media-background"] = "background",
            ["fullBleed"] = "full-background",
        };

    private static readonly HashSet<string> SpacingPresets = new(StringComparer.OrdinalIgnoreCase)
    {
        "none", "compact", "comfortable", "spacious", "extra-spacious",
    };

    private static readonly HashSet<string> ContainerWidths = new(StringComparer.OrdinalIgnoreCase)
    {
        "narrow", "default", "standard", "wide", "extra-wide", "full",
    };

    private static readonly HashSet<string> Alignments = new(StringComparer.OrdinalIgnoreCase)
    {
        "start", "center", "end",
    };

    private static readonly HashSet<string> VerticalAlignments = new(StringComparer.OrdinalIgnoreCase)
    {
        "start", "center", "end", "stretch",
    };

    private static readonly string[] Breakpoints = ["mobile", "tablet", "desktop"];

    private readonly IUmbfyMediaResolver _media;
    private readonly IComponentVariantResolver _variants;
    private readonly IHttpContextAccessor? _http;
    private readonly IActiveSectionStyles? _sections;

    public BlockAppearanceMapper(
        IUmbfyMediaResolver media,
        IComponentVariantResolver variants,
        IHttpContextAccessor? http = null,
        IActiveSectionStyles? sections = null)
    {
        _media = media;
        _variants = variants;
        _http = http;
        _sections = sections;
    }

    public string ResolveVariant(IComponentDescriptor? component, string? stored)
    {
        if (component is null)
        {
            return string.IsNullOrWhiteSpace(stored) ? "default" : SafeToken(stored);
        }

        string? candidate = stored?.Trim();
        if (!string.IsNullOrEmpty(candidate))
        {
            // Accept the id, the display name, or a legacy alias.
            ComponentVariant? byName = component.SupportedVariants.FirstOrDefault(v =>
                string.Equals(v.Name, candidate, StringComparison.OrdinalIgnoreCase));
            if (byName is not null)
            {
                return byName.Id;
            }

            // A legacy alias only stands in for a value the component does not have itself. (0.94: "split" was
            // always rewritten to "split-left", so every component with its own "split" style — Team, Process,
            // Statistics, Logo Cloud, Icon List, Countdown, Video, CTA Banner, Testimonials, Text Section — fell
            // back to its default when Side by Side was picked.)
            bool own = component.SupportedVariants.Any(v => string.Equals(v.Id, candidate, StringComparison.OrdinalIgnoreCase));
            if (!own && LegacyVariantAliases.TryGetValue(candidate, out string? mapped))
            {
                candidate = mapped;
            }
        }

        return _variants.Resolve(component, candidate).Id;
    }

    public BlockAppearance Map(IComponentDescriptor? component, IPublishedElement? settings)
    {
        string variant = ResolveVariant(component, PublishedValues.Text(settings, "variant"));
        if (settings is null)
        {
            return BlockAppearance.Default(variant);
        }

        List<string> classes = [];
        StringBuilder style = new();

        // ADR-0022 (amended by ADR-0034): the block's section style (level 3) is the band it starts from, its own
        // Background (level 5) wins. One exception: the older "Theme colour" Background (kind semantic, which the
        // editor marks "Older setting", and the pre-0.67 free-text token) gives way to a Section style the editor
        // picked on the block when that style has colours of its own. Starter content set that older colour on
        // most bands, so picking a coloured style changed nothing. A colour scheme, gradient, custom colour,
        // image, video or Transparent chosen in the current Background picker still wins.
        bool styleColours = ExplicitSectionStyle(settings) is { } picked && _sections?.PaintsColours(picked) == true;
        BackgroundStyleValue? background = styleColours && HasOlderColour(settings)
            ? null
            : PublishedValues.Json<BackgroundStyleValue>(settings, "background");
        string? olderToken = background is null && styleColours ? null : PublishedValues.Text(settings, "backgroundToken");

        // A card with a background of its own: the whole block takes that background's text colours, because all its
        // content sits on the card, and the block's own background is only the paint around it.
        if (TryPaintPanel(component, settings, background, olderToken, classes, style, out bool darkPanel))
        {
            return Finish(component, variant, settings, classes, style, darkPanel, ownSurface: true, paintedPanel: true);
        }

        bool darkSurface = ApplyBackground(background, olderToken, classes, style);

        // A block that paints its own surface keeps the style's padding, frame and alignment but not its colour
        // scheme, so the two never put competing scheme classes on one element.
        bool ownSurface = classes.Contains("umbfy-has-bg");
        if (ApplySectionStyle(settings, classes, ownSurface) && !ownSurface)
        {
            darkSurface = true;
        }

        // The colours of the band are the style's: a component's own built-in band (the CTA Banner's and the
        // Newsletter banner's brand colour, and the buttons inverted on it) steps aside for them (umbfy-site.css).
        if (styleColours && !ownSurface)
        {
            classes.Add(SectionColoursClass);
        }

        return Finish(component, variant, settings, classes, style, darkSurface, ownSurface, paintedPanel: false);
    }

    private BlockAppearance Finish(
        IComponentDescriptor? component,
        string variant,
        IPublishedElement settings,
        List<string> classes,
        StringBuilder style,
        bool darkSurface,
        bool ownSurface,
        bool paintedPanel)
    {
        if (darkSurface)
        {
            // Dark/brand/image background: accents follow the text colour and text switches to the theme's
            // inverse colour so headings and body stay readable. (The Text Colour of blocks saved before 0.67 is
            // no longer read anywhere since 0.78; text colours come from the background's scheme.)
            classes.Add("umbfy-on-dark");

            // A scheme's own text colour is the readable one: a theme with a light accent has dark text on it.
            if (!classes.Contains("umbfy-scheme"))
            {
                // Set for every band, so a band inside another one never inherits the outer one's text colour.
                string ink = !paintedPanel && BandScheme(settings) is { } band
                    ? "var(" + ColorSchemes.Var(band, "fg") + ",var(--umbfy-color-text-inverse))"
                    : "var(--umbfy-color-text-inverse)";
                AppendStyle(style, "--umbfy-band-fg", ink);
                AppendStyle(style, "color", ink);
            }
        }

        ApplySpacing(settings, "spacing", "umbfy-pad-", classes, style);
        ApplyGap(settings, classes, style);
        ApplyLayout(settings, classes);
        ApplyTypography(settings, classes, style);
        ApplyResponsive(settings, classes);
        ApplyGridLayout(settings, classes, style);
        ApplyCssClass(settings, classes);

        string? containerWidth = PublishedValues.Text(settings, "mediaWidth");
        if (containerWidth is not null && ContainerWidths.Contains(containerWidth))
        {
            classes.Add("umbfy-media-width-" + containerWidth.ToLowerInvariant());
        }

        string? anchor = SanitizeAnchor(PublishedValues.Text(settings, SiteBuilderAliases.AnchorId));
        bool hidden = PublishedValues.Bool(settings, SiteBuilderAliases.HideBlock);

        // SK-08.4.6: styling and motion choices; an animated block asks the layout for the motion runtime.
        ComponentDesign design = ComponentDesign.Parse(PublishedValues.JsonText(settings, SiteBuilderAliases.ComponentDesign));
        classes.AddRange(paintedPanel ? PaintedPanelClasses(design) : design.CssClasses());

        // An Inverted panel is a dark surface of its own, so its content takes the dark-surface text colours:
        // headings, muted text, links, tabs, accordion titles and the cards inside it (they were left in the
        // light theme's colours, some at 1:1 on the panel). The content sits on the panel, not on the block's
        // background, so this holds when the block has a background or section style of its own too: the panel
        // re-declares the text colours a light background would set (umbfy-site.css). A colour scheme keeps its
        // own colours, and so does a hero whose own Background paints that panel (umbfy-hero--panel-surface).
        bool heroPanelPainted = ownSurface && component?.Id == StarterKitConstants.HeroComponentId &&
            FoundationMarkupRenderer.HeroUsesPanelSurface(string.Join(' ', classes));
        if (design.Preset == "inverted" && !paintedPanel && !heroPanelPainted && !classes.Contains("umbfy-scheme") && !classes.Contains("umbfy-on-dark"))
        {
            classes.Add("umbfy-on-dark");
        }
        if (design.NeedsMotion && !hidden && _http?.HttpContext is { } http)
        {
            UmbfyMotion.Require(http);
        }

        return new BlockAppearance(
            variant,
            classes.Distinct(StringComparer.Ordinal).ToArray(),
            style.Length == 0 ? null : style.ToString(),
            anchor,
            hidden);
    }

    /// <summary>On a block whose picked Section style paints its colours (ADR-0034).</summary>
    public const string SectionColoursClass = "umbfy-section-colours";

    /// <summary>The style id the editor picked on the block itself; null for "Theme default".</summary>
    private static string? ExplicitSectionStyle(IPublishedElement settings)
    {
        SectionStyleValue? value = PublishedValues.Json<SectionStyleValue>(settings, "sectionStyle");
        return value is null || value.Mode == StyleValueMode.Inherit || string.IsNullOrWhiteSpace(value.StyleId)
            ? null
            : value.StyleId;
    }

    /// <summary>
    /// Whether the block's Background is the older "Theme colour" option, or the pre-0.67 free-text token that
    /// stands in when no Background is chosen.
    /// </summary>
    internal static bool HasOlderColour(IPublishedElement settings)
    {
        BackgroundStyleValue? background = PublishedValues.Json<BackgroundStyleValue>(settings, "background");
        string? kind = background?.Kind?.ToLowerInvariant();
        return kind == BackgroundStyleValue.KindSemantic
               || (kind is null or BackgroundStyleValue.KindInherit && TokenVar(PublishedValues.Text(settings, "backgroundToken")) is not null);
    }

    /// <summary>
    /// The band style the editor picked from the theme (Theme, Sections tab), and whether its colour scheme is a
    /// dark one. A band with no choice of its own takes the theme's Base Content Section; an unknown id adds
    /// nothing.
    /// </summary>
    private bool ApplySectionStyle(IPublishedElement settings, List<string> classes, bool ownSurface)
    {
        if (_sections is null)
        {
            return false;
        }

        // "Theme default" is the theme's Base Content Section. It applies to the page's bands only: a block inside
        // another block's area sits in that band already, and header and footer rows are not content sections.
        SectionStyleValue? value = PublishedValues.Json<SectionStyleValue>(settings, "sectionStyle");
        string? styleId = value is null || value.Mode == StyleValueMode.Inherit || string.IsNullOrWhiteSpace(value.StyleId)
            ? null
            : value.StyleId;
        styleId ??= _sections.ContentBand ? SectionStyleCatalog.DefaultId : null;
        if (styleId is null)
        {
            return false;
        }

        IReadOnlyList<string> styleClasses = _sections.ClassesFor(styleId);
        if (styleClasses.Count == 0)
        {
            return false;
        }

        if (ownSurface)
        {
            classes.Add(styleClasses[0]);
            return false;
        }

        classes.AddRange(styleClasses);
        return styleClasses.Any(c => c.StartsWith("umbfy-scheme--", StringComparison.Ordinal) &&
                                     IsDarkScheme(c["umbfy-scheme--".Length..]));
    }

    /// <summary>Background tokens that need light text in every UMBFY theme.</summary>
    private static readonly HashSet<string> DarkSurfaceTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "color.surface.inverse", "color.primary", "color.primary-hover", "color.primary-active",
        "color.secondary", "color.secondary-hover", "color.accent", "color.accent-hover",
        "color.button.primary.bg", "color.button.primary.hover", "color.foreground", "color.text.primary",
        "color.status.success", "color.status.error", "color.status.info", "color.status.warning",
    };

    /// <summary>Built-in colour schemes whose backgrounds are typically dark enough for inverse text.</summary>
    private static readonly HashSet<string> DarkSchemes = new(StringComparer.OrdinalIgnoreCase)
    {
        "brand", "brand-secondary", "accent", "dark", "success", "warning", "error",
    };

    /// <summary>
    /// The colour scheme that has a theme colour as its background, whose text colour is therefore readable on it
    /// (a theme with an orange or teal primary has dark text there); null for other backgrounds.
    /// </summary>
    private static string? BandScheme(IPublishedElement settings)
    {
        BackgroundStyleValue? background = PublishedValues.Json<BackgroundStyleValue>(settings, "background");
        return string.Equals(background?.Kind, BackgroundStyleValue.KindSemantic, StringComparison.OrdinalIgnoreCase)
            ? background!.ColorTokenId?.Trim().ToLowerInvariant() switch
            {
                "color.primary" or "color.button.primary.bg" => "brand",
                "color.secondary" => "brand-secondary",
                "color.accent" => "accent",
                "color.status.success" => "success",
                "color.status.warning" => "warning",
                "color.status.error" => "error",
                _ => null,
            }
            : null;
    }

    internal static bool IsDarkSurface(string? tokenId) => tokenId is not null && DarkSurfaceTokens.Contains(tokenId);

    /// <summary>
    /// A built-in dark scheme, or the scheme a Section style generates for a dark hex colour (a navy band: its
    /// ghost and text-link buttons, and everything else that reads <c>umbfy-on-dark</c>, switch to light text).
    /// </summary>
    internal static bool IsDarkScheme(string? schemeId) =>
        schemeId is not null && (DarkSchemes.Contains(schemeId) || SectionSurfaceColours.IsDarkLiteral(schemeId));

    /// <summary>Applies the background and returns whether the surface needs light (inverse) text.</summary>
    private bool ApplyBackground(BackgroundStyleValue? background, string? olderToken, List<string> classes, StringBuilder style)
    {
        string? kind = background?.Kind?.ToLowerInvariant();

        if (background is not null && kind == BackgroundStyleValue.KindScheme && SchemeId(background.SchemeId) is { } scheme)
        {
            // SK-08.12: a colour scheme brings its own text, link and border colours.
            AddScheme(classes, scheme);
            classes.Add("umbfy-has-bg");
            ApplyOverlay(background, classes, style);
            return IsDarkScheme(scheme);
        }

        if (background is not null && kind == BackgroundStyleValue.KindGradient &&
            background.Gradient is { } gradient && SchemeId(gradient.From) is { } from && SchemeId(gradient.To) is { } to)
        {
            AppendStyle(style, "background-image", ThemeEngine.Designer.GradientCss.Build(
                gradient.Type,
                gradient.Angle,
                "var(" + ColorSchemes.Var(from, "bg") + ")",
                "var(" + ColorSchemes.Var(to, "bg") + ")"));
            string schemeForText = SchemeId(background.SchemeId) ?? from;
            AddScheme(classes, schemeForText);
            classes.Add("umbfy-has-bg");
            ApplyOverlay(background, classes, style);
            return IsDarkScheme(schemeForText) || IsDarkScheme(from) || IsDarkScheme(to);
        }

        if (background is not null && kind == BackgroundStyleValue.KindSemantic && TokenVar(background.ColorTokenId) is { } semantic)
        {
            AppendStyle(style, "background-color", semantic);
            classes.Add("umbfy-has-bg");
            ApplyOverlay(background, classes, style);
            return IsDarkSurface(background.ColorTokenId!.Trim());
        }

        if (background is not null && kind == BackgroundStyleValue.KindCustom &&
            CssValueValidation.IsColor(background.CustomColor) &&
            !CssValueValidation.ContainsUnsafeCss(background.CustomColor))
        {
            string custom = background.CustomColor!.Trim();
            AppendStyle(style, "background-color", custom);
            classes.Add("umbfy-has-bg");
            ApplyOverlay(background, classes, style);
            return ColorMath.Normalize(custom) is { } hex && ColorMath.IsDark(hex);
        }

        if (background is not null && kind == BackgroundStyleValue.KindMedia && background.MediaKey is Guid key)
        {
            string? url = _media.UrlForKey(key);
            if (SafeUrl(url) is { } safe)
            {
                AppendStyle(style, "background-image", "url('" + safe + "')");
                classes.Add("umbfy-has-bg");
                classes.Add("umbfy-has-bg-image");
                if (background.Fit is "contain" or "cover" or "auto")
                {
                    AppendStyle(style, "background-size", background.Fit);
                }

                // 0.105: a pattern or a small picture can tile; the stylesheet's default stays no-repeat.
                if (background.Repeat is { } repeat && BackgroundStyleValue.Repeats.Contains(repeat) && repeat != "no-repeat")
                {
                    AppendStyle(style, "background-repeat", repeat);
                }

                if (BackgroundPosition(background.Position, background.FocalPoint) is { } position)
                {
                    AppendStyle(style, "background-position", position);
                }

                if (background.MobileMediaKey is Guid mobileKey && SafeUrl(_media.UrlForKey(mobileKey)) is { } mobile)
                {
                    AppendStyle(style, "--umbfy-bg-image-sm", "url('" + mobile + "')");
                    classes.Add("umbfy-has-bg-mobile");
                }

                // SK-08.12: a scheme on an image colours the overlay and the text in one choice.
                string? imageScheme = SchemeId(background.SchemeId);
                if (imageScheme is not null)
                {
                    AddScheme(classes, imageScheme);
                    AddLightMedia(background, imageScheme, classes);
                }

                ApplyOverlay(background, classes, style);
                // Photos/videos are treated as dark surfaces; overlay + inverse text keep copy readable.
                // A light scheme on the image still paints readable scheme fg via .umbfy-scheme.
                return true;
            }
        }
        else if (background is not null && kind == BackgroundStyleValue.KindVideo && background.MediaKey is Guid videoKey &&
                 VideoUrl(_media.UrlForKey(videoKey)) is { } video)
        {
            // 0.105: the video itself is added by umbfy-bg-video.js, which reads it from --umbfy-bg-video; the
            // poster is an ordinary background image, so it shows without JavaScript and for reduced motion.
            AppendStyle(style, "--umbfy-bg-video", "url('" + video + "')");
            classes.Add("umbfy-has-bg");
            classes.Add("umbfy-has-bg-image");
            classes.Add("umbfy-has-bg-video");
            if (background.PosterMediaKey is Guid posterKey && SafeUrl(_media.UrlForKey(posterKey)) is { } poster)
            {
                AppendStyle(style, "background-image", "url('" + poster + "')");
            }

            if (SchemeId(background.SchemeId) is { } videoScheme)
            {
                AddScheme(classes, videoScheme);
                if (background.OverlayOpacity is > 0)
                {
                    AddLightMedia(background, videoScheme, classes);
                }
            }

            ApplyOverlay(background, classes, style);
            return true;
        }
        else if (background is not null && kind == BackgroundStyleValue.KindTransparent)
        {
            AppendStyle(style, "background", "transparent");
            // A component with a band of its own colour (CTA Banner, Newsletter banner) drops that band and its
            // light text with it; the inline background alone left white text on the page.
            classes.Add("umbfy-bg-transparent");
        }
        else if (TokenVar(olderToken) is { } legacy)
        {
            // Legacy schema v1-v3 free-text token field.
            AppendStyle(style, "background-color", legacy);
            classes.Add("umbfy-has-bg");
            ApplyOverlay(background, classes, style);
            return IsDarkSurface(olderToken);
        }

        // Overlay strength/colour from Style → Background (image, Hero content photo/video, etc.).
        ApplyOverlay(background, classes, style);
        return false;
    }

    /// <summary>
    /// Applies Style → Background overlay vars for any background kind. Used for Style media images and for
    /// Heroes whose photo/video comes from Content media with overlay controlled in Style.
    /// </summary>
    private static void ApplyOverlay(BackgroundStyleValue? background, List<string> classes, StringBuilder style)
    {
        if (background is null)
        {
            return;
        }

        string? overlayScheme = SchemeId(background.SchemeId);
        if (TokenVar(background.OverlayTokenId) is { } overlay)
        {
            AppendStyle(style, "--umbfy-overlay-color", overlay);
        }
        else if (overlayScheme is not null &&
                 string.Equals(background.Kind, BackgroundStyleValue.KindMedia, StringComparison.OrdinalIgnoreCase))
        {
            AppendStyle(style, "--umbfy-overlay-color", "var(" + ColorSchemes.Var(overlayScheme, "bg") + ")");
        }
        else if (overlayScheme is not null && background.OverlayOpacity is > 0)
        {
            AppendStyle(style, "--umbfy-overlay-color", "var(" + ColorSchemes.Var(overlayScheme, "bg") + ")");
        }

        if (background.OverlayOpacity is double opacity && opacity > 0)
        {
            double clamped = Math.Clamp(opacity, 0, 0.95);
            AppendStyle(style, "--umbfy-overlay-opacity", clamped.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
            classes.Add("umbfy-has-overlay");
        }
    }

    /// <summary>A scheme id safe to emit (built-in or a custom id defined by the theme), else null.</summary>
    internal static string? SchemeId(string? id)
    {
        string? trimmed = id?.Trim().ToLowerInvariant();
        return ColorSchemes.IsValidId(trimmed) ? trimmed : null;
    }

    /// <summary>
    /// A photo or video under a light scheme gets a light layer and that scheme's dark text, not the light text of
    /// every other photo. An overlay colour picked by itself says nothing about the text, so it changes nothing.
    /// </summary>
    private static void AddLightMedia(BackgroundStyleValue background, string scheme, List<string> classes)
    {
        if (!IsDarkScheme(scheme) && TokenVar(background.OverlayTokenId) is null)
        {
            classes.Add("umbfy-light-media");
        }
    }

    private static void AddScheme(List<string> classes, string scheme)
    {
        classes.Add("umbfy-scheme");
        classes.Add("umbfy-scheme--" + scheme);
        if (!ColorSchemes.IsBuiltIn(scheme))
        {
            classes.Add("umbfy-scheme--custom");
        }
    }

    private static readonly string[] Positions = ["center", "top", "bottom", "left", "right"];

    /// <summary>A named position, else a focal point stored as <c>x,y</c> (0–1), else null.</summary>
    internal static string? BackgroundPosition(string? position, string? focalPoint)
    {
        if (position?.Trim().ToLowerInvariant() is { } named && Positions.Contains(named))
        {
            return named;
        }

        string[] parts = (focalPoint ?? string.Empty).Split(',', StringSplitOptions.TrimEntries);
        if (parts.Length == 2 &&
            double.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double x) &&
            double.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double y) &&
            x is >= 0 and <= 1 && y is >= 0 and <= 1)
        {
            return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Math.Round(x * 100, 1)}% {Math.Round(y * 100, 1)}%");
        }

        return null;
    }

    private static void ApplySpacing(
        IPublishedElement settings,
        string alias,
        string classPrefix,
        List<string> classes,
        StringBuilder? style)
    {
        SpacingStyleValue? spacing = PublishedValues.Json<SpacingStyleValue>(settings, alias);
        if (spacing is null || spacing.Mode == StyleValueMode.Inherit)
        {
            return;
        }

        if (spacing.Mode == StyleValueMode.Preset && spacing.Preset is { } preset && SpacingPresets.Contains(preset))
        {
            classes.Add(classPrefix + preset.ToLowerInvariant());
            return;
        }

        if (style is not null && spacing.Mode == StyleValueMode.Custom && spacing.CustomBox is { } box)
        {
            AppendSpacing(style, "padding-top", box.Top);
            AppendSpacing(style, "padding-bottom", box.Bottom);
            AppendSpacing(style, "padding-left", box.Left);
            AppendSpacing(style, "padding-right", box.Right);
        }
    }

    /// <summary>Gap between items: a preset class, or a custom length (the Spacing picker's top value) as a variable.</summary>
    private static void ApplyGap(IPublishedElement settings, List<string> classes, StringBuilder style)
    {
        ApplySpacing(settings, "gap", "umbfy-gap-", classes, style: null);
        SpacingStyleValue? gap = PublishedValues.Json<SpacingStyleValue>(settings, "gap");
        if (gap is { Mode: StyleValueMode.Custom, CustomBox: { } box })
        {
            int before = style.Length;
            AppendSpacing(style, "--umbfy-gap-custom", box.Top ?? box.Left);
            if (style.Length > before)
            {
                classes.Add("umbfy-gap-custom");
            }
        }
    }

    private static void ApplyLayout(IPublishedElement settings, List<string> classes)
    {
        // "alignment" holds a Layout value on most settings elements; fall back to a plain dropdown value.
        LayoutStyleValue? layout = PublishedValues.Json<LayoutStyleValue>(settings, "alignment")
            ?? PublishedValues.Json<LayoutStyleValue>(settings, "layout");
        if (layout is not null && layout.Mode != StyleValueMode.Inherit)
        {
            if (layout.ContainerWidth is { } width && ContainerWidths.Contains(width))
            {
                classes.Add("umbfy-width-" + width.ToLowerInvariant());
            }

            if (layout.TextAlignment is { } textAlign && Alignments.Contains(textAlign))
            {
                classes.Add("umbfy-text-" + textAlign.ToLowerInvariant());
            }

            // contentAlignment = vertical alignment (Top / Centre / Bottom / Stretch).
            // Emits umbfy-valign-* (same classes as column Vertical Alignment).
            if (layout.ContentAlignment is { } contentAlign && VerticalAlignments.Contains(contentAlign))
            {
                classes.Add("umbfy-valign-" + contentAlign.ToLowerInvariant());
            }

            if (layout.MediaPosition is "start" or "end")
            {
                classes.Add("umbfy-media-" + layout.MediaPosition);
            }

            return;
        }

        string? plain = PublishedValues.Text(settings, "alignment");
        if (plain is not null && Alignments.Contains(plain))
        {
            classes.Add("umbfy-text-" + plain.ToLowerInvariant());
        }
    }

    /// <summary>
    /// Text Style of the whole block (Text section): size, weight, line height, tracking, font, capitals,
    /// alignment and colour, through the same resolver as Heading / Intro Text Style. The element choice does not
    /// apply here (the block keeps its section element).
    /// </summary>
    private static void ApplyTypography(IPublishedElement settings, List<string> classes, StringBuilder style)
    {
        TypographyStyleValue? typography = PublishedValues.Json<TypographyStyleValue>(settings, "typography");
        if (typography is null || typography.Mode == StyleValueMode.Inherit)
        {
            return;
        }

        UmbfyTextStyle resolved = UmbfyTextStyle.Resolve(typography, "div", UmbfyTextStyle.TextElements);
        if (resolved.Classes is { } typeClasses)
        {
            classes.AddRange(typeClasses.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }

        if (resolved.Style is { } color)
        {
            style.Append(color).Append(';');
        }
    }

    private static void ApplyResponsive(IPublishedElement settings, List<string> classes)
    {
        ResponsiveStyleValue? responsive = PublishedValues.Json<ResponsiveStyleValue>(settings, "responsive");
        if (responsive?.Responsive is null)
        {
            return;
        }

        foreach (string breakpoint in Breakpoints)
        {
            if (responsive.Responsive.TryGetValue(breakpoint, out IReadOnlyDictionary<string, string>? values) &&
                values.TryGetValue("visibility", out string? visibility) &&
                string.Equals(visibility, "hidden", StringComparison.OrdinalIgnoreCase))
            {
                classes.Add("umbfy-hide-" + breakpoint);
            }

            if (values is not null &&
                values.TryGetValue("padding", out string? padding) &&
                SpacingPresets.Contains(padding ?? string.Empty))
            {
                classes.Add("umbfy-" + breakpoint + "-pad-" + padding!.ToLowerInvariant());
            }
        }
    }

    private static readonly IReadOnlyDictionary<string, string> GridGaps = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["none"] = "0",
        ["small"] = "var(--umbfy-space-3, .75rem)",
        ["medium"] = "var(--umbfy-space-6, 1.5rem)",
        ["large"] = "var(--umbfy-space-10, 2.5rem)",
    };

    private static readonly string[] GridAlignments = ["start", "center", "end", "stretch"];

    /// <summary>
    /// SK-08.12: Grid Layout (Responsive editor, grid fields). Columns per device become variables read by
    /// <c>.umbfy-grid--fixed</c>; a device without a value follows the larger one, except the columns: a phone shows one
    /// and a tablet at most four unless they have their own. Nothing set: no class, no style.
    /// </summary>
    private const int MaxTabletColumns = 4;

    private static void ApplyGridLayout(IPublishedElement settings, List<string> classes, StringBuilder style)
    {
        ResponsiveStyleValue? grid = PublishedValues.Json<ResponsiveStyleValue>(settings, SiteBuilderAliases.GridLayout);
        if (grid is null)
        {
            return;
        }

        string? Read(string? breakpoint, string key)
        {
            IReadOnlyDictionary<string, string>? values = breakpoint is null
                ? grid.Base
                : grid.Responsive is { } responsive && responsive.TryGetValue(breakpoint, out IReadOnlyDictionary<string, string>? bp) ? bp : null;
            return values is not null && values.TryGetValue(key, out string? v) ? v?.Trim() : null;
        }

        bool any = false;
        int? desktopColumns = null;
        foreach ((string? breakpoint, string suffix) in new (string?, string)[] { (null, string.Empty), ("tablet", "-md"), ("mobile", "-sm") })
        {
            if (int.TryParse(Read(breakpoint, "columns"), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int columns) &&
                columns is >= 1 and <= 6)
            {
                AppendStyle(style, "--umbfy-grid-cols" + suffix, columns.ToString(System.Globalization.CultureInfo.InvariantCulture));
                desktopColumns ??= breakpoint is null ? columns : null;
                any = true;
            }
            else if (breakpoint == "tablet" && desktopColumns > MaxTabletColumns)
            {
                // A tablet without its own count follows the desktop up to four columns: six put an 8px overflow
                // on a 768px screen.
                AppendStyle(style, "--umbfy-grid-cols-md", MaxTabletColumns.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            if (Read(breakpoint, "gap") is { } gap && GridGaps.TryGetValue(gap, out string? gapValue))
            {
                AppendStyle(style, "--umbfy-grid-gap" + suffix, gapValue);
                any = true;
            }

            if (Read(breakpoint, "align") is { } align && GridAlignments.Contains(align.ToLowerInvariant()))
            {
                AppendStyle(style, "--umbfy-grid-align" + suffix, align.ToLowerInvariant());
                any = true;
            }
        }

        if (any)
        {
            classes.Add("umbfy-grid--fixed");
        }
    }

    /// <summary>SK-08.12: up to three of the editor's own class names; never one of the package's (<c>umbfy-</c>).</summary>
    private static void ApplyCssClass(IPublishedElement settings, List<string> classes) =>
        classes.AddRange(SafeCssClasses(PublishedValues.Text(settings, SiteBuilderAliases.CssClass)));

    internal static IEnumerable<string> SafeCssClasses(string? value) =>
        (value ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(c => c.ToLowerInvariant())
            .Where(c => CssClassPattern().IsMatch(c) && !c.StartsWith("umbfy-", StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .Take(3);

    [GeneratedRegex("^[a-z][a-z0-9-]{1,40}$", RegexOptions.CultureInvariant)]
    private static partial Regex CssClassPattern();

    /// <summary>Converts a design-token id (e.g. <c>color.surface.inverse</c>) to a CSS var reference.</summary>
    internal static string? TokenVar(string? tokenId)
    {
        if (string.IsNullOrWhiteSpace(tokenId))
        {
            return null;
        }

        string trimmed = tokenId.Trim();
        if (trimmed.StartsWith("var(", StringComparison.Ordinal))
        {
            string? referenced = CssValueValidation.TryGetTokenReferenceId(trimmed);
            return referenced is null ? null : TokenVar(referenced);
        }

        return TokenIdPattern().IsMatch(trimmed)
            ? "var(--" + CssVariableGenerator.ToCssName(trimmed) + ")"
            : null;
    }

    private static void AppendSpacing(StringBuilder style, string property, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        string? css = TokenVar(value) ?? (CssValueValidation.IsCssLength(value) && !CssValueValidation.ContainsUnsafeCss(value) ? value.Trim() : null);
        if (css is not null)
        {
            AppendStyle(style, property, css);
        }
    }

    private static void AppendStyle(StringBuilder style, string property, string value) =>
        style.Append(property).Append(':').Append(value).Append(';');

    /// <summary>A safe URL of a video file a background can play (<see cref="BackgroundStyleValue.VideoExtensions"/>).</summary>
    internal static string? VideoUrl(string? url) =>
        SafeUrl(url) is { } safe &&
        BackgroundStyleValue.VideoExtensions.Any(ext =>
            safe.Split('?', '#')[0].EndsWith(ext, StringComparison.OrdinalIgnoreCase))
            ? safe
            : null;

    internal static string? SafeUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        string trimmed = url.Trim();
        if (trimmed.IndexOfAny(['\'', '"', '(', ')', '\\', '<', '>', ';', '\n', '\r']) >= 0)
        {
            return null;
        }

        if (trimmed.StartsWith('/') && !trimmed.StartsWith("//", StringComparison.Ordinal))
        {
            return trimmed;
        }

        return Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri) && uri.Scheme is "https" or "http"
            ? uri.AbsoluteUri
            : null;
    }

    internal static string? SanitizeAnchor(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string cleaned = AnchorStrip().Replace(value.Trim().TrimStart('#').Replace(' ', '-'), string.Empty).ToLowerInvariant();
        if (cleaned.Length == 0)
        {
            return null;
        }

        return char.IsAsciiLetter(cleaned[0]) ? cleaned : "s-" + cleaned;
    }

    private static string SafeToken(string value)
    {
        string cleaned = AnchorStrip().Replace(value.Trim(), string.Empty).ToLowerInvariant();
        return cleaned.Length == 0 ? "default" : cleaned;
    }

    [GeneratedRegex("^[a-z][a-z0-9-]*(\\.[a-z0-9-]+){1,4}$", RegexOptions.CultureInvariant)]
    private static partial Regex TokenIdPattern();

    [GeneratedRegex("[^A-Za-z0-9_-]", RegexOptions.CultureInvariant)]
    private static partial Regex AnchorStrip();
}
