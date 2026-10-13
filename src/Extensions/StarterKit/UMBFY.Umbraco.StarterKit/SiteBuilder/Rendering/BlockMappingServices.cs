using System.Text.Json;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Links;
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
    public static UmbfyLinkInput? ItemLink(IPublishedElement item, string alias = "link") => PublishedValues.Link(item, alias);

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
