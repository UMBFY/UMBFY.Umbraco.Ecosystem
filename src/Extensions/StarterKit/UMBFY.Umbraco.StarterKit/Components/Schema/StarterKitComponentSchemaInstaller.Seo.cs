using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Seo;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// 0.102 sitemaps and structured data: the SEO tab's sitemap switches, page type and extra JSON-LD, the Site Settings
/// search page and structured data switch, and the Site Map block's depth, descriptions and Buttons. The Site Map
/// element pair is created with the other marketing components (shared heading and chrome).
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    internal const string HideFromXmlSitemapHelp =
        "Leave this page out of /sitemap.xml (what search engines read). The page can still be found through links.";

    internal const string HideFromHtmlSitemapHelp =
        "Leave this page out of the Site Map block (the list of pages for visitors). Its sub-pages are still listed.";

    internal const string StructuredDataTypeHelp =
        "What kind of page this is, for search engines (schema.org). Automatic describes it as a web page; articles " +
        "are always described as articles.";

    internal const string StructuredDataExtraHelp =
        "Optional JSON-LD for what this page is about, e.g. an Event, Product or Course (see schema.org). Paste the " +
        "JSON (or the whole script element); it is checked when you save and added to the page's structured data.";

    internal const string SiteCreditHelp =
        "Shows \"Designed & developed by UMBFY\" under the copyright, linking to umbfy.com. Turn off to leave it out.";

    internal const string SearchResultsPageHelp =
        "The page with the Search Results block. Lets search engines offer a search box for your site in their results.";

    internal const string StructuredDataEnabledHelp =
        "Describe the company, website and every page to search engines (schema.org JSON-LD). Turn off only when " +
        "another SEO package adds its own.";

    internal const string SiteMapStartHelp =
        "List this page and the pages below it, including pages kept out of search engines; a page's own " +
        "\"Hide From Site Map Page\" still leaves it out. Leave empty to list the whole website.";

    internal const string SiteMapDepthHelp = "How many levels of pages to show below the start page.";

    internal const string SiteMapDepthItems = "1|1 level,2|2 levels,3|3 levels,4|4 levels,all|All levels";

    internal static readonly string StructuredDataTypeItems =
        string.Join(',', UmbfyStructuredDataGraph.PageTypes.Select(t => t.Id + "|" + t.Label));

    private async Task EnsureSiteMapFieldsAsync(
        StarterKitDataTypeSet dts,
        IDataType buttonGroup,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        if (_contentTypes.Get(ComponentSchemaAliases.SiteMapContentKey) is not { } siteMap)
        {
            return;
        }

        IDataType depth = await ChoiceAsync(
                SiteBuilderAliases.SiteMapDepthDataTypeKey, "UMBFY - Site Map Depth", SchemaFolderCatalog.DtContentKey, SiteMapDepthItems, false, created, skipped, cancellationToken)
            .ConfigureAwait(false);
        await EnsureMissingPropertiesAsync(
                siteMap,
                [
                    Prop("depth", "Levels", depth, "content", "Content", 4, SiteMapDepthHelp),
                    Prop("showDescriptions", "Show Page Descriptions", dts.TrueFalse, "content", "Content", 5, "Show each page's search description under its link."),
                    Prop("buttons", "Buttons", buttonGroup, "content", "Content", 6, "Under the list, e.g. \"Contact us\"."),
                ],
                cancellationToken)
            .ConfigureAwait(false);
    }
}
