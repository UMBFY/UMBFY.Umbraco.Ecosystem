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

        // No picture is left over from a block or item that no longer exists.
        Assert.Empty(files.Except(BlockGridLayout.ThumbnailFiles).Except(BlockListThumbnails.Files));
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

    [Fact]
    public void Every_item_list_has_a_picture_that_ships_in_the_package()
    {
        HashSet<string> files = Directory.GetFiles(Path.Combine(Root(), Folder), "*.svg")
            .Select(f => Path.GetFileNameWithoutExtension(f)!).ToHashSet();

        Assert.All(BlockListThumbnails.Files, f => Assert.Contains(f, files));
        Assert.Equal(BlockListThumbnails.All.Count, BlockListThumbnails.All.Select(x => (x.DataType, x.Element)).Distinct().Count());
    }

    [Fact]
    public void Every_Block_List_the_schema_step_creates_is_in_the_picture_list()
    {
        // Each EnsureBlockListAsync call names its data type key first; a new list without a picture fails here.
        string schema = Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Components/Schema");
        var named = new HashSet<string>(StringComparer.Ordinal);
        foreach (string file in Directory.GetFiles(schema, "StarterKitComponentSchemaInstaller*.cs"))
        {
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(
                         File.ReadAllText(file), @"EnsureBlockListAsync\(\s*(\w+\.\w+)"))
            {
                named.Add(m.Groups[1].Value);
            }
        }

        Assert.Equal(24, named.Count);
        string catalog = File.ReadAllText(Path.Combine(schema, "BlockListThumbnails.cs"));
        Assert.All(named, key => Assert.Contains("(" + key + ",", catalog));
    }

    [Fact]
    public void An_item_list_gets_its_picture_and_keeps_a_site_choice_and_an_agency_item()
    {
        Guid agencyItem = Guid.NewGuid();
        var blocks = new JsonArray(
            new JsonObject { ["contentElementTypeKey"] = ComponentSchemaAliases.LogoItemKey.ToString(), ["label"] = "{{ name }}" },
            new JsonObject { ["contentElementTypeKey"] = agencyItem.ToString() });
        IReadOnlyDictionary<Guid, string> pictures = BlockListThumbnails.For(StarterKitDataTypeCatalog.LogoItemsKey);

        Assert.True(BlockListThumbnails.Apply(blocks, pictures));
        Assert.Equal("/App_Plugins/UMBFY.StarterKit/block-thumbnails/item-logo.svg", blocks[0]!["thumbnail"]!.GetValue<string>());
        Assert.Equal(BlockThumbnails.BackgroundColor, blocks[0]!["backgroundColor"]!.GetValue<string>());
        Assert.Equal("{{ name }}", blocks[0]!["label"]!.GetValue<string>());
        Assert.Null(blocks[1]!["thumbnail"]);

        // A second run changes nothing, so the data type is not saved again.
        Assert.False(BlockListThumbnails.Apply(blocks, pictures));

        // A picture the site chose stays.
        blocks[0]!["thumbnail"] = "/media/our-logo-card.png";
        Assert.False(BlockListThumbnails.Apply(blocks, pictures));
        Assert.Equal("/media/our-logo-card.png", blocks[0]!["thumbnail"]!.GetValue<string>());
    }

    [Fact]
    public void The_hero_form_list_shows_both_of_its_forms()
    {
        IReadOnlyDictionary<Guid, string> pictures = BlockListThumbnails.For(SiteBuilderAliases.HeroFormDataTypeKey);

        Assert.EndsWith("contact-form.svg", pictures[SiteBuilderAliases.ContactFormBlockKey]);
        Assert.EndsWith("newsletter.svg", pictures[SiteBuilderAliases.NewsletterBlockKey]);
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
