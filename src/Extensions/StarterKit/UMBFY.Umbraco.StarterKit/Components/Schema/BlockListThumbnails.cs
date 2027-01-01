using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.SiteBuilder;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// The pictures for the entries inside a block: the Block Lists of items (a Feature, a Logo, a Step, a Menu link…).
/// Umbraco shows them as cards when an editor adds an item. Same pictures folder, style and rules as the Block Grid
/// pictures (<see cref="BlockThumbnails"/>): a picture or card colour a site chose is kept.
/// </summary>
internal static class BlockListThumbnails
{
    /// <summary>Every package Block List, the element type it offers and that element's picture file.</summary>
    public static IReadOnlyList<(Guid DataType, Guid Element, string File)> All { get; } =
    [
        (ComponentSchemaAliases.ButtonGroupDataTypeKey, ComponentSchemaAliases.ButtonElementKey, "item-button"),
        (StarterKitDataTypeCatalog.FeatureItemsKey, ComponentSchemaAliases.FeatureItemKey, "item-feature"),
        (StarterKitDataTypeCatalog.CardItemsKey, ComponentSchemaAliases.CardItemKey, "item-card"),
        (StarterKitDataTypeCatalog.FaqItemsKey, ComponentSchemaAliases.FaqItemKey, "item-faq"),
        (StarterKitDataTypeCatalog.TestimonialItemsKey, ComponentSchemaAliases.TestimonialItemKey, "item-testimonial"),
        (StarterKitDataTypeCatalog.StatisticItemsKey, ComponentSchemaAliases.StatisticItemKey, "item-statistic"),
        (StarterKitDataTypeCatalog.LogoItemsKey, ComponentSchemaAliases.LogoItemKey, "item-logo"),
        (StarterKitDataTypeCatalog.PricingPlansKey, ComponentSchemaAliases.PricingPlanKey, "item-pricing-plan"),
        (StarterKitDataTypeCatalog.GalleryItemsKey, ComponentSchemaAliases.GalleryItemKey, "item-gallery"),
        (StarterKitDataTypeCatalog.TabItemsKey, ComponentSchemaAliases.TabItemKey, "item-tab"),
        (StarterKitDataTypeCatalog.TeamMembersKey, ComponentSchemaAliases.TeamMemberKey, "item-team-member"),
        (StarterKitDataTypeCatalog.StepItemsKey, ComponentSchemaAliases.StepItemKey, "item-step"),
        (StarterKitDataTypeCatalog.ScheduleSessionsKey, ComponentSchemaAliases.ScheduleSessionKey, "item-schedule-session"),
        (StarterKitDataTypeCatalog.CaseStudyItemsKey, ComponentSchemaAliases.CaseStudyItemKey, "item-case-study"),
        (StarterKitDataTypeCatalog.SocialLinksKey, ComponentSchemaAliases.SocialLinkKey, "item-social-link"),
        (SiteBuilderAliases.MenuItemsDataTypeKey, SiteBuilderAliases.MenuItemElementKey, "item-menu-item"),
        (SiteBuilderAliases.MenuSubItemsDataTypeKey, SiteBuilderAliases.MenuSubItemElementKey, "item-menu-link"),
        (SiteBuilderAliases.FooterColumnsDataTypeKey, SiteBuilderAliases.FooterColumnItemKey, "item-footer-column"),
        (SiteBuilderAliases.FooterNewsletterDataTypeKey, SiteBuilderAliases.NewsletterBlockKey, "newsletter"),
        (SiteBuilderAliases.HeroFormDataTypeKey, SiteBuilderAliases.ContactFormBlockKey, "contact-form"),
        (SiteBuilderAliases.HeroFormDataTypeKey, SiteBuilderAliases.NewsletterBlockKey, "newsletter"),
        (SiteBuilderAliases.HeroSlidesDataTypeKey, ComponentSchemaAliases.HeroContentKey, "hero"),
        (SiteBuilderAliases.ThemeButtonStylesDataTypeKey, SiteBuilderAliases.ThemeButtonStyleKey, "item-theme-button-style"),
        (SiteBuilderAliases.ThemeSectionStylesDataTypeKey, SiteBuilderAliases.ThemeSectionStyleKey, "item-theme-section-style"),
        (SiteBuilderAliases.ThemeFontsDataTypeKey, SiteBuilderAliases.ThemeFontKey, "item-theme-font"),
        (SiteBuilderAliases.ThemeTypographyDataTypeKey, SiteBuilderAliases.ThemeTypographyRoleKey, "item-theme-type-role"),
    ];

    /// <summary>The picture files these lists use, for the shipped-files check.</summary>
    public static IReadOnlyCollection<string> Files { get; } = All.Select(x => x.File).Distinct(StringComparer.Ordinal).ToArray();

    /// <summary>The entries of one data type, element key to picture path.</summary>
    public static IReadOnlyDictionary<Guid, string> For(Guid dataTypeKey) =>
        All.Where(x => x.DataType == dataTypeKey).ToDictionary(x => x.Element, x => BlockThumbnails.Url(x.File));

    /// <summary>
    /// Sets the pictures on a Block List's blocks in place. Blocks of other element types (an agency's own) are left
    /// as they are. Returns whether anything changed, so an unchanged data type is not saved again.
    /// </summary>
    public static bool Apply(JsonArray blocks, IReadOnlyDictionary<Guid, string> thumbnails)
    {
        bool changed = false;
        foreach (JsonObject block in blocks.OfType<JsonObject>())
        {
            if (!Guid.TryParse((string?)block["contentElementTypeKey"], out Guid element)
                || !thumbnails.TryGetValue(element, out string? thumbnail))
            {
                continue;
            }

            string before = block.ToJsonString();
            var stored = (JsonObject)block.DeepClone();
            BlockThumbnails.Apply(block, thumbnail, stored);
            changed |= before != block.ToJsonString();
        }

        return changed;
    }
}
