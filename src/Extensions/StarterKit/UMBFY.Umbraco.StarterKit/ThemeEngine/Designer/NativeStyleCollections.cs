using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.SiteBuilder;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>
/// Writes a stored style registry as the Block List value the native collection holds (V1 issue #432).
/// <para>
/// This is the migration direction of <see cref="ThemeRecipeProjection"/>'s collection readers, and the two have
/// to agree: an entry's key is the style's identity, so each style is written under the key its id maps to
/// (<see cref="StyleRegistry.SectionKeyFor"/>). A registry numbered before the collections existed therefore
/// keeps its ids, and a page referencing <c>umbfy-s1</c> still resolves after the upgrade.
/// </para>
/// <para>
/// The permanent base styles are supplied by the catalogues rather than stored, so they are not written: an
/// entry for the base would give editors a second, editable copy of it.
/// </para>
/// </summary>
internal static class NativeStyleCollections
{
    /// <summary>The Section Style registry as a Block List value, or null when there is nothing to write.</summary>
    public static string? Sections(RecipeSections? sections)
    {
        RecipeSectionStyle[] styles = (sections?.Styles ?? [])
            .Where(s => s.Id != StyleRegistry.SectionDefaultId)
            .ToArray();

        return Build(
            styles,
            s => StyleRegistry.SectionKeyFor(s.Id),
            SiteBuilderAliases.ThemeSectionStyleKey,
            static s => new (string Alias, string? Value)[]
            {
                (SiteBuilderAliases.SectionStyleName, s.Name),
                (SiteBuilderAliases.SectionStyleScheme, s.Scheme),
                (SiteBuilderAliases.SectionStyleGradientFrom, s.GradientFrom),
                (SiteBuilderAliases.SectionStyleGradientTo, s.GradientTo),
                (SiteBuilderAliases.SectionStyleGradientAngle, Number(s.GradientAngle)),
                (SiteBuilderAliases.SectionStyleGradientType, s.GradientType),
                (SiteBuilderAliases.SectionStylePadding, s.Padding),
                (SiteBuilderAliases.SectionStyleBorder, s.Border),
                (SiteBuilderAliases.SectionStyleRadius, s.Radius),
                (SiteBuilderAliases.SectionStyleShadow, s.Shadow),
                (SiteBuilderAliases.SectionStyleAlign, s.Align),
                (SiteBuilderAliases.SectionStyleHeadingColor, s.HeadingColor),
                (SiteBuilderAliases.SectionStyleTextColor, s.TextColor),
                (SiteBuilderAliases.SectionStyleMutedColor, s.MutedColor),
                (SiteBuilderAliases.SectionStyleEyebrowColor, s.EyebrowColor),
                (SiteBuilderAliases.SectionStyleLinkColor, s.LinkColor),
                (SiteBuilderAliases.SectionStyleLinkHoverColor, s.LinkHoverColor),
                (SiteBuilderAliases.SectionStyleMarkerColor, s.MarkerColor),
                (SiteBuilderAliases.SectionStyleBorderColor, s.BorderColor),
                (SiteBuilderAliases.SectionStyleHighlightColor, s.HighlightColor),
                (SiteBuilderAliases.SectionStyleHighlightTextColor, s.HighlightTextColor),
                (SiteBuilderAliases.SectionStyleGap, s.Gap),
                (SiteBuilderAliases.SectionStyleEyebrowPosition, s.EyebrowPosition),
                (SiteBuilderAliases.SectionStyleEyebrowLine, s.EyebrowLine),
                (SiteBuilderAliases.SectionStyleButtons, s.Buttons),
                (SiteBuilderAliases.SectionStyleMobilePadding, s.MobilePadding),
                (SiteBuilderAliases.SectionStyleMobileAlign, s.MobileAlign),
            });
    }

    /// <summary>The Button Style registry as a Block List value, or null when there is nothing to write.</summary>
    public static string? Buttons(RecipeButtons? buttons)
    {
        RecipeButtonStyle[] styles = (buttons?.Styles ?? [])
            .Where(s => s.Id != StyleRegistry.ButtonDefaultId)
            .ToArray();

        return Build(
            styles,
            s => StyleRegistry.ButtonKeyFor(s.Id),
            SiteBuilderAliases.ThemeButtonStyleKey,
            static s => new (string Alias, string? Value)[]
            {
                (SiteBuilderAliases.ButtonStyleName, s.Name),
                (SiteBuilderAliases.ButtonStyleBase, s.Base),
                (SiteBuilderAliases.ButtonStyleScheme, s.Scheme),
                (SiteBuilderAliases.ButtonStyleShape, s.Shape),
                (SiteBuilderAliases.ButtonStyleSize, s.Size),
                (SiteBuilderAliases.ButtonStyleCase, s.Case),
                (SiteBuilderAliases.ButtonStyleWeight, s.Weight),
                (SiteBuilderAliases.ButtonStyleBorderWidth, s.BorderWidth),
                (SiteBuilderAliases.ButtonStyleFont, s.Font),
                (SiteBuilderAliases.ButtonStyleLetterSpacing, s.LetterSpacing),
                (SiteBuilderAliases.ButtonStyleIconSize, s.IconSize),
                (SiteBuilderAliases.ButtonStyleIconGap, s.IconGap),
                (SiteBuilderAliases.ButtonStyleMobileSize, s.MobileSize),
                (SiteBuilderAliases.ButtonStyleMobileWidth, s.MobileWidth),
                (SiteBuilderAliases.ButtonStyleTextColor, s.TextColor),
                (SiteBuilderAliases.ButtonStyleBackgroundColor, s.BackgroundColor),
                (SiteBuilderAliases.ButtonStyleBorderColor, s.BorderColor),
                (SiteBuilderAliases.ButtonStyleHoverTextColor, s.HoverTextColor),
                (SiteBuilderAliases.ButtonStyleHoverBackgroundColor, s.HoverBackgroundColor),
                (SiteBuilderAliases.ButtonStyleHoverBorderColor, s.HoverBorderColor),
                (SiteBuilderAliases.ButtonStyleHoverEffect, s.HoverEffect),
                (SiteBuilderAliases.ButtonStyleGradientFrom, s.GradientFrom),
                (SiteBuilderAliases.ButtonStyleGradientTo, s.GradientTo),
                (SiteBuilderAliases.ButtonStyleGradientAngle, Number(s.GradientAngle)),
                (SiteBuilderAliases.ButtonStyleHoverGradientFrom, s.HoverGradientFrom),
                (SiteBuilderAliases.ButtonStyleHoverGradientTo, s.HoverGradientTo),
            });
    }

    /// <summary>The Font Library as a Block List value, or null when the theme has no library.</summary>
    public static string? Fonts(RecipeFonts? fonts)
    {
        RecipeLibraryFont[] library = (fonts?.Library ?? []).ToArray();

        return Build(
            library,
            f => StyleRegistry.FontKeyFor(f.Id),
            SiteBuilderAliases.ThemeFontKey,
            static f => new (string Alias, string? Value)[]
            {
                (SiteBuilderAliases.FontEntryName, f.Name),
                (SiteBuilderAliases.FontEntrySource, f.Source),
                (SiteBuilderAliases.FontEntryFamily, f.IsCustom ? null : f.Family),
                (SiteBuilderAliases.FontEntryStyle, f.Style),
                (SiteBuilderAliases.FontEntryWeight, Number(f.Weight)),
                (SiteBuilderAliases.FontEntryCustomName, f.CustomName),
                (SiteBuilderAliases.FontEntryCustomStack, f.CustomStack),
                // The files are stored resolved (URL, weight, style): the Media picker's own selection cannot be
                // rebuilt from a URL, so an upgraded theme shows its files in the library but keeps the picker
                // empty until an editor picks them again.
                (SiteBuilderAliases.FontEntryCustomFiles,
                    f.Files is { Count: > 0 } files
                        ? JsonSerializer.Serialize(files, ThemeRecipe.Json)
                        : null),
            });
    }

    /// <summary>The typography rows as a Block List value, or null when the theme sets none.</summary>
    public static string? Typography(RecipeType? type)
    {
        RecipeTypeRole[] rows = (type?.Roles ?? []).ToArray();

        // A row's identity is its role, so the entry key is derived from the role rather than carried: nothing
        // else references a row, and two rows for one role are already collapsed by the recipe.
        return Build(
            rows,
            r => KeyForRole(r.Role),
            SiteBuilderAliases.ThemeTypographyRoleKey,
            static r => new (string Alias, string? Value)[]
            {
                (SiteBuilderAliases.TypeRoleName, r.Role),
                (SiteBuilderAliases.TypeRoleFont, r.FontId),
                (SiteBuilderAliases.TypeRoleLineHeight, Number(r.LineHeight)),
                (SiteBuilderAliases.TypeRoleLetterSpacing,
                    r.LetterSpacing is { } ls ? ls.ToString("0.##", CultureInfo.InvariantCulture) : null),
                (SiteBuilderAliases.TypeRoleTransform, r.Transform),
                (SiteBuilderAliases.TypeRoleWeight, Number(r.Weight)),
                (SiteBuilderAliases.TypeRoleColor, r.Color),
                (SiteBuilderAliases.TypeRoleSizeMobile, Number(r.SizeMobile)),
                (SiteBuilderAliases.TypeRoleSizeTablet, Number(r.SizeTablet)),
                (SiteBuilderAliases.TypeRoleSizeDesktop, Number(r.SizeDesktop)),
                (SiteBuilderAliases.TypeRoleSizeWide, Number(r.SizeWide)),
            });
    }

    /// <summary>
    /// A stable key per role, so an upgrade run twice writes the same entries rather than a second set. Null
    /// for a role this version does not know, which <see cref="Build{T}"/> then leaves out.
    /// </summary>
    private static Guid? KeyForRole(string role)
    {
        int index = TypographyRoles.Ids.ToList().IndexOf(role);
        return index < 0
            ? null
            : Guid.Parse(
                FormattableString.Invariant($"a1000001-0009-4000-8000-{index:x12}"),
                CultureInfo.InvariantCulture);
    }

    private static string? Build<T>(
        IReadOnlyCollection<T> styles,
        Func<T, Guid?> keyFor,
        Guid contentTypeKey,
        Func<T, (string Alias, string? Value)[]> fields)
    {
        if (styles.Count == 0)
        {
            return null;
        }

        JsonArray layout = [];
        JsonArray contentData = [];

        foreach (T style in styles)
        {
            // A style whose id maps to no key cannot keep its identity, and writing it under a fresh key would
            // silently renumber the pages that reference it. Leaving it out keeps it in the stored recipe,
            // where the compiler still reads it, instead of moving it under a different id.
            if (keyFor(style) is not { } key)
            {
                continue;
            }

            JsonArray values = [];
            foreach ((string alias, string? value) in fields(style))
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    continue;
                }

                values.Add(new JsonObject
                {
                    ["editorAlias"] = null,
                    ["culture"] = null,
                    ["segment"] = null,
                    ["alias"] = alias,
                    ["value"] = value,
                });
            }

            layout.Add(new JsonObject { ["contentKey"] = key.ToString("D", CultureInfo.InvariantCulture) });
            contentData.Add(new JsonObject
            {
                ["key"] = key.ToString("D", CultureInfo.InvariantCulture),
                ["contentTypeKey"] = contentTypeKey.ToString("D", CultureInfo.InvariantCulture),
                ["values"] = values,
            });
        }

        if (contentData.Count == 0)
        {
            return null;
        }

        return new JsonObject
        {
            ["layout"] = new JsonObject { ["Umbraco.BlockList"] = layout },
            ["contentData"] = contentData,
            ["settingsData"] = new JsonArray(),
            ["expose"] = new JsonArray(),
        }.ToJsonString(new JsonSerializerOptions { WriteIndented = false });
    }

    private static string? Number(int? value) =>
        value is { } v ? v.ToString(CultureInfo.InvariantCulture) : null;
}
