using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// SK-08.3.1: the fonts the Theme Designer offers, and what it makes of a font file picked in the Media
/// library (the editor never uploads or reads files itself: it sends a media key and gets a description).
/// </summary>
public sealed class FontPickerTests
{
    [Theory]
    [InlineData("google:inter")]
    [InlineData("google:jetbrains-mono")]
    [InlineData("google:anton")]
    [InlineData("google:bitter")]
    [InlineData("system:sans")]
    [InlineData("system:mono")]
    public void Catalog_offers_the_font(string id) => Assert.NotNull(ThemeFontCatalog.Find(id));

    [Fact]
    public void Catalog_ids_are_unique_and_well_formed()
    {
        Assert.Equal(ThemeFontCatalog.All.Count, ThemeFontCatalog.All.Select(f => f.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(ThemeFontCatalog.All, font =>
        {
            Assert.StartsWith(font.Source + ":", font.Id, StringComparison.Ordinal);
            Assert.Contains(font.Category, new[] { "sans", "serif", "display", "mono" });
            Assert.False(string.IsNullOrWhiteSpace(font.Fallback));
        });
    }

    [Fact]
    public void Catalog_covers_every_category_with_web_fonts()
    {
        foreach (string category in new[] { "sans", "serif", "display", "mono" })
        {
            Assert.Contains(ThemeFontCatalog.All, f => f.Source == ThemeFont.SourceGoogle && f.Category == category);
        }
    }

    [Fact]
    public void Custom_font_sits_on_the_fallback_of_its_category()
    {
        ThemeFont? font = ThemeFontCatalog.Custom("Brand Sans", "serif");
        Assert.NotNull(font);
        Assert.Equal("custom:brand-sans", font!.Id);
        Assert.Equal(ThemeFontCatalog.SerifFallback, font.Fallback);
        Assert.Equal("\"Brand Sans\", " + ThemeFontCatalog.SerifFallback, font.Stack);
    }

    [Theory]
    [InlineData("/media/abc/brand-sans.woff2", "Brand Sans", 400, "normal", "woff2")]
    [InlineData("/media/abc/brand-sans-bold.woff2", "Brand Sans", 700, "normal", "woff2")]
    [InlineData("/media/abc/BrandSans-SemiBoldItalic.woff", "Brand Sans", 600, "italic", "woff")]
    [InlineData("/media/abc/acme_display_300.woff2", "Acme Display", 300, "normal", "woff2")]
    [InlineData("/media/abc/acme-webfont-regular.woff2", "Acme", 400, "normal", "woff2")]
    [InlineData("/media/abc/acme-black-oblique.woff2", "Acme", 900, "italic", "woff2")]
    // Umbraco lower-cases a media file name, so the words arrive run together.
    [InlineData("/media/jo0ji31d/latolatin-bold.woff2", "Latolatin", 700, "normal", "woff2")]
    [InlineData("/media/r3vhd4v2/latolatin-lightitalic.woff2", "Latolatin", 300, "italic", "woff2")]
    [InlineData("/media/abc/blackmore-semibold.woff2", "Blackmore", 600, "normal", "woff2")]
    public void Describe_reads_the_file_name(string url, string name, int weight, string style, string format)
    {
        FontFileDescription? described = FontFileNaming.Describe(url, out string? error);

        Assert.Null(error);
        Assert.NotNull(described);
        Assert.Equal(url, described!.Url);
        Assert.Equal(name, described.SuggestedName);
        Assert.Equal(weight, described.Weight);
        Assert.Equal(style, described.Style);
        Assert.Equal(format, described.Format);
    }

    [Fact]
    public void Describe_keeps_a_query_string_but_reads_the_file()
    {
        FontFileDescription? described = FontFileNaming.Describe("/media/abc/brand-bold.woff2?rnd=133", out string? error);

        Assert.Null(error);
        Assert.Equal("woff2", described!.Format);
        Assert.Equal(700, described.Weight);
        Assert.Equal("/media/abc/brand-bold.woff2?rnd=133", described.Url);
    }

    [Theory]
    [InlineData("/media/abc/brand.ttf")]
    [InlineData("/media/abc/brand.otf")]
    [InlineData("/media/abc/brand.eot")]
    [InlineData("/media/abc/brand.svg")]
    [InlineData("/media/abc/brand.css")]
    [InlineData("/media/abc/brand")]
    [InlineData("")]
    [InlineData(null)]
    public void Describe_refuses_anything_a_browser_should_not_load(string? url)
    {
        Assert.Null(FontFileNaming.Describe(url, out string? error));
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void Family_name_falls_back_when_the_file_says_nothing()
        => Assert.Equal("Custom font", FontFileNaming.FamilyName("bold-italic-webfont"));

    [Fact]
    public void Family_name_stays_within_the_catalogue_limit()
    {
        string name = FontFileNaming.FamilyName(new string('a', 120));
        Assert.True(name.Length <= 60);
        Assert.NotNull(ThemeFontCatalog.Custom(name, "sans"));
    }

    [Fact]
    public void Described_file_survives_a_round_trip_through_the_recipe()
    {
        FontFileDescription described = FontFileNaming.Describe("/media/abc/brand-sans-bold.woff2", out _)!;
        RecipeFont font = new RecipeFont
        {
            Id = "custom",
            Name = described.SuggestedName,
            Category = "sans",
            Files = [new RecipeFontFile { Url = described.Url, Weight = described.Weight, Style = described.Style }],
        }.Normalize();

        Assert.Equal("custom", font.Id);
        Assert.Equal("Brand Sans", font.Name);
        RecipeFontFile file = Assert.Single(font.Files!);
        Assert.Equal("/media/abc/brand-sans-bold.woff2", file.Url);
        Assert.Equal(700, file.Weight);
        Assert.Equal("normal", file.Style);
    }

    [Fact]
    public void Heading_and_body_can_use_different_custom_fonts()
    {
        ThemeRecipe recipe = new ThemeRecipe
        {
            Fonts = new RecipeFonts
            {
                Heading = new RecipeFont { Id = "custom", Name = "Brand Display", Category = "display", Files = [new RecipeFontFile { Url = "/media/a/display.woff2", Weight = 700 }] },
                Body = new RecipeFont { Id = "custom", Name = "Brand Text", Category = "serif", Files = [new RecipeFontFile { Url = "/media/a/text.woff2" }] },
            },
        }.Normalize();

        Assert.Equal("Brand Display", recipe.Fonts.Heading.Name);
        Assert.Equal("Brand Text", recipe.Fonts.Body.Name);
        Assert.Equal("custom:brand-display", recipe.Fonts.Heading.Resolve().Id);
        Assert.Equal("custom:brand-text", recipe.Fonts.Body.Resolve().Id);
    }

    [Fact]
    public void Native_projection_keeps_uploaded_files_when_the_id_is_set_natively()
    {
        ThemeRecipe previous = new ThemeRecipe
        {
            Fonts = new RecipeFonts
            {
                Heading = new RecipeFont { Id = "custom", Name = "Brand Display", Category = "display", Files = [new RecipeFontFile { Url = "/media/a/display.woff2", Weight = 700 }] },
                Body = new RecipeFont { Id = "custom", Name = "Brand Text", Category = "serif", Files = [new RecipeFontFile { Url = "/media/a/text.woff2" }] },
            },
        }.Normalize();

        // The native properties own the id, the name and the category; the files have no native owner yet.
        ThemeRecipe projected = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>
            {
                ["fontHeadingId"] = "custom",
                ["fontHeadingName"] = "Brand Display",
                ["fontHeadingCategory"] = "display",
                ["fontBodyId"] = "custom",
                ["fontBodyName"] = "Brand Text",
                ["fontBodyCategory"] = "serif",
            },
            previous);

        Assert.Equal("/media/a/display.woff2", Assert.Single(projected.Fonts.Heading.Files!).Url);
        Assert.Equal("/media/a/text.woff2", Assert.Single(projected.Fonts.Body.Files!).Url);
        Assert.Equal("Brand Display", projected.Fonts.Heading.Name);
    }

    [Fact]
    public void Native_id_alone_keeps_the_custom_name_and_files()
    {
        ThemeRecipe previous = new ThemeRecipe
        {
            Fonts = new RecipeFonts
            {
                Heading = new RecipeFont { Id = "custom", Name = "Lato Latin", Category = "sans", Files = [new RecipeFontFile { Url = "/media/a/lato-bold.woff2", Weight = 700 }] },
                Body = new RecipeFont { Id = "google:lora" },
            },
        }.Normalize();

        // An older theme node has fontHeadingId but not fontHeadingName/Category yet.
        ThemeRecipe projected = ThemeRecipeProjection.Project(
            new Dictionary<string, string?> { ["fontHeadingId"] = "custom", ["fontBodyId"] = "google:lora" },
            previous);

        Assert.Equal("custom", projected.Fonts.Heading.Id);
        Assert.Equal("Lato Latin", projected.Fonts.Heading.Name);
        Assert.Equal("/media/a/lato-bold.woff2", Assert.Single(projected.Fonts.Heading.Files!).Url);
    }
}
