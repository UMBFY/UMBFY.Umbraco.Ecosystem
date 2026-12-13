using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Design;

/// <summary>
/// The section styles of the theme in use, for this request. The page's theme is resolved once (site context),
/// blocks are mapped afterwards, so a block can turn its stored style id into the classes that style needs
/// without reading the Theme node again. Nothing set (a request that renders no designed theme, a unit test)
/// leaves every block on the theme's Base Content Section.
/// </summary>
public interface IActiveSectionStyles
{
    /// <summary>The registry of the theme in use, or null.</summary>
    RecipeSections? Sections { get; }

    /// <summary>Called once per request, as soon as the page's theme is known.</summary>
    void Set(RecipeSections? sections);

    /// <summary>
    /// Classes for a stored style id: the style's own class plus its colour scheme, or nothing when the id is
    /// empty, is the Base Content Section, or names a style this theme does not define.
    /// </summary>
    IReadOnlyList<string> ClassesFor(string? styleId);
}

/// <inheritdoc />
public sealed class ActiveSectionStyles : IActiveSectionStyles
{
    public RecipeSections? Sections { get; private set; }

    public void Set(RecipeSections? sections) => Sections = sections;

    public IReadOnlyList<string> ClassesFor(string? styleId)
    {
        string? id = styleId?.Trim();
        if (string.IsNullOrEmpty(id) || SectionStyleCatalog.IsDefault(id))
        {
            // The Base Content Section is the band every block already renders as: no class, no CSS.
            return [];
        }

        // A style the theme no longer defines (renamed theme, a page moved between themes) styles nothing:
        // the block keeps the base band rather than render an undefined class.
        RecipeSectionStyle? style = SectionStyleCatalog.Find(id, Sections);
        return style is null || SectionStyleCatalog.IsDefault(style.Id) ? [] : SectionStyleCatalog.ClassesFor(style);
    }
}
