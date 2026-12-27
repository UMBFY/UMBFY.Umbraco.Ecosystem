using System.Reflection;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// The pictures in the Block Grid "Add block" picker: every package block has one, every picture ships in the package,
/// the pictures are inert SVG, and a picture or colour a site chose for a package block survives an upgrade.
/// </summary>
public sealed class BlockThumbnailTests
{
    private const string Folder = "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/block-thumbnails";

    [Fact]
    public void Every_package_block_has_a_picture_that_ships_in_the_package()
    {
        string dir = Path.Combine(Root(), Folder);
        HashSet<string> files = Directory.GetFiles(dir, "*.svg").Select(f => Path.GetFileNameWithoutExtension(f)!).ToHashSet();

        Assert.Equal(BlockGridLayout.PackageBlockKeys.Count, BlockGridLayout.ThumbnailFiles.Count);
        Assert.Equal(BlockGridLayout.ThumbnailFiles.Count, BlockGridLayout.ThumbnailFiles.Distinct().Count());
        Assert.All(BlockGridLayout.ThumbnailFiles, f => Assert.Contains(f, files));

        // No picture is left over from a block that no longer exists.
        Assert.Empty(files.Except(BlockGridLayout.ThumbnailFiles));
    }

    [Fact]
    public void Pictures_are_inert_svg()
    {
        foreach (string file in Directory.GetFiles(Path.Combine(Root(), Folder), "*.svg"))
        {
            string text = File.ReadAllText(file);
            XDocument svg = XDocument.Parse(text);
            Assert.Equal("svg", svg.Root!.Name.LocalName);
            Assert.Equal("0 0 400 300", (string?)svg.Root.Attribute("viewBox"));
            Assert.False(string.IsNullOrWhiteSpace((string?)svg.Root.Attribute("aria-label")), file);

            // Shown in the backoffice: no script, event handler, external reference or embedded content.
            Assert.DoesNotContain(svg.Descendants(), e => e.Name.LocalName is "script" or "foreignObject" or "image" or "use" or "a");
            Assert.DoesNotContain(svg.Descendants().Attributes(), a => a.Name.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase)
                                                                  || a.Name.LocalName == "href");
            Assert.DoesNotContain("http", text.Replace("http://www.w3.org/2000/svg", string.Empty), StringComparison.OrdinalIgnoreCase);
            Assert.True(text.Length < 8_000, $"{Path.GetFileName(file)} is {text.Length} bytes");
        }
    }

    [Fact]
    public void A_new_site_gets_the_package_pictures()
    {
        JsonObject hero = Block(BlockGridLayout.BuildConfiguration(null), ComponentSchemaAliases.HeroContentKey);

        Assert.Equal("/App_Plugins/UMBFY.StarterKit/block-thumbnails/hero.svg", hero["thumbnail"]!.GetValue<string>());
        Assert.Equal(BlockThumbnails.BackgroundColor, hero["backgroundColor"]!.GetValue<string>());
        Assert.Null(hero["iconColor"]);
    }

    [Fact]
    public void A_picture_and_colours_the_site_chose_are_kept()
    {
        Dictionary<string, object> existing = Existing(new JsonObject
        {
            ["contentElementTypeKey"] = ComponentSchemaAliases.HeroContentKey.ToString(),
            ["thumbnail"] = "/media/agency/hero.png",
            ["backgroundColor"] = "#ffffff",
            ["iconColor"] = "#ff0000",
        });

        JsonObject hero = Block(BlockGridLayout.BuildConfiguration(existing), ComponentSchemaAliases.HeroContentKey);

        Assert.Equal("/media/agency/hero.png", hero["thumbnail"]!.GetValue<string>());
        Assert.Equal("#ffffff", hero["backgroundColor"]!.GetValue<string>());
        Assert.Equal("#ff0000", hero["iconColor"]!.GetValue<string>());
    }

    [Fact]
    public void A_site_picture_without_a_colour_gets_no_package_colour()
    {
        Dictionary<string, object> existing = Existing(new JsonObject
        {
            ["contentElementTypeKey"] = ComponentSchemaAliases.FaqContentKey.ToString(),
            ["thumbnail"] = "~/wwwroot/faq.jpg",
        });

        JsonObject faq = Block(BlockGridLayout.BuildConfiguration(existing), ComponentSchemaAliases.FaqContentKey);

        Assert.Equal("~/wwwroot/faq.jpg", faq["thumbnail"]!.GetValue<string>());
        Assert.Null(faq["backgroundColor"]);
    }

    [Fact]
    public void A_site_colour_without_a_picture_is_kept_beside_the_package_picture()
    {
        Dictionary<string, object> existing = Existing(new JsonObject
        {
            ["contentElementTypeKey"] = ComponentSchemaAliases.PricingContentKey.ToString(),
            ["backgroundColor"] = "#123456",
        });

        JsonObject pricing = Block(BlockGridLayout.BuildConfiguration(existing), ComponentSchemaAliases.PricingContentKey);

        Assert.Equal(BlockThumbnails.Url("pricing"), pricing["thumbnail"]!.GetValue<string>());
        Assert.Equal("#123456", pricing["backgroundColor"]!.GetValue<string>());
    }

    [Fact]
    public void A_package_picture_from_an_older_version_is_replaced_and_the_result_is_stable()
    {
        Dictionary<string, object> existing = Existing(new JsonObject
        {
            ["contentElementTypeKey"] = SiteBuilderAliases.SectionBlockKey.ToString(),
            ["thumbnail"] = "/App_Plugins/UMBFY.StarterKit/block-thumbnails/old-section.svg",
            ["backgroundColor"] = BlockThumbnails.BackgroundColor,
        });

        IDictionary<string, object> config = BlockGridLayout.BuildConfiguration(existing);
        Assert.Equal(BlockThumbnails.Url("section"), Block(config, SiteBuilderAliases.SectionBlockKey)["thumbnail"]!.GetValue<string>());

        // Reconciling again changes nothing, so the schema step does not rewrite the data type on every run.
        Assert.True(BlockGridLayout.IsEquivalent(config, BlockGridLayout.BuildConfiguration(config)));
    }

    [Fact]
    public void An_agency_block_keeps_its_own_picture()
    {
        Guid custom = Guid.NewGuid();
        Dictionary<string, object> existing = Existing(new JsonObject
        {
            ["contentElementTypeKey"] = custom.ToString(),
            ["label"] = "Agency block",
            ["thumbnail"] = "/media/agency.png",
        });

        Assert.Equal("/media/agency.png", Block(BlockGridLayout.BuildConfiguration(existing), custom)["thumbnail"]!.GetValue<string>());
    }

    private static Dictionary<string, object> Existing(JsonObject block) => new() { ["blocks"] = new JsonArray(block) };

    private static JsonObject Block(IDictionary<string, object> config, Guid key) =>
        (JsonObject)((JsonArray)config["blocks"]).Single(b => b!["contentElementTypeKey"]!.GetValue<string>() == key.ToString())!;

    private static string Root()
    {
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;
        while (!File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir)!;
        }

        return dir;
    }
}
