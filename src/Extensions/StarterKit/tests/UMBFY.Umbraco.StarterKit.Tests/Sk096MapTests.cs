using System.Reflection;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.96: Map &amp; Location — styles, coordinates, provider URLs, click to load, details and schema.</summary>
public sealed class Sk096MapTests
{
    private static readonly MarketingMarkupRenderer Renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());
    private static readonly MapPoint Rotterdam = new(51.9225, 4.47917);

    private static MapContent Place(string provider = "openstreetmap", string load = "click", MapPoint? point = null, bool coordinates = true) => new(
        "Visit us",
        Description: "Five minutes from the station.",
        LocationName: "Harbor Physio",
        Address: ["Harbour Street 12", "3011 AB Rotterdam"],
        Point: coordinates ? point ?? Rotterdam : null,
        Phone: "+31 (0)10 123 4567",
        Email: "hello@harbor.test",
        OpeningHours: ["Mon–Fri 08:00–20:00", "Sat 09:00–13:00"],
        Provider: provider,
        Load: load);

    private static string Render(MapContent content, string variant = "split") =>
        Renderer.RenderMap(new(content, variant, StarterKitConstants.DefaultThemeId, "umbfy-block umbfy-component umbfy-component--map umbfy-component--variant-" + variant));

    [Theory]
    [InlineData(null, "split")]
    [InlineData("Map Beside Details", "split")]
    [InlineData("Map First", "split-reverse")]
    [InlineData("Map Banner", "banner")]
    [InlineData("full-width", "banner")]
    [InlineData("Map with Card", "overlay")]
    [InlineData("Map Above Details", "stacked")]
    [InlineData("Map Only", "map-only")]
    [InlineData("nonsense", "split")]
    public void Normalize_MapsNamesAndIds(string? value, string expected) => Assert.Equal(expected, MapLayout.Normalize(value));

    [Fact]
    public void Registry_HasSixStyles_AndEveryOneNormalizesToItself()
    {
        Assert.Equal(MapLayout.Variants, MapComponent.Instance.SupportedVariants.Select(v => v.Id));
        Assert.All(MapComponent.Instance.SupportedVariants, v => Assert.Equal(v.Id, MapLayout.Normalize(v.Name)));
        Assert.Contains(MarketingComponentRegistration.All, c => c.Id == StarterKitConstants.MapComponentId);
    }

    [Theory]
    [InlineData("51.9225, 4.47917", 51.9225, 4.47917)]
    [InlineData("51.9225,4.47917", 51.9225, 4.47917)]
    [InlineData(" -33.8568  151.2153 ", -33.8568, 151.2153)]
    [InlineData("40.712776; -74.005974", 40.712776, -74.005974)]
    public void Coordinates_ParseDecimalDegrees(string value, double lat, double lon)
    {
        MapPoint? point = MapLayout.ParsePoint(value);
        Assert.Equal(new MapPoint(lat, lon), point);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Rotterdam")]
    [InlineData("91, 4")]
    [InlineData("51, 181")]
    [InlineData("51.9 4.4 7")]
    [InlineData("NaN, 4")]
    [InlineData("51,9225, 4,47917")]
    public void Coordinates_RejectAnythingElse(string? value) => Assert.Null(MapLayout.ParsePoint(value));

    [Fact]
    public void Choices_FallBackToTheirDefaults()
    {
        Assert.Equal("openstreetmap", MapLayout.Provider(null));
        Assert.Equal("google", MapLayout.Provider("Google Maps"));
        Assert.Equal("neighbourhood", MapLayout.Zoom("x"));
        Assert.Equal("street", MapLayout.Zoom("street"));
        Assert.Equal("medium", MapLayout.Height(null));
        Assert.Equal("click", MapLayout.Load("whatever"));
        Assert.Equal("auto", MapLayout.Load("Load automatically"));
        Assert.Equal(17, MapLayout.ZoomLevel("street"));
        Assert.Equal(15, MapLayout.ZoomLevel("neighbourhood"));
    }

    [Fact]
    public void OpenStreetMap_EmbedsABoundingBoxAroundTheMarker_AndNeedsCoordinates()
    {
        string url = MapLayout.EmbedUrl("openstreetmap", Rotterdam, "Harbour Street 12", "neighbourhood")!;
        Assert.StartsWith("https://www.openstreetmap.org/export/embed.html?bbox=", url, StringComparison.Ordinal);
        Assert.EndsWith("&layer=mapnik&marker=51.9225%2C4.47917", url, StringComparison.Ordinal);
        double[] box = Uri.UnescapeDataString(Regex.Match(url, "bbox=([^&]+)").Groups[1].Value).Split(',').Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        Assert.True(box[0] < Rotterdam.Longitude && Rotterdam.Longitude < box[2]);
        Assert.True(box[1] < Rotterdam.Latitude && Rotterdam.Latitude < box[3]);

        Assert.Null(MapLayout.EmbedUrl("openstreetmap", null, "Harbour Street 12", "city"));
        Assert.Equal("https://www.openstreetmap.org/search?query=Harbour%20Street%2012", MapLayout.OpenUrl("openstreetmap", null, "Harbour Street 12", "city"));
        Assert.Equal("https://www.openstreetmap.org/directions?to=51.9225%2C4.47917", MapLayout.DirectionsUrl("openstreetmap", Rotterdam, null));
    }

    [Fact]
    public void Google_UsesCoordinatesFirst_ThenTheEncodedAddress()
    {
        Assert.Equal("https://maps.google.com/maps?q=51.9225%2C4.47917&z=13&hl=nl&output=embed", MapLayout.EmbedUrl("google", Rotterdam, "x", "city", "nl-NL"));
        Assert.Equal(
            "https://maps.google.com/maps?q=Caf%C3%A9%20%22A%26B%22%2C%20%3Cmain%3E&z=15&output=embed",
            MapLayout.EmbedUrl("google", null, "Café \"A&B\", <main>", "neighbourhood"));
        Assert.Null(MapLayout.EmbedUrl("google", null, null, "city"));
        Assert.Equal("https://www.google.com/maps/dir/?api=1&destination=Main%20St%201", MapLayout.DirectionsUrl("google", null, "Main St 1"));
    }

    [Fact]
    public void ClickToLoad_RequestsNothingUntilAsked_AndOffersALinkWithoutScripts()
    {
        string html = Render(Place());

        // The only iframe is inside the inert template.
        string outside = Regex.Replace(html, "<template data-umbfy-embed-template>.*?</template>", string.Empty);
        Assert.DoesNotContain("<iframe", outside, StringComparison.Ordinal);
        Assert.Contains("<template data-umbfy-embed-template><iframe class=\"umbfy-map__frame\" src=\"https://www.openstreetmap.org/export/embed.html?bbox=", html, StringComparison.Ordinal);
        Assert.Contains("<button type=\"button\" class=\"umbfy-btn umbfy-btn--primary umbfy-btn--umbfy-button-default\" data-umbfy-embed-load>Show map</button>", html, StringComparison.Ordinal);
        Assert.Contains("The map loads from OpenStreetMap when you choose to show it.", html, StringComparison.Ordinal);
        Assert.Contains("<a class=\"umbfy-embed__open\" href=\"https://www.openstreetmap.org/?mlat=51.9225&amp;mlon=4.47917#map=15/51.9225/4.47917\" target=\"_blank\" rel=\"noopener noreferrer\">Open in OpenStreetMap</a>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void LoadAutomatically_RendersTheSandboxedFrameWithATitle()
    {
        string html = Render(Place("google", "auto"));
        Assert.DoesNotContain("data-umbfy-embed", html, StringComparison.Ordinal);
        Assert.Contains("<iframe class=\"umbfy-map__frame\" src=\"https://maps.google.com/maps?q=51.9225%2C4.47917&amp;z=15&amp;output=embed\" title=\"Map: Harbor Physio\" loading=\"lazy\"", html, StringComparison.Ordinal);
        Assert.Contains("sandbox=\"allow-scripts allow-same-origin allow-popups allow-popups-to-escape-sandbox\"", html, StringComparison.Ordinal);
        Assert.Contains("referrerpolicy=\"strict-origin-when-cross-origin\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void OpenStreetMapWithoutCoordinates_ShowsTheDetailsButNoMap()
    {
        string html = Render(Place(coordinates: false));
        Assert.DoesNotContain("umbfy-map__canvas", html, StringComparison.Ordinal);
        Assert.Contains("Harbour Street 12<br>3011 AB Rotterdam", html, StringComparison.Ordinal);
        // Directions fall back to a search for the address.
        Assert.Contains("href=\"https://www.openstreetmap.org/search?query=Harbour%20Street%2012%2C%203011%20AB%20Rotterdam\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Details_LinkPhoneAndEmail_ListHours_AndOfferDirections()
    {
        string html = Render(Place());
        Assert.Contains("<h3 class=\"umbfy-map__name\">Harbor Physio</h3>", html, StringComparison.Ordinal);
        Assert.Contains("<address class=\"umbfy-map__address\">", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"tel:+310101234567\">+31 (0)10 123 4567</a>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"mailto:hello@harbor.test\">hello@harbor.test</a>", html, StringComparison.Ordinal);
        Assert.Contains("Opening hours</p><ul><li>Mon–Fri 08:00–20:00</li><li>Sat 09:00–13:00</li></ul>", html, StringComparison.Ordinal);
        Assert.Contains("class=\"umbfy-btn umbfy-btn--outline umbfy-map__directions\" href=\"https://www.openstreetmap.org/directions?to=51.9225%2C4.47917\" target=\"_blank\" rel=\"noopener noreferrer\">Get directions", html, StringComparison.Ordinal);

        string off = Render(Place() with { Directions = false, Email = "not an email", Phone = "12" });
        Assert.DoesNotContain("umbfy-map__directions", off, StringComparison.Ordinal);
        Assert.DoesNotContain("mailto:", off, StringComparison.Ordinal);
        Assert.DoesNotContain("tel:", off, StringComparison.Ordinal);
    }

    [Fact]
    public void EditorText_IsEncoded_Everywhere()
    {
        string html = Render(Place("google", "auto", coordinates: false) with
        {
            LocationName = "<script>alert(1)</script>",
            Address = ["\"><img src=x onerror=alert(1)>"],
            OpeningHours = ["<b>9</b>"],
        });
        Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<img", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>", html, StringComparison.Ordinal);
        Assert.Contains("q=%22%3E%3Cimg%20src%3Dx%20onerror%3Dalert%281%29%3E", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("split")]
    [InlineData("split-reverse")]
    [InlineData("banner")]
    [InlineData("overlay")]
    [InlineData("stacked")]
    [InlineData("map-only")]
    public void EveryStyle_IsWellFormed_AndMarksItsLayout(string variant)
    {
        string html = Render(Place(), variant);
        Assert.Equal(Regex.Matches(html, "<div[ >]").Count, Regex.Matches(html, "</div>").Count);
        Assert.Single(Regex.Matches(html, "<section"));
        Assert.EndsWith("</section>", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-map--" + variant + " umbfy-map--h-medium", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-map__layout--" + variant, html, StringComparison.Ordinal);
        Assert.Equal(variant != "map-only", html.Contains("umbfy-map__details", StringComparison.Ordinal));
        // The details come before the map in the markup in the side-by-side styles (also in Map First).
        if (variant is "split" or "split-reverse")
        {
            Assert.True(html.IndexOf("umbfy-map__details", StringComparison.Ordinal) < html.IndexOf("umbfy-map__canvas", StringComparison.Ordinal));
        }

        // Only the banner leaves the page-width container out (it runs edge to edge).
        Assert.Equal(variant != "banner", html.Contains("<div class=\"umbfy-container\">", StringComparison.Ordinal));
    }

    [Fact]
    public void Texts_AreTranslatable_WithEnglishDefaults()
    {
        Assert.Equal("Show map", FormTexts.Default[FormTexts.MapShow]);
        Assert.Equal("Get directions", FormTexts.Default[FormTexts.MapDirections]);
        string html = Render(Place() with { Texts = new MapTexts("Kaart tonen", "De kaart komt van {0}.", "Openen in {0}", "Route plannen", "Openingstijden") });
        Assert.Contains(">Kaart tonen</button>", html, StringComparison.Ordinal);
        Assert.Contains("De kaart komt van OpenStreetMap.", html, StringComparison.Ordinal);
        Assert.Contains(">Route plannen<", html, StringComparison.Ordinal);
        // A translation with a broken placeholder is used as written.
        Assert.Contains("Broken {x", Render(Place() with { Texts = new MapTexts(Notice: "Broken {x") }), StringComparison.Ordinal);
    }

    [Fact]
    public void Stylesheet_Script_AndPicker_CoverTheMap()
    {
        string css = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css");
        foreach (string rule in new[] { ".umbfy-map--h-short", ".umbfy-map--h-tall", ".umbfy-map__canvas {", ".umbfy-map__placeholder {", ".umbfy-map__layout--split-reverse > .umbfy-map__canvas { order: -1; }", ".umbfy-map__layout--banner > .umbfy-map__canvas { border-radius: 0; }", ".umbfy-component--map.umbfy-map--banner { padding-block: 0; }" })
        {
            Assert.Contains(rule, css, StringComparison.Ordinal);
        }

        string js = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-embed.js");
        Assert.Contains("template[data-umbfy-embed-template]", js, StringComparison.Ordinal);
        Assert.Contains("placeholder.replaceWith(content)", js, StringComparison.Ordinal);
        Assert.Contains("umbfy-embed.js", (Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/SiteBuilder/UmbfyHtmlHelperExtensions.cs") + Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-enhance.js")), StringComparison.Ordinal);
        Assert.Contains("App_Plugins/UMBFY.StarterKit/umbfy-embed.js", Read("tests/StarterKit/CleanHost/Fixtures/expected-installed.json"), StringComparison.Ordinal);

        string variants = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/src/shared/variants.ts");
        Assert.Contains("\"umbfy.component.map\": {", variants, StringComparison.Ordinal);
        Assert.Contains(".thumb[data-layout^=\"map-\"]", Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/src/property-editors/variant-picker.element.ts"), StringComparison.Ordinal);
    }

    [Fact]
    public void Schema_InstallsThePairInTheMediaGroup_WithLocationFieldsAndChoices()
    {
        string installer = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Components/Schema/StarterKitComponentSchemaInstaller.cs");
        foreach (string alias in new[] { "locationName", "address", "coordinates", "phone", "email", "openingHours" })
        {
            Assert.Contains("Prop(\"" + alias + "\"", installer, StringComparison.Ordinal);
        }

        string maps = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Components/Schema/StarterKitComponentSchemaInstaller.Maps.cs");
        foreach (string alias in new[] { "showDirections", "buttons", "mapProvider", "mapZoom", "mapHeight", "mapLoad" })
        {
            Assert.Contains("Prop(\"" + alias + "\"", maps, StringComparison.Ordinal);
        }

        Assert.Contains("ComponentSchemaAliases.MapContentKey, ComponentSchemaAliases.MapSettingsKey, WithHeading(\"Map & Location\"), SiteBuilderAliases.GroupMediaKey",
            Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Components/Schema/BlockGridLayout.cs"), StringComparison.Ordinal);
        Assert.Contains(StarterKitComponentSchemaInstaller.ComponentSettings, c => c.ComponentId == StarterKitConstants.MapComponentId && c.SettingsKey == ComponentSchemaAliases.MapSettingsKey);
        Assert.Equal(StarterKitComponentSchemaInstaller.MapProviderItems.Split(',').Select(i => i.Split('|')[0]), MapLayout.Providers);
        Assert.Equal(StarterKitComponentSchemaInstaller.MapZoomItems.Split(',').Select(i => i.Split('|')[0]), MapLayout.Zooms);
        Assert.Equal(StarterKitComponentSchemaInstaller.MapHeightItems.Split(',').Select(i => i.Split('|')[0]), MapLayout.Heights);
        Assert.Equal(StarterKitComponentSchemaInstaller.MapLoadItems.Split(',').Select(i => i.Split('|')[0]), MapLayout.Loads);
    }

    private static string Read(string path) => File.ReadAllText(Path.Combine(Root(), path));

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
