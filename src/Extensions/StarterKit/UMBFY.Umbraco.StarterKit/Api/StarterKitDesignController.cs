using System.Text.Json;
using System.Text.RegularExpressions;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Web.Common.Authorization;

namespace UMBFY.Umbraco.StarterKit.Api;

/// <summary>
/// SK-08.12: what the design editors (colour, background, typography and button pickers) can offer for the
/// document being edited: the colour schemes, button styles and text presets of the theme that document uses.
/// Reads saved (draft) values, so a theme picked but not yet published is already reflected.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/starter-kit/design")]
[ApiExplorerSettings(GroupName = "UMBFY Starter Kit")]
[Authorize(Policy = AuthorizationPolicies.SectionAccessContent)]
public sealed partial class StarterKitDesignController : ManagementApiControllerBase
{
    private readonly IContentService _content;
    private readonly ContentVersions _versions;
    private readonly IBuiltInThemes _themes;

    public StarterKitDesignController(IContentService content, IIdKeyMap idKeys, IBuiltInThemes themes)
    {
        _content = content;
        _versions = new ContentVersions(content, idKeys);
        _themes = themes;
    }

    /// <summary>
    /// The design palette for a document (any page, settings node, header/footer or theme) or a theme node.
    /// Without either, the default theme's palette.
    /// </summary>
    [HttpGet("palette")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DesignPalette), StatusCodes.Status200OK)]
    public IActionResult Palette([FromQuery] Guid? documentKey, [FromQuery] Guid? themeKey) => PaletteFor(documentKey, themeKey, null);

    /// <summary>
    /// 0.105: the palette as it would be with the theme's colour fields as they stand on the open draft, so the
    /// colour scheme pickers follow a ready palette, or any colour change, before the theme is saved. Read only:
    /// nothing is stored. A value that is not a colour keeps the saved one; an empty one is derived, as on save.
    /// </summary>
    [HttpPost("palette/draft")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DesignPalette), StatusCodes.Status200OK)]
    public IActionResult DraftPalette([FromBody] DesignPaletteDraftRequest request) =>
        PaletteFor(request.DocumentKey, request.ThemeKey, request.Colors);

    private IActionResult PaletteFor(Guid? documentKey, Guid? themeKey, IReadOnlyDictionary<string, string?>? draft)
    {
        (IContent? theme, string? themeId) = themeKey is { } t ? (_versions.ById(t), null) : documentKey is { } d ? ThemeFor(d) : (null, null);

        // A website on a built-in (or published) theme picked with the Theme selector, without a Theme node.
        if (theme is null && themeId is not null && _themes.Exists(themeId))
        {
            try
            {
                EffectiveTheme effective = _themes.Resolve(themeId);
                IReadOnlyDictionary<string, string> resolved = TokenReferenceResolver.Resolve(effective.Tokens.ToFlatTokenMap(), out _);
                return Ok(DesignPalette.From(null, effective.Leaf.Metadata.Name, resolved, ColorSchemes.Resolve(resolved), new ThemeRecipe()));
            }
            catch (Exception ex) when (ex is not OutOfMemoryException and not OperationCanceledException)
            {
                // Unknown theme id: the editors fall back to the default palette, as the website does.
            }
        }

        ThemeRecipe recipe = ThemeRecipe.Parse(theme?.GetValue<string>(SiteBuilderAliases.ThemeDesign)) ?? new ThemeRecipe();
        if (theme is not null && draft is { Count: > 0 })
        {
            recipe = DraftColors.Apply(recipe, draft);
        }

        string builtId = theme is null ? "umbfy.design.default" : ThemeRecipeBuilder.ThemeIdFor(theme.Key);
        ThemeBuildResult built = ThemeRecipeBuilder.Build(recipe, builtId, theme?.Name ?? "Default");
        return Ok(DesignPalette.From(theme, built, recipe));
    }

    /// <summary>
    /// The Theme node a document uses (its own or nearest ancestor's page Theme, else its website's Theme), or else
    /// the theme id its website picked with the Theme selector (a built-in brand theme), like the website resolves it.
    /// </summary>
    private (IContent? Node, string? ThemeId) ThemeFor(Guid documentKey)
    {
        IContent? node = _versions.ById(documentKey);
        if (node is null)
        {
            return (null, null);
        }

        if (node.ContentType.Alias == SiteBuilderAliases.ThemeDocumentType)
        {
            return (node, null);
        }

        IEnumerable<int> path = node.Path.Split(',').Select(p => int.TryParse(p, out int id) ? id : -1).Where(id => id > 0).Reverse();
        foreach (int id in path)
        {
            IContent? current = id == node.Id ? node : _content.GetById(id);
            if (current is null)
            {
                continue;
            }

            if (Picked(current, SiteBuilderAliases.PageTheme) is { } pageTheme)
            {
                return (pageTheme, null);
            }

            if (current.ContentType.Alias == SiteBuilderAliases.SiteSettingsDocumentType)
            {
                return (Picked(current, SiteBuilderAliases.SiteTheme), SelectedThemeId(current));
            }

            if (current.ContentType.Alias == SiteBuilderAliases.HomeDocumentType)
            {
                IContent? settings = Picked(current, SiteBuilderAliases.SiteSettings);
                if (settings is not null && Picked(settings, SiteBuilderAliases.SiteTheme) is { } siteTheme)
                {
                    return (siteTheme, null);
                }

                if (((settings is null ? null : SelectedThemeId(settings)) ?? SelectedThemeId(current)) is { } selected)
                {
                    return (null, selected);
                }
            }
        }

        return (null, null);
    }

    /// <summary>The theme id chosen with the Theme selector on a settings or home node (preset mode only).</summary>
    private static string? SelectedThemeId(IContent content)
    {
        if (!content.HasProperty(SiteBuilderAliases.Theme) || content.GetValue<string>(SiteBuilderAliases.Theme) is not { Length: > 0 } json)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<ThemeSelectorValue>(json, PropertyEditorJson.Options) is { Mode: StyleValueMode.Preset, ThemeId: { Length: > 0 } id } ? id : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private IContent? Picked(IContent content, string alias)
    {
        if (!content.HasProperty(alias) || content.GetValue(alias)?.ToString() is not { } value ||
            KeyPattern().Match(value) is not { Success: true } match ||
            !Guid.TryParse(match.Value, out Guid key))
        {
            return null;
        }

        return _versions.ById(key) is { Trashed: false } picked ? picked : null;
    }

    [GeneratedRegex("[0-9a-fA-F]{32}|[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")]
    private static partial Regex KeyPattern();
}

/// <summary>One font in a theme's Font Library, as the design editors draw it (V1 issue #434).</summary>
public sealed record DesignLibraryFont(string Id, string Name, string Stack, string Style, int Weight);

/// <summary>What the design editors can offer for one theme.</summary>
public sealed record DesignPalette(
    Guid? ThemeKey,
    string ThemeName,
    IReadOnlyList<DesignScheme> Schemes,
    IReadOnlyList<DesignButtonStyle> ButtonStyles,
    IReadOnlyList<DesignTextPreset> TextPresets,
    string HeadingFont,
    string BodyFont,
    IReadOnlyList<DesignSectionStyle>? SectionStyles = null,
    IReadOnlyList<DesignLibraryFont>? Fonts = null)
{
    public static DesignPalette From(IContent? theme, ThemeBuildResult built, ThemeRecipe recipe) =>
        From(theme?.Key, theme?.Name ?? "Default theme", TokenReferenceResolver.Resolve(built.Effective.Tokens.ToFlatTokenMap(), out _), built.Schemes ?? [], recipe);

    public static DesignPalette From(
        Guid? themeKey,
        string themeName,
        IReadOnlyDictionary<string, string> tokens,
        IReadOnlyList<ResolvedColorScheme> schemes,
        ThemeRecipe recipe)
    {
        string T(string id, string fallback) => tokens.TryGetValue(id, out string? v) && !string.IsNullOrWhiteSpace(v) ? v : fallback;
        return new DesignPalette(
            themeKey,
            themeName,
            schemes.Select(s => new DesignScheme(
                s.Id, s.Name, s.BuiltIn, s.Background, s.Foreground, s.Muted, s.Link, s.Border, s.Hover,
                s.Checks.Select(c => new DesignContrast(c.Pair, c.Ratio, c.Required, c.Passes, c.Blocking)).ToArray())).ToArray(),
            ButtonStyleCatalog.For(recipe, tokens, schemes),
            TextPresetsFor(recipe, tokens),
            T("font.family.heading", "inherit"),
            T("font.family.body", "inherit"),
            SectionStyleCatalog.For(recipe, tokens, schemes),
            // V1 issue #434: the Font Library, so a typography row can name one of the theme's own faces and
            // the picker can draw each in itself.
            (recipe.Fonts?.Library ?? []).Select(f => new DesignLibraryFont(
                f.Id,
                f.Label(),
                f.Stack(),
                f.Style,
                f.Weight)).ToArray());
    }

    private static IReadOnlyList<DesignTextPreset> TextPresetsFor(
        ThemeRecipe recipe,
        IReadOnlyDictionary<string, string> tokens)
    {
        string T(string id, string fallback) =>
            tokens.TryGetValue(id, out string? v) && !string.IsNullOrWhiteSpace(v) ? v : fallback;

        List<DesignTextPreset> list =
        [
            .. DesignTextPreset.All.Select(p => p with
            {
                Size = T(p.RoleId + ".size", "1rem"),
                Weight = T(p.RoleId + ".weight", "400"),
                LineHeight = T(p.RoleId + ".line-height", "1.4"),
                LetterSpacing = T(p.RoleId + ".letter-spacing", "normal"),
                TextTransform = tokens.TryGetValue(p.RoleId + ".text-transform", out string? transform) ? transform : null,
                BuiltIn = true,
            }),
        ];

        foreach (RecipeTextStyle style in recipe.Text?.Styles ?? [])
        {
            string role = style.RoleId;
            list.Add(new DesignTextPreset(
                style.Id,
                style.Name,
                TextStyleCatalog.RoleIdFor(style.Id),
                style.Group,
                Size: T(role + ".size", "1rem"),
                Weight: style.Weight ?? T(role + ".weight", "400"),
                LineHeight: T(role + ".line-height", "1.4"),
                LetterSpacing: T(role + ".letter-spacing", "normal"),
                TextTransform: tokens.TryGetValue(role + ".text-transform", out string? transform) ? transform : null,
                BuiltIn: false,
                BaseRoleId: role,
                SchemeId: style.Scheme,
                GradientFrom: style.GradientFrom,
                GradientTo: style.GradientTo,
                GradientAngle: style.GradientAngle));
        }

        return list;
    }
}

public sealed record DesignScheme(
    string Id,
    string Name,
    bool BuiltIn,
    string Background,
    string Foreground,
    string Muted,
    string Link,
    string Border,
    string Hover,
    IReadOnlyList<DesignContrast> Checks);

public sealed record DesignContrast(string Pair, double Ratio, double Required, bool Passes, bool Blocking);

/// <summary>A typography preset as editors see it, the theme role it applies and (in a palette) how that role looks.</summary>
public sealed record DesignTextPreset(
    string Id,
    string Name,
    string RoleId,
    string Group,
    string? Size = null,
    string? Weight = null,
    string? LineHeight = null,
    string? LetterSpacing = null,
    string? TextTransform = null,
    bool BuiltIn = true,
    string? BaseRoleId = null,
    string? SchemeId = null,
    string? GradientFrom = null,
    string? GradientTo = null,
    int? GradientAngle = null)
{
    public static IReadOnlyList<DesignTextPreset> All { get; } =
    [
        new("display-xl", "Display XL", "type.display-xl", "Display"),
        new("display-l", "Display L", "type.display-l", "Display"),
        new("display-m", "Display M", "type.h1", "Display"),
        new("heading-xl", "Heading XL", "type.h2", "Heading"),
        new("heading-l", "Heading L", "type.h3", "Heading"),
        new("heading-m", "Heading M", "type.h4", "Heading"),
        new("heading-s", "Heading S", "type.h5", "Heading"),
        new("body-l", "Body L", "type.body-large", "Body"),
        new("body-m", "Body M", "type.body", "Body"),
        new("body-s", "Body S", "type.body-small", "Body"),
        new("caption", "Caption", "type.caption", "Small"),
        new("eyebrow", "Eyebrow", "type.label", "Small"),
    ];
}

/// <summary>The open theme draft's colour fields, for <c>palette/draft</c>.</summary>
public sealed class DesignPaletteDraftRequest
{
    public Guid? DocumentKey { get; init; }

    public Guid? ThemeKey { get; init; }

    /// <summary>Colour field alias to its value on the draft, e.g. <c>colorPrimary</c> to <c>#1D4ED8</c>.</summary>
    public Dictionary<string, string?>? Colors { get; init; }
}

