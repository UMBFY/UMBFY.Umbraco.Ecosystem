using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Strings;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Composers;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.106 (ADR-0023): opt-in culture variation for the website's pages.</summary>
public sealed class MultilingualTests
{
    private static readonly IShortStringHelper Strings = new DefaultShortStringHelper(new DefaultShortStringHelperConfig());

    /// <summary>The one source file allowed to make a type vary by culture (the guards in other tests skip it).</summary>
    internal const string CultureVariationSource = "StarterKitComponentSchemaInstaller.Multilingual.cs";

    [Fact]
    public void Only_the_website_pages_can_be_made_to_vary_and_never_the_theme()
    {
        HashSet<Guid> pages =
        [
            SiteBuilderAliases.HomeDocumentTypeKey, SiteBuilderAliases.PageDocumentTypeKey, SiteBuilderAliases.ArticleDocumentTypeKey,
            SiteBuilderAliases.SeoCompositionKey, SiteBuilderAliases.NavigationCompositionKey,
        ];
        Assert.True(StarterKitComponentSchemaInstaller.CultureVariantTypes.All(t => pages.Contains(t.Key)));
        Assert.DoesNotContain(StarterKitComponentSchemaInstaller.CultureVariantTypes, t => t.Key == SiteBuilderAliases.ThemeDocumentTypeKey);

        string source = System.IO.File.ReadAllText(Path.Combine(
            RepositoryRoot(), "src", "Extensions", "StarterKit", "UMBFY.Umbraco.StarterKit", "Components", "Schema", CultureVariationSource));
        Assert.DoesNotContain("ContentVariation.Segment", source, StringComparison.Ordinal);
    }

    private static string RepositoryRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !System.IO.File.Exists(Path.Combine(dir.FullName, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found");
    }

    [Fact]
    public void It_is_off_by_default_and_turning_it_on_re_runs_the_schema_steps()
    {
        StarterKitOptions options = new();
        Assert.False(options.Multilingual.Enabled);
        Assert.DoesNotContain("multilingual", StarterKitSchemaStartupHandler.CurrentStamp(options), StringComparison.Ordinal);

        options.Multilingual.Enabled = true;
        Assert.EndsWith("|multilingual", StarterKitSchemaStartupHandler.CurrentStamp(options), StringComparison.Ordinal);
    }

    [Fact]
    public void Pages_vary_by_culture_in_what_a_translator_changes_and_share_the_rest()
    {
        Dictionary<string, string[]> types = StarterKitComponentSchemaInstaller.CultureVariantTypes
            .ToDictionary(t => t.Alias, t => t.Properties);

        Assert.Equal(
            [SiteBuilderAliases.ArticleDocumentType, SiteBuilderAliases.HomeDocumentType, SiteBuilderAliases.NavigationComposition,
             SiteBuilderAliases.PageDocumentType, SiteBuilderAliases.SeoComposition],
            types.Keys.Order(StringComparer.Ordinal));
        Assert.Contains(SiteBuilderAliases.BlocksProperty, types[SiteBuilderAliases.HomeDocumentType]);
        Assert.Contains(SiteBuilderAliases.BlocksProperty, types[SiteBuilderAliases.PageDocumentType]);
        Assert.Contains(SiteBuilderAliases.MetaTitle, types[SiteBuilderAliases.SeoComposition]);
        Assert.Contains(SiteBuilderAliases.MetaDescription, types[SiteBuilderAliases.SeoComposition]);
        Assert.Contains(SiteBuilderAliases.NavigationTitle, types[SiteBuilderAliases.NavigationComposition]);

        // Shared between the languages: pictures, dates, switches, layout and the Site Settings link.
        string[] shared =
        [
            SiteBuilderAliases.SocialImage, SiteBuilderAliases.NoIndex, SiteBuilderAliases.HideFromNavigation,
            SiteBuilderAliases.SiteSettings, SiteBuilderAliases.ArticleDate, SiteBuilderAliases.ArticleImage,
            SiteBuilderAliases.StructuredDataType,
        ];
        Assert.DoesNotContain(types.Values.SelectMany(p => p), shared.Contains);
    }

    [Fact]
    public void Writing_a_new_page_goes_to_the_default_language_when_the_type_varies()
    {
        ContentType type = PageType(ContentVariation.Culture);
        Content page = new("About", -1, type);

        CultureContent.SetName(page, "About", "en-US");
        CultureContent.SetValue(page, "blocks", "{}", "en-US");
        CultureContent.SetValue(page, "noIndex", true, "en-US");

        Assert.Equal("About", page.GetCultureName("en-US"));
        Assert.Equal("{}", page.GetValue("blocks", "en-US"));
        Assert.Null(page.GetValue("blocks"));
        Assert.NotNull(page.GetValue("noIndex")); // stored on the invariant value, not the culture
    }

    [Fact]
    public void Writing_a_page_of_an_invariant_type_is_unchanged()
    {
        ContentType type = PageType(ContentVariation.Nothing);
        Content page = new("About", -1, type);

        CultureContent.SetName(page, "About", "en-US");
        CultureContent.SetValue(page, "blocks", "{}", "en-US");

        Assert.Equal("About", page.Name);
        Assert.Empty(page.AvailableCultures);
        Assert.Equal("{}", page.GetValue("blocks"));
    }

    [Fact]
    public void A_copied_website_is_renamed_in_every_language()
    {
        Content home = new("Northwind", -1, PageType(ContentVariation.Culture));
        home.SetCultureName("Northwind", "en-US");
        home.SetCultureName("Northwind DE", "de-DE");

        CultureContent.Rename(home, current => current?.Replace("Northwind", "Harbor", StringComparison.Ordinal));

        Assert.Equal("Harbor", home.GetCultureName("en-US"));
        Assert.Equal("Harbor DE", home.GetCultureName("de-DE"));
    }

    private static ContentType PageType(ContentVariation variation)
    {
        ContentType type = new(Strings, -1) { Alias = SiteBuilderAliases.PageDocumentType, Variations = variation };
        type.AddPropertyType(new PropertyType(Strings, "Umbraco.BlockGrid", ValueStorageType.Ntext, "blocks") { Name = "Blocks", Variations = variation }, "content", "Content");
        type.AddPropertyType(new PropertyType(Strings, "Umbraco.TrueFalse", ValueStorageType.Integer, "noIndex") { Name = "No index" }, "content", "Content");
        return type;
    }
}
