using System.Net;
using System.Reflection;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Licensing;
using UMBFY.Umbraco.StarterKit.StarterSites;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// 0.101: HTML Embed (a provider's widget code, scripts included, in an opaque-origin sandboxed frame) and Google Maps
/// embed code through Safe Embed.
/// </summary>
public sealed class Sk101HtmlEmbedTests
{
    private static readonly MarketingMarkupRenderer Renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());

    private const string Weather =
        "<a class=\"weatherwidget-io\" href=\"https://forecast7.com/en/52d374d90/amsterdam/\" data-label_1=\"AMSTERDAM\">Amsterdam</a>\n" +
        "<script>!function(d,s,id){var js,fjs=d.getElementsByTagName(s)[0];if(!d.getElementById(id)){js=d.createElement(s);js.id=id;" +
        "js.src='https://weatherwidget.io/js/widget.min.js';fjs.parentNode.insertBefore(js,fjs);}}(document,'script','weatherwidget-io-js');</script>";

    private static string Render(HtmlEmbedContent content, string variant = "contained") =>
        Renderer.RenderHtmlEmbed(new(content, variant, StarterKitConstants.DefaultThemeId,
            "umbfy-block umbfy-component umbfy-component--html-embed umbfy-component--variant-" + variant));

    private static HtmlEmbedContent Widget(string html = Weather, string size = "auto", string load = "click") =>
        new("Weather", html, "Weather forecast", HtmlEmbedLayout.Hosts(html), Size: size, Load: load);

    [Fact]
    public void SafeEmbed_AcceptsGoogleMapsEmbedCode()
    {
        const string maps = "<iframe src=\"https://www.google.com/maps/embed?pb=!1m18!1m12!1m3!1d2436.2!2d4.89!3d52.37\" " +
                            "width=\"600\" height=\"450\" style=\"border:0;\" allowfullscreen=\"\" loading=\"lazy\" " +
                            "referrerpolicy=\"no-referrer-when-downgrade\"></iframe>";
        EmbedSource source = UmbfyEmbedPolicy.Defaults.Evaluate(maps);
        Assert.True(source.Allowed, source.Rejection);
        Assert.Equal("www.google.com", source.Host);
        Assert.StartsWith("https://www.google.com/maps/embed?pb=", source.Url, StringComparison.Ordinal);
    }

    [Fact]
    public void Frame_IsSandboxedWithoutSameOrigin_AndCodeOnlyInsideSrcdoc()
    {
        string html = Render(Widget(load: "auto"));

        Assert.Contains("sandbox=\"" + HtmlEmbedLayout.Sandbox + "\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("allow-same-origin", HtmlEmbedLayout.Sandbox, StringComparison.Ordinal);
        Assert.DoesNotContain("allow-top-navigation", HtmlEmbedLayout.Sandbox, StringComparison.Ordinal);
        Assert.Contains("srcdoc=\"", html, StringComparison.Ordinal);
        // The editor's script never reaches the page as markup: only encoded inside the srcdoc attribute.
        Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;", html, StringComparison.Ordinal);
        Assert.Contains("weatherwidget.io", WebUtility.HtmlDecode(html), StringComparison.Ordinal);
    }

    [Fact]
    public void HostileCode_CannotBreakOutOfTheAttribute()
    {
        string html = Render(Widget("\"></iframe><script>alert(1)</script><img src=x onerror=alert(2)>", load: "auto"));
        Assert.DoesNotContain("<script>alert", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<img src=x", html, StringComparison.Ordinal);
        Assert.Equal(1, html.Split("<iframe", StringSplitOptions.None).Length - 1);
    }

    [Fact]
    public void Document_ReportsHeight_AndOpensLinksInNewTab()
    {
        string doc = HtmlEmbedLayout.Document("<p>Hi</p>");
        Assert.StartsWith("<!DOCTYPE html>", doc, StringComparison.Ordinal);
        Assert.Contains("<base target=\"_blank\">", doc, StringComparison.Ordinal);
        Assert.Contains(HtmlEmbedLayout.HeightMessage, doc, StringComparison.Ordinal);
        Assert.Contains("<p>Hi</p>", doc, StringComparison.Ordinal);
    }

    [Fact]
    public void ClickToLoad_IsDefault_AndNamesTheHosts()
    {
        string click = Render(Widget());
        Assert.Contains("data-umbfy-embed-load", click, StringComparison.Ordinal);
        Assert.Contains("<template data-umbfy-embed-template><iframe", click, StringComparison.Ordinal);
        Assert.Contains("forecast7.com, weatherwidget.io", click, StringComparison.Ordinal);

        string auto = Render(Widget(load: "auto"));
        Assert.DoesNotContain("data-umbfy-embed-load", auto, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-html-embed", auto, StringComparison.Ordinal);
    }

    [Fact]
    public void Sizes_FitContentByDefault_OrAShape()
    {
        Assert.Equal("auto", HtmlEmbedLayout.Size(null));
        Assert.Equal("auto", HtmlEmbedLayout.Size("Fit content"));
        Assert.Equal("16-9", HtmlEmbedLayout.Size("16:9"));
        Assert.Equal("auto", HtmlEmbedLayout.Size("bogus"));

        Assert.Contains("umbfy-embed-frame--auto\">", Render(Widget()), StringComparison.Ordinal);
        Assert.Contains("aspect-ratio: 16 / 9", Render(Widget(size: "16-9")), StringComparison.Ordinal);
    }

    [Fact]
    public void Hosts_AreReadFromSourcesAndLinks()
    {
        Assert.Equal(["forecast7.com", "weatherwidget.io"], HtmlEmbedLayout.Hosts(Weather));
        Assert.Empty(HtmlEmbedLayout.Hosts("<div id=\"x\"></div><script>document.title='x'</script>"));
        Assert.Contains("an embedded widget", Render(Widget("<div>local</div>")), StringComparison.Ordinal);
    }

    [Fact]
    public void Blocked_ShowsWhyInPreview_AndNothingLive()
    {
        HtmlEmbedContent off = new("Weather", null, "Weather", [], Blocked: "HTML Embed is turned off.");
        Assert.Equal(string.Empty, Render(off));
        Assert.Contains("HTML Embed not shown: HTML Embed is turned off.", Render(off with { Preview = true }), StringComparison.Ordinal);
        Assert.Equal(string.Empty, Render(new HtmlEmbedContent("Empty", "  ", "x", [])));
    }

    [Fact]
    public void EditGuard_FindsCode_InBlockGridValues_AndNestedJson()
    {
        string key = ComponentSchemaAliases.HtmlEmbedContentKey.ToString("D");
        string grid = new JsonObject
        {
            ["contentData"] = new JsonArray
            {
                new JsonObject
                {
                    ["contentTypeKey"] = key,
                    ["values"] = new JsonArray { new JsonObject { ["alias"] = "html", ["value"] = "  <script>a()</script> " } },
                },
                new JsonObject
                {
                    ["contentTypeKey"] = ComponentSchemaAliases.TextSectionContentKey.ToString("D"),
                    // A nested block editor stored as a JSON string inside another block.
                    ["values"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["alias"] = "inner",
                            ["value"] = new JsonObject { ["contentData"] = new JsonArray { new JsonObject { ["contentTypeKey"] = key, ["html"] = "<b>nested</b>" } } }.ToJsonString(),
                        },
                    },
                },
            },
        }.ToJsonString();

        HashSet<string> found = [];
        HtmlEmbedEditGuard.CollectFromValue(grid, found);
        Assert.Equal(["<script>a()</script>", "<b>nested</b>"], found.OrderByDescending(s => s.Length).ToArray());

        HashSet<string> none = [];
        HtmlEmbedEditGuard.CollectFromValue("{\"contentData\":[]}", none);
        HtmlEmbedEditGuard.CollectFromValue("not json " + key, none);
        Assert.Empty(none);
    }

    [Fact]
    public void Schema_Licensing_Kits_FollowTheComponentConventions()
    {
        Type installer = typeof(StarterKitComponentSchemaInstaller);
        T Field<T>(string name) => (T)installer.GetField(name, BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;

        Assert.Contains(ComponentSchemaAliases.HtmlEmbedContentKey, Field<Guid[]>("HeadingCompositionTargets"));
        Assert.Contains(ComponentSchemaAliases.HtmlEmbedContentKey, Field<Guid[]>("HeadingEditorElements"));
        Assert.Contains(ComponentSchemaAliases.HtmlEmbedSettingsKey, Field<Guid[]>("ChromeCompositionTargets"));
        (Guid Element, string[] ContentOrder) tab = Assert.Single(
            Field<(Guid Element, string[] ContentOrder)[]>("ContentTabLayouts"),
            t => t.Element == ComponentSchemaAliases.HtmlEmbedContentKey);
        Assert.Equal("heading", tab.ContentOrder[0]);
        Assert.Contains(StarterKitComponentSchemaInstaller.ComponentSettings, c => c.ComponentId == StarterKitConstants.HtmlEmbedComponentId);

        Assert.Contains(UmbfyFeatureCatalog.All, f => f.Key == StarterKitConstants.HtmlEmbedComponentId);
        Assert.Equal(ComponentSchemaAliases.HtmlEmbedContent, BlueprintValueConverter.BlockTypes["html"]);
        Assert.Equal(ComponentSchemaAliases.HtmlEmbedContent, BlueprintValueConverter.BlockTypes["htmlEmbed"]);
        Assert.Contains(HtmlEmbedComponent.Instance, MarketingComponentRegistration.All);
        Assert.Equal("auto|Fit content,", StarterKitComponentSchemaInstaller.HtmlEmbedSizeItems[..17]);
    }
}
