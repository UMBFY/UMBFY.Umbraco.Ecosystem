using UMBFY.Umbraco.StarterKit.StarterSites;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// 0.105: the starter sites use real photos (CC0, embedded as WebP) for heroes, covers and the workspace image, and
/// install them as Umbraco Image media. SVG templates are still recoloured to the theme; photos are used as they are.
/// </summary>
public sealed class StarterSitePhotoTests
{
    private static readonly IStarterSiteCatalog Catalog = new EmbeddedStarterSiteCatalog();

    [Theory]
    [InlineData("photo.webp", true, "Image", "hero.webp")]
    [InlineData("photo.JPG", true, "Image", "hero.jpg")]
    [InlineData("hero-studio.svg", false, "umbracoMediaVectorGraphics", "hero.svg")]
    public void A_template_decides_the_media_type_and_file_name(string template, bool photo, string mediaType, string file)
    {
        Assert.Equal(photo, StarterMediaFiles.IsPhoto(template));
        Assert.Equal(mediaType, StarterMediaFiles.MediaType(template));
        Assert.Equal(file, StarterMediaFiles.FileName("hero", template));
    }

    [Fact]
    public void Every_photo_a_starter_site_uses_is_embedded_as_a_real_webp()
    {
        string[] photos = Catalog.All.SelectMany(k => k.Media).Select(m => m.Template)
            .Where(StarterMediaFiles.IsPhoto).Distinct().ToArray();

        Assert.True(photos.Length >= 9, "the starter sites lost their photos");
        foreach (string photo in photos)
        {
            byte[] bytes = Assert.IsType<byte[]>(Catalog.Photo(photo));
            Assert.True(bytes.Length > 5_000, photo + " is too small to be a photo");
            Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
            Assert.Equal("WEBP", System.Text.Encoding.ASCII.GetString(bytes, 8, 4));
            Assert.True(bytes.Length < 150_000, photo + " is larger than a starter photo should be");
            Assert.True(Catalog.HasMedia(photo));
        }
    }

    [Fact]
    public void No_starter_site_shows_the_same_photo_twice()
    {
        foreach (var kit in Catalog.All)
        {
            string[] repeated = kit.Media.Select(m => m.Template).Where(StarterMediaFiles.IsPhoto)
                .GroupBy(t => t, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToArray();
            Assert.True(repeated.Length == 0, $"{kit.Id} repeats {string.Join(", ", repeated)}");
        }
    }

    [Fact]
    public void A_photo_is_never_read_as_an_svg_template_and_an_unknown_photo_is_missing()
    {
        Assert.Null(Catalog.Template("photo-studio.webp"));
        Assert.Null(Catalog.Photo("hero-studio.svg"));
        Assert.Null(Catalog.Photo("no-such-photo.webp"));
        Assert.False(Catalog.HasMedia("no-such-photo.webp"));
        Assert.True(Catalog.HasMedia("hero-studio.svg"));
    }

    [Fact]
    public void Every_embedded_photo_is_recorded_as_cc0_with_its_source()
    {
        string root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            root = Path.GetDirectoryName(root) ?? throw new InvalidOperationException("Repository root not found.");
        }

        string media = Path.Combine(root, "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/StarterSites/Media");
        string record = File.ReadAllText(Path.Combine(media, "PHOTOS.md"));
        foreach (string file in Directory.GetFiles(media, "*.webp"))
        {
            string row = record.Split('\n').FirstOrDefault(l => l.Contains("`" + Path.GetFileName(file) + "`", StringComparison.Ordinal))
                ?? throw new Xunit.Sdk.XunitException(Path.GetFileName(file) + " is not recorded in PHOTOS.md");
            Assert.Contains("https://pxhere.com/en/photo/", row, StringComparison.Ordinal);
            Assert.Contains("CC0 1.0", row, StringComparison.Ordinal);
        }
    }
}
