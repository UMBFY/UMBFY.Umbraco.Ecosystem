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
    /// Whether the block being mapped is a band of the page: a block at the top of the page's own content, not
    /// one inside another block's area and not a header or footer row. The renderer sets it just before each
    /// block is mapped. Only a band that leaves Section style on "Theme default" is given the theme's Base
    /// Content Section, so the base reaches every band without framing the blocks inside it a second time.
    /// </summary>
    bool ContentBand { get; set; }

    /// <summary>
    /// Classes for a stored style id: the style's own class plus its colour scheme, or nothing when the id is
    /// empty, is the Base Content Section, or names a style this theme does not define.
    /// </summary>
    IReadOnlyList<string> ClassesFor(string? styleId);

    /// <summary>
    /// Whether the style sets colours of its own (background, gradient or text colours), so that picking it on a
    /// block is a colour choice. False for an empty or unknown id and for a style that only sets spacing, frame or
    /// alignment.
    /// </summary>
    bool PaintsColours(string? styleId) => false;
}

/// <inheritdoc />
public sealed class ActiveSectionStyles : IActiveSectionStyles
{
    public RecipeSections? Sections { get; private set; }

    public void Set(RecipeSections? sections) => Sections = sections;

    public bool ContentBand { get; set; }

    public IReadOnlyList<string> ClassesFor(string? styleId)
    {
        string? id = styleId?.Trim();
        if (string.IsNullOrEmpty(id))
        {
            return [];
        }

        // A style the theme no longer defines (renamed theme, a page moved between themes) styles nothing:
        // the block keeps the base band rather than render an undefined class.
        // The Base Content Section is editable from the Sections tab (V1 issue #433). It applies its own rules,
        // like any other style, to a block that picks it and to every band left on "Theme default", but only once
        // the theme has edited it. An untouched base is still the band every block already renders as: no class,
        // no CSS.
        if (SectionStyleCatalog.IsDefault(id) && !SectionStyleCatalog.DeclaresBase(Sections))
        {
            return [];
        }

        RecipeSectionStyle? style = SectionStyleCatalog.Find(id, Sections);
        return style is null ? [] : SectionStyleCatalog.ClassesFor(style);
    }

    public bool PaintsColours(string? styleId)
    {
        string? id = styleId?.Trim();
        if (string.IsNullOrEmpty(id) || (SectionStyleCatalog.IsDefault(id) && !SectionStyleCatalog.DeclaresBase(Sections)))
        {
            return false;
        }

        return SectionStyleCatalog.Find(id, Sections) is { } style
            && SectionStyleCatalog.Resolved(Sections).FirstOrDefault(s => s.Id == style.Id) is { } resolved
            && SectionStyleCatalog.PaintsColours(resolved);
    }
}
