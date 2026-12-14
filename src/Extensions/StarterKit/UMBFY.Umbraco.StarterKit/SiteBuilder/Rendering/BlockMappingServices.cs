using System.Text.Json;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;

/// <summary>
/// Shared services and helpers for block mappers (buttons, links, CSS class composition).
/// Bundled so custom mappers can take one dependency.
/// </summary>
public sealed class BlockMappingServices
{
    private static readonly JsonSerializerOptions LegacyJson = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public BlockMappingServices(
        IComponentRegistry registry,
        IBlockAppearanceMapper appearance,
        IButtonGroupResolver buttons,
        IUmbfyLinkResolver links,
        IUmbfyMediaResolver media)
    {
        Registry = registry;
        Appearance = appearance;
        Buttons = buttons;
        Links = links;
        Media = media;
    }

    public IComponentRegistry Registry { get; }

    public IBlockAppearanceMapper Appearance { get; }

    public IButtonGroupResolver ButtonResolver => Buttons;

    public IUmbfyLinkResolver Links { get; }

    public IUmbfyMediaResolver Media { get; }

    private IButtonGroupResolver Buttons { get; }

    public IComponentDescriptor? Component(string componentId) =>
        Registry.TryGet(componentId, out IComponentDescriptor? component) ? component : null;

    /// <summary>
    /// Standard root classes: <c>umbfy-component umbfy-component--{kind} umbfy-component--variant-{v}</c>
    /// plus the appearance utility classes.
    /// </summary>
    private static readonly string[] CardTypes = ["standard", "icon", "image", "background-image", "featured", "horizontal", "minimal"];
    private static readonly string[] CardMediaPositions = ["top", "start", "end", "background"];
    private static readonly string[] CardRatios = ["1-1", "4-3", "3-2", "16-9", "3-4", "21-9"];

    /// <summary>
    /// SK-08.12: a card's own look from its settings element, or null when it has none (the card then follows the
    /// grid exactly as before). Spans are clamped to the grid's columns so a card can never overflow the row.
    /// </summary>
    public Components.Marketing.CardAppearance? CardAppearance(IPublishedElement? settings, int columns)
    {
        if (settings is null)
        {
            return null;
        }

        BlockAppearance look = Appearance.Map(null, settings);
        List<string> classes = [.. look.Classes];
        List<string> style = string.IsNullOrEmpty(look.InlineStyle) ? [] : [look.InlineStyle.TrimEnd(';')];

        string? type = Choice(PublishedValues.Text(settings, "cardType"), CardTypes);
        if (type is not null and not "standard")
        {
            classes.Add("umbfy-card--type-" + type);
        }

        string? media = Choice(PublishedValues.Text(settings, "imagePosition"), CardMediaPositions)
                        ?? type switch { "background-image" => "background", "horizontal" => "start", _ => null };
        if (media is not null)
        {
            classes.Add("umbfy-card--media-" + media);
            if (media == "background" && !classes.Any(c => c.StartsWith("umbfy-scheme--", StringComparison.Ordinal)))
            {
                // Text on a photo needs a known overlay: the dark scheme unless the editor picked one.
                classes.AddRange(["umbfy-scheme", "umbfy-scheme--dark"]);
            }
        }

        if (Choice(PublishedValues.Text(settings, "imageRatio")?.Replace(':', '-').Replace('/', '-'), CardRatios) is { } ratio)
        {
            classes.Add("umbfy-card--ratio-" + ratio);
        }

        int columnSpan = Math.Clamp(PublishedValues.Int(settings, "columnSpan") ?? Number(PublishedValues.Text(settings, "columnSpan")) ?? 1, 1, Math.Max(1, columns));
        if (columnSpan > 1)
        {
            classes.Add("umbfy-card--span");
            style.Add("--umbfy-span:" + columnSpan.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        int rowSpan = Math.Clamp(PublishedValues.Int(settings, "rowSpan") ?? Number(PublishedValues.Text(settings, "rowSpan")) ?? 1, 1, 2);
        if (rowSpan > 1)
        {
            classes.Add("umbfy-card--row-span");
            style.Add("--umbfy-row-span:" + rowSpan.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        UmbfyTextStyle? title = TextStyle(settings, SiteBuilderAliases.TitleStyle, "h3", UmbfyTextStyle.HeadingElements);
        UmbfyTextStyle? text = TextStyle(settings, SiteBuilderAliases.TextStyle, "p", UmbfyTextStyle.TextElements);
        string[] distinct = classes.Distinct(StringComparer.Ordinal).ToArray();
        return distinct.Length == 0 && style.Count == 0 && title is null && text is null
            ? null
            : new Components.Marketing.CardAppearance(
                distinct.Length == 0 ? null : string.Join(' ', distinct),
                style.Count == 0 ? null : string.Join(';', style) + ";",
                title,
                text,
                type is null or "standard" ? null : type);
    }

    /// <summary>Desktop columns of a grid: its Grid Layout when set (1–6), else <paramref name="fallback"/>.</summary>
    public static int DesktopColumns(IPublishedElement? settings, int fallback)
    {
        ResponsiveStyleValue? grid = PublishedValues.Json<ResponsiveStyleValue>(settings, SiteBuilderAliases.GridLayout);
        return grid?.Base is { } values && values.TryGetValue("columns", out string? raw) && Number(raw) is int n and >= 1 and <= 6 ? n : fallback;
    }

    private static string? Choice(string? value, string[] allowed)
    {
        string? v = value?.Trim().ToLowerInvariant();
        return v is not null && allowed.Contains(v) ? v : null;
    }

    private static int? Number(string? value) =>
        int.TryParse(value, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int n) ? n : null;

    /// <summary>
    /// SK-08.12: a text's element and look from a Typography value (Heading Style, Text Style…), or null when the
    /// block has none (the renderer then writes exactly the markup it always did).
    /// </summary>
    public static UmbfyTextStyle? TextStyle(IPublishedElement? settings, string alias, string defaultTag, IReadOnlyList<string> allowed)
    {
        TypographyStyleValue? value = PublishedValues.Json<TypographyStyleValue>(settings, alias);
        return value is null || value.Mode == StyleValueMode.Inherit ? null : UmbfyTextStyle.Resolve(value, defaultTag, allowed);
    }

    public static string CssClasses(string kind, BlockAppearance appearance, params string[] extra)
    {
        List<string> classes =
        [
            "umbfy-block",
            "umbfy-component",
            "umbfy-component--" + kind,
            "umbfy-component--variant-" + appearance.VariantId,
        ];
        classes.AddRange(extra.Where(c => !string.IsNullOrWhiteSpace(c)));
        classes.AddRange(appearance.Classes);
        return string.Join(' ', classes.Distinct(StringComparer.Ordinal));
    }

    /// <summary>
    /// 0.104 (#435): the intro switch of the Intro composition. An element without the property — every block
    /// before the composition, and every block outside the intro/outro capability set — reads true, so existing
    /// sites keep showing their heading, eyebrow and description.
    /// </summary>
    public static bool ShowIntro(IPublishedElement? element) =>
        PublishedValues.Bool(element, ComponentSchemaAliases.ShowIntroAlias, defaultValue: true);

    /// <summary>
    /// 0.104 (#435): the closing block of the Outro composition. Null when the element has no outro at all, so a
    /// block without the composition renders byte-for-byte as before.
    /// </summary>
    public OutroValue? Outro(IPublishedElement? element)
    {
        if (element is null || !PublishedValues.Has(element, ComponentSchemaAliases.ShowOutroAlias))
        {
            return null;
        }

        string? description = RichText.Sanitize(PublishedValues.Html(element, ComponentSchemaAliases.OutroDescriptionAlias));
        return new OutroValue(
            PublishedValues.Bool(element, ComponentSchemaAliases.ShowOutroAlias),
            HeadingValue.Read(element, ComponentSchemaAliases.OutroHeadingAlias),
            string.IsNullOrWhiteSpace(description) ? null : description,
            ButtonGroup(element, ComponentSchemaAliases.OutroButtonsAlias, legacyAlias: string.Empty));
    }

    /// <summary>
    /// Reads a Button Group (Block List of <c>umbfyButton</c>) with fallback to the legacy JSON field.
    /// </summary>
    public UmbfyButtonGroup? ButtonGroup(
        IPublishedElement? element,
        string alias = "buttons",
        string legacyAlias = "buttonsJson",
        ButtonGroupAppearance? appearance = null)
    {
        List<UmbfyButtonInput> inputs = [];
        foreach (IPublishedElement button in PublishedValues.Elements(element, alias))
        {
            UmbfyButtonInput? input = ButtonInput(button);
            if (input is not null)
            {
                inputs.Add(input);
            }
        }

        if (inputs.Count == 0)
        {
            string? legacy = PublishedValues.Text(element, legacyAlias);
            if (legacy is not null)
            {
                try
                {
                    inputs.AddRange(ButtonGroupJson.Deserialize(legacy));
                }
                catch (JsonException)
                {
                    // Legacy free-text JSON that never parsed — ignore rather than break the page.
                }
            }
        }

        if (inputs.Count == 0)
        {
            return null;
        }

        UmbfyButtonGroup group = Buttons.Resolve(inputs, appearance);
        return group.Buttons.Count == 0 ? null : group;
    }

    private static UmbfyButtonInput? ButtonInput(IPublishedElement button)
    {
        UmbfyLinkInput? link = PublishedValues.Link(button, "link");
        if (link is null)
        {
            string? url = PublishedValues.Text(button, "url");
            string? label = PublishedValues.Text(button, "label");
            if (url is null || label is null)
            {
                return null;
            }

            link = new UmbfyLinkInput(label, Url: url);
        }

        string? accessible = PublishedValues.Text(button, "accessibleLabel");
        if (accessible is not null)
        {
            link = link with { AriaLabel = accessible };
        }

        ButtonStyleValue? style = PublishedValues.Json<ButtonStyleValue>(button, "styleVariant");
        if (style is null && PublishedValues.Text(button, "styleVariant") is { } plainVariant && !plainVariant.StartsWith('{'))
        {
            style = ButtonStyleValue.Primary() with { Variant = plainVariant };
        }

        string? iconPosition = PublishedValues.Text(button, "iconPosition");
        string? icon = PublishedValues.Text(button, "iconKey");
        TrackingSettingsValue? tracking = PublishedValues.Json<TrackingSettingsValue>(button, "tracking");
        string? interactionId = PublishedValues.Text(button, "interactionId");
        if (tracking is not null && interactionId is not null && string.IsNullOrWhiteSpace(tracking.InteractionId))
        {
            tracking = tracking with { InteractionId = interactionId };
        }

        return new UmbfyButtonInput(
            link,
            style,
            null,
            NormalizeSize(PublishedValues.Text(button, "size")),
            PublishedValues.Text(button, "shape"),
            string.Equals(iconPosition, "none", StringComparison.OrdinalIgnoreCase) ? null : icon,
            iconPosition,
            tracking);
    }

    /// <summary>Schema v4 shipped "sm/md/lg" dropdown values while the resolver expects "small/medium/large".</summary>
    internal static string? NormalizeSize(string? size) => size?.Trim().ToLowerInvariant() switch
    {
        null or "" => null,
        "sm" or "s" => "small",
        "md" or "m" => "medium",
        "lg" or "l" => "large",
        var other => other,
    };

    /// <summary>Optional single link (Multi URL Picker, max 1) on an item.</summary>
    /// <summary>
    /// An item's link, carrying the accessible label from the shared Item Accessibility composition (0.104, #435).
    /// An item without that property reads exactly as before.
    /// </summary>
    public static UmbfyLinkInput? ItemLink(IPublishedElement item, string alias = "link")
    {
        UmbfyLinkInput? link = PublishedValues.Link(item, alias);
        if (link is null)
        {
            return null;
        }

        string? accessible = PublishedValues.Text(item, ComponentSchemaAliases.AccessibleLabelAlias);
        return string.IsNullOrWhiteSpace(accessible) ? link : link with { AriaLabel = accessible.Trim() };
    }

    /// <summary>Deserializes a legacy JSON array field (schema v1–v3) into typed items; malformed JSON yields an empty list.</summary>
    public static IReadOnlyList<T> LegacyItems<T>(IPublishedElement? element, string alias)
    {
        string? json = PublishedValues.Text(element, alias);
        if (json is null || !json.TrimStart().StartsWith('['))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<T[]>(json, LegacyJson) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>Clamp helper for editor-entered column counts.</summary>
    public static int Columns(int? value, int fallback = 3) => Math.Clamp(value ?? fallback, 1, 6);
}
