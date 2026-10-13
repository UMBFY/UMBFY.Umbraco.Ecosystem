using System.Text.RegularExpressions;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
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

    public StarterKitDesignController(IContentService content, IIdKeyMap idKeys)
    {
        _content = content;
        _versions = new ContentVersions(content, idKeys);
    }

    /// <summary>
    /// The design palette for a document (any page, settings node, header/footer or theme) or a theme node.
    /// Without either, the default theme's palette.
    /// </summary>
    [HttpGet("palette")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DesignPalette), StatusCodes.Status200OK)]
    public IActionResult Palette([FromQuery] Guid? documentKey, [FromQuery] Guid? themeKey)
    {
        IContent? theme = themeKey is { } t ? _versions.ById(t) : documentKey is { } d ? ThemeFor(d) : null;
        ThemeRecipe recipe = ThemeRecipe.Parse(theme?.GetValue<string>(SiteBuilderAliases.ThemeDesign)) ?? new ThemeRecipe();
        string themeId = theme is null ? "umbfy.design.default" : ThemeRecipeBuilder.ThemeIdFor(theme.Key);
        ThemeBuildResult built = ThemeRecipeBuilder.Build(recipe, themeId, theme?.Name ?? "Default");
        return Ok(DesignPalette.From(theme, built, recipe));
    }

    /// <summary>The Theme node a document uses: its own or nearest ancestor's page Theme, else its website's Theme.</summary>
    private IContent? ThemeFor(Guid documentKey)
    {
        IContent? node = _versions.ById(documentKey);
        if (node is null)
        {
            return null;
        }

        if (node.ContentType.Alias == SiteBuilderAliases.ThemeDocumentType)
        {
            return node;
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
                return pageTheme;
            }

            if (current.ContentType.Alias == SiteBuilderAliases.SiteSettingsDocumentType)
            {
                return Picked(current, SiteBuilderAliases.SiteTheme);
            }

            if (current.ContentType.Alias == SiteBuilderAliases.HomeDocumentType &&
                Picked(current, SiteBuilderAliases.SiteSettings) is { } settings)
            {
                return Picked(settings, SiteBuilderAliases.SiteTheme);
            }
        }

        return null;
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

/// <summary>What the design editors can offer for one theme.</summary>
public sealed record DesignPalette(
    Guid? ThemeKey,
    string ThemeName,
    IReadOnlyList<DesignScheme> Schemes,
    IReadOnlyList<DesignButtonStyle> ButtonStyles,
    IReadOnlyList<DesignTextPreset> TextPresets,
    string HeadingFont,
    string BodyFont)
{
    public static DesignPalette From(IContent? theme, ThemeBuildResult built, ThemeRecipe recipe)
    {
        IReadOnlyDictionary<string, string> tokens = TokenReferenceResolver.Resolve(built.Effective.Tokens.ToFlatTokenMap(), out _);
        string T(string id, string fallback) => tokens.TryGetValue(id, out string? v) && !string.IsNullOrWhiteSpace(v) ? v : fallback;
        return new DesignPalette(
            theme?.Key,
            theme?.Name ?? "Default theme",
            (built.Schemes ?? []).Select(s => new DesignScheme(
                s.Id, s.Name, s.BuiltIn, s.Background, s.Foreground, s.Muted, s.Link, s.Border, s.Hover,
                s.Checks.Select(c => new DesignContrast(c.Pair, c.Ratio, c.Required, c.Passes, c.Blocking)).ToArray())).ToArray(),
            ButtonStyleCatalog.For(recipe),
            DesignTextPreset.All.Select(p => p with
            {
                Size = T(p.RoleId + ".size", "1rem"),
                Weight = T(p.RoleId + ".weight", "400"),
                LineHeight = T(p.RoleId + ".line-height", "1.4"),
                LetterSpacing = T(p.RoleId + ".letter-spacing", "normal"),
                TextTransform = tokens.TryGetValue(p.RoleId + ".text-transform", out string? transform) ? transform : null,
            }).ToArray(),
            T("font.family.heading", "inherit"),
            T("font.family.body", "inherit"));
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
    string? TextTransform = null)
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
