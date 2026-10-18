using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Header;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Search;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-08.9: header Search and Language Switcher, the Search Results block, and the document type clean-up.</summary>
public sealed class SearchAndCleanupTests
{
    private static readonly HeaderItemFrame Frame = new("umbfy-header-item umbfy-header-search");

    [Fact]
    public void HeaderGrid_OffersSearchAndLanguages()
    {
        Assert.Contains(HeaderBuilderAliases.SearchKey, HeaderGridLayout.ItemKeys);
        Assert.Contains(HeaderBuilderAliases.LanguagesKey, HeaderGridLayout.ItemKeys);
        Assert.Contains(HeaderBuilderAliases.Search, HeaderBuilderAliases.Items);
        Assert.Contains(HeaderBuilderAliases.Languages, HeaderBuilderAliases.Items);
    }

    [Fact]
    public void SearchResults_IsAPageBlock_WithStableKeys()
    {
        Assert.Contains(SiteBuilderAliases.SearchResultsBlockKey, BlockGridLayout.PackageBlockKeys);
        Assert.Equal(Guid.Parse("a1000001-0008-4000-8000-000000000024"), SiteBuilderAliases.SearchResultsBlockKey);
        Assert.Equal(Guid.Parse("a1000001-0008-4000-8000-000000000025"), SiteBuilderAliases.SearchResultsSettingsKey);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData("  pricing  ", "pricing")]
    public void Normalize_TrimsAndDropsEmptyQueries(string? input, string? expected) =>
        Assert.Equal(expected, ExamineSiteSearch.Normalize(input));

    [Fact]
    public void Normalize_CapsTheQueryLength() =>
        Assert.Equal(ExamineSiteSearch.MaxQueryLength, ExamineSiteSearch.Normalize(new string('a', 500))!.Length);

    [Fact]
    public void ResultPageCount_RoundsUp()
    {
        Assert.Equal(3, new SiteSearchResult("x", [], 21, 1, 10).PageCount);
        Assert.Equal(0, SiteSearchResult.Empty("x", 10).PageCount);
    }

    [Fact]
    public void PageUrl_EscapesTheQuery_AndLeavesOutPageOne()
    {
        Assert.Equal("/search/?q=a%26b%20c", SearchResultsBlockMapper.PageUrl("/search/", "a&b c", 1));
        Assert.Equal("/search/?q=x&p=3", SearchResultsBlockMapper.PageUrl("/search/", "x", 3));
    }

    [Fact]
    public void HeaderSearch_IsALabelledGetForm_AndEncodesValues()
    {
        string box = HeaderBuilderMarkup.RenderSearch(new HeaderSearchRenderModel(Frame, "/search/?a=\"b\"", "Find <it>", "box", "s1"));
        Assert.Contains("role=\"search\" method=\"get\" action=\"/search/?a=&quot;b&quot;\"", box, StringComparison.Ordinal);
        Assert.Contains("<label class=\"umbfy-visually-hidden\" for=\"s1\">Search</label>", box, StringComparison.Ordinal);
        Assert.Contains("name=\"q\"", box, StringComparison.Ordinal);
        Assert.Contains("placeholder=\"Find &lt;it&gt;\"", box, StringComparison.Ordinal);
        Assert.StartsWith("<div ", box, StringComparison.Ordinal);

        string button = HeaderBuilderMarkup.RenderSearch(new HeaderSearchRenderModel(Frame, "/search/", "Search", "button", "s2"));
        Assert.StartsWith("<details ", button, StringComparison.Ordinal);
        Assert.Contains("<summary class=\"umbfy-header-search__toggle\">", button, StringComparison.Ordinal);
    }

    [Fact]
    public void Languages_MarkTheCurrentOne_AndSetLangAndHreflang()
    {
        HeaderLanguage[] languages =
        [
            new("en-US", "EN", "/", Current: true),
            new("da-DK", "DA", "/da/", Current: false),
        ];
        string inline = HeaderBuilderMarkup.RenderLanguages(new HeaderLanguagesRenderModel(Frame, languages, "inline"));
        Assert.StartsWith("<nav ", inline, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Language\"", inline, StringComparison.Ordinal);
        Assert.Contains("<a href=\"/\" hreflang=\"en-US\" lang=\"en-US\" aria-current=\"true\">EN</a>", inline, StringComparison.Ordinal);
        Assert.Contains("<a href=\"/da/\" hreflang=\"da-DK\" lang=\"da-DK\">DA</a>", inline, StringComparison.Ordinal);

        string menu = HeaderBuilderMarkup.RenderLanguages(new HeaderLanguagesRenderModel(Frame, languages, "menu"));
        Assert.Contains("<summary aria-label=\"Language: EN\">", menu, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("da-DK", false, "DA")]
    [InlineData("de-DE", true, "Deutsch")]
    [InlineData("Other site", false, "Other site")]
    public void LanguageLabel_IsTheCodeOrTheLanguagesOwnName(string culture, bool names, string expected) =>
        Assert.Equal(expected, HeaderBuilderBlockMapper.LanguageLabel(culture, names));

    [Fact]
    public void Cleanup_RetiresTheUnusedDataTypes()
    {
        Assert.Equal(
            [
                StarterKitDataTypeCatalog.ComponentVariantKey,
                StarterKitDataTypeCatalog.HeroVariantKey,
                StarterKitDataTypeCatalog.AlignmentKey,
                StarterKitDataTypeCatalog.SectionAppearanceKey,
                StarterKitDataTypeCatalog.ColorTokenPickerKey,
                StarterKitDataTypeCatalog.ContentStylePickerKey,
                StarterKitDataTypeCatalog.SectionStylePickerKey,
            ],
            RetiredSchema.DataTypes);
        Assert.All(RetiredSchema.DataTypes, k => Assert.True(RetiredSchema.IsPackageDataType(k)));
        Assert.False(RetiredSchema.IsPackageDataType(Guid.NewGuid()));
    }

    [Fact]
    public void Cleanup_FriendlyNamesDropThePrefix_AndAreUnique()
    {
        Assert.All(StarterKitComponentSchemaInstaller.FriendlyNames, n => Assert.DoesNotMatch("^UMBFY", n.Name));
        Assert.Equal(StarterKitComponentSchemaInstaller.FriendlyNames.Count, StarterKitComponentSchemaInstaller.FriendlyNames.Select(n => n.Key).Distinct().Count());
    }

    [Fact]
    public void Cleanup_NewFoldersSitUnderComponents()
    {
        foreach (Guid key in new[] { SchemaFolderCatalog.DocLayoutBlocksKey, SchemaFolderCatalog.DocFormsKey, SchemaFolderCatalog.DocHeaderFooterBuilderKey })
        {
            (Guid _, string name, Guid? parent) = Assert.Single(SchemaFolderCatalog.DocumentTypeFolders, f => f.Key == key);
            Assert.Equal(SchemaFolderCatalog.DocComponentsKey, parent);
            Assert.False(string.IsNullOrWhiteSpace(name));
        }
    }
}
