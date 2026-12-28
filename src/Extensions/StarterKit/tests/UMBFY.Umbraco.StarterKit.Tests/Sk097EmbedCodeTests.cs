using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.97: Safe Embed (approved hosts, sandboxed, click to load) and Code Block (escaped, never run).</summary>
public sealed class Sk097EmbedCodeTests
{
    private static readonly MarketingMarkupRenderer Renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());
    private static readonly UmbfyEmbedPolicy Policy = UmbfyEmbedPolicy.Defaults;

    private static string Embed(EmbedContent content, string variant = "contained") =>
        Renderer.RenderEmbed(new(content, variant, StarterKitConstants.DefaultThemeId, "umbfy-block umbfy-component umbfy-component--embed umbfy-component--variant-" + variant));

    private static string Code(CodeContent content, string variant = "dark") =>
        Renderer.RenderCode(new(content, variant, StarterKitConstants.DefaultThemeId, "umbfy-block umbfy-component umbfy-component--code umbfy-component--variant-" + variant));

    private static EmbedContent Booking(string input = "https://calendly.com/harbor/intake", string load = "click", string size = "medium") =>
        new("Book an intake", Policy.Evaluate(input), "Booking calendar", Size: size, Load: load);

    [Theory]
    [InlineData("https://calendly.com/harbor/intake", "calendly.com")]
    [InlineData("https://harbor.typeform.com/to/abc123", "harbor.typeform.com")]
    [InlineData("https://docs.google.com/forms/d/e/1FAIpQ/viewform?embedded=true", "docs.google.com")]
    [InlineData("https://player.vimeo.com/video/76979871", "player.vimeo.com")]
    [InlineData("HTTPS://Calendly.com/x", "calendly.com")]
    public void ApprovedHttpsAddresses_AreAllowed(string input, string host)
    {
        EmbedSource source = Policy.Evaluate(input);
        Assert.True(source.Allowed, source.Rejection);
        Assert.Equal(host, source.Host);
    }

    [Theory]
    [InlineData(null, "No address")]
    [InlineData("   ", "No address")]
    [InlineData("http://calendly.com/x", "Only https")]
    [InlineData("javascript:alert(1)", "Only https")]
    [InlineData("data:text/html,<script>alert(1)</script>", "No address")]
    [InlineData("https://user:pass@calendly.com/x", "user name or password")]
    [InlineData("https://evil.example/x", "evil.example is not an approved embed host")]
    [InlineData("https://calendly.com.evil.example/x", "is not an approved embed host")]
    [InlineData("https://typeform.com/x", "is not an approved embed host")]
    [InlineData("calendly.com/x", "not a valid web address")]
    [InlineData("<script>alert(1)</script>", "No address")]
    public void EverythingElse_IsRejectedWithAReason(string? input, string reason)
    {
        EmbedSource source = Policy.Evaluate(input);
        Assert.False(source.Allowed);
        Assert.Contains(reason, source.Rejection, StringComparison.Ordinal);
    }

    [Fact]
    public void EmbedCode_KeepsOnlyTheIframeAddress()
    {
        const string snippet = "<!-- Calendly --><div class=\"x\"></div><iframe width=\"100%\" height=\"600\" onload=\"steal()\" src=\"https://calendly.com/harbor/intake?hide_gdpr_banner=1&amp;month=2026-11\" frameborder=\"0\"></iframe><script src=\"https://assets.calendly.com/widget.js\"></script>";
        EmbedSource source = Policy.Evaluate(snippet);
        Assert.Equal("https://calendly.com/harbor/intake?hide_gdpr_banner=1&month=2026-11", source.Url);

        Assert.False(Policy.Evaluate("<script src=\"https://calendly.com/x.js\"></script>").Allowed);
        Assert.False(Policy.Evaluate("<iframe src='https://evil.example/'></iframe>").Allowed);
    }

    [Fact]
    public void Options_AddHosts_AndCanReplaceTheDefaults()
    {
        StarterKitOptions options = new();
        options.Embed.AllowedHosts.Add("widgets.example.com");
        options.Embed.AllowedHosts.Add("*.partner.test");
        UmbfyEmbedPolicy policy = new(Options.Create(options));
        Assert.True(policy.Evaluate("https://widgets.example.com/w").Allowed);
        Assert.True(policy.Evaluate("https://a.b.partner.test/w").Allowed);
        Assert.False(policy.Evaluate("https://partner.test/w").Allowed);
        Assert.True(policy.Evaluate("https://calendly.com/x").Allowed);

        options.Embed.IncludeDefaultHosts = false;
        Assert.False(policy.Evaluate("https://calendly.com/x").Allowed);
        Assert.True(policy.Evaluate("https://widgets.example.com/w").Allowed);
    }

    [Fact]
    public void ClickToLoad_KeepsTheSandboxedFrameInATemplate()
    {
        string html = Embed(Booking());
        string outside = Regex.Replace(html, "<template data-umbfy-embed-template>.*?</template>", string.Empty);
        Assert.DoesNotContain("<iframe", outside, StringComparison.Ordinal);
        Assert.Contains("<template data-umbfy-embed-template><iframe class=\"umbfy-embed-frame__frame\" src=\"https://calendly.com/harbor/intake\" title=\"Booking calendar\" loading=\"lazy\"", html, StringComparison.Ordinal);
        Assert.Contains("sandbox=\"allow-scripts allow-same-origin allow-forms allow-popups allow-popups-to-escape-sandbox allow-presentation\"", html, StringComparison.Ordinal);
        Assert.Contains("allow=\"fullscreen; encrypted-media; picture-in-picture\"", html, StringComparison.Ordinal);
        Assert.Contains("This content loads from calendly.com when you choose to show it.", html, StringComparison.Ordinal);
        Assert.Contains("<a class=\"umbfy-embed__open\" href=\"https://calendly.com/harbor/intake\" target=\"_blank\" rel=\"noopener noreferrer\">Open in a new tab</a>", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-embed-frame umbfy-embed-frame--medium", html, StringComparison.Ordinal);
    }

    [Fact]
    public void LoadAutomatically_AndRatios()
    {
        string html = Embed(Booking(load: "auto", size: "4-3"));
        Assert.DoesNotContain("data-umbfy-embed>", html, StringComparison.Ordinal);
        Assert.Contains("style=\"aspect-ratio: 4 / 3\"", html, StringComparison.Ordinal);
        Assert.Contains("<iframe class=\"umbfy-embed-frame__frame\" src=\"https://calendly.com/harbor/intake\"", html, StringComparison.Ordinal);
        Assert.Equal("16-9", EmbedLayout.Size("16:9"));
        Assert.Equal("16-9", EmbedLayout.Size("nonsense"));
        Assert.Equal("tall", EmbedLayout.Size("Tall"));
    }

    [Fact]
    public void RejectedHost_IsInvisibleToVisitors_AndExplainedInPreview()
    {
        EmbedContent blocked = Booking("https://evil.example/x");
        Assert.Equal(string.Empty, Embed(blocked));
        string preview = Embed(blocked with { Preview = true });
        Assert.Contains("umbfy-embed__blocked", preview, StringComparison.Ordinal);
        Assert.Contains("evil.example is not an approved embed host", preview, StringComparison.Ordinal);
        Assert.DoesNotContain("<iframe", preview, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("contained")]
    [InlineData("wide")]
    [InlineData("split")]
    public void EmbedStyles_AreWellFormed(string variant)
    {
        string html = Embed(Booking(), variant);
        Assert.Equal(Regex.Matches(html, "<div[ >]").Count, Regex.Matches(html, "</div>").Count);
        Assert.Contains("umbfy-embed-block--" + variant, html, StringComparison.Ordinal);
        Assert.Equal(variant == "split", html.Contains("umbfy-embed-block__split", StringComparison.Ordinal));
        Assert.Equal(variant, EmbedLayout.Normalize(EmbedComponent.Instance.SupportedVariants.Single(v => v.Id == variant).Name));
    }

    [Fact]
    public void Code_IsEscapedLineByLine_AndNeverExecutable()
    {
        string html = Code(new CodeContent(
            "Install",
            CodeLayout.Lines("\r\n\r\n<script>alert('x')</script>\r\n  if (a < b && c > d) { }\r\n\r\n"),
            "html",
            FileName: "index.html",
            LineNumbers: true));
        Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"umbfy-code__line\">&lt;script&gt;alert(&#39;x&#39;)&lt;/script&gt;</span>\n<span class=\"umbfy-code__line\">  if (a &lt; b &amp;&amp; c &gt; d) { }</span></code></pre>", html, StringComparison.Ordinal);
        Assert.Contains("<figure class=\"umbfy-code umbfy-code--dark umbfy-code--numbers\">", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"umbfy-code__file\">index.html</span><span class=\"umbfy-code__language\">HTML</span>", html, StringComparison.Ordinal);
        Assert.Contains("<pre class=\"umbfy-code__pre\" role=\"group\" tabindex=\"0\" aria-label=\"index.html (HTML)\"><code class=\"language-html\">", html, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-copy data-umbfy-copied=\"Copied\"", html, StringComparison.Ordinal);
        Assert.Contains("role=\"status\" data-umbfy-copy-status", html, StringComparison.Ordinal);
    }

    [Fact]
    public void CodeLines_KeepIndentation_TrimOuterBlanks_AndCapTheLength()
    {
        Assert.Equal(["def f():", "    return 1"], CodeLayout.Lines("\n\ndef f():   \n    return 1\n\n"));
        Assert.Empty(CodeLayout.Lines("  \n "));
        Assert.Equal(CodeLayout.MaxLength, CodeLayout.Lines(new string('x', 30000))[0].Length);
        Assert.Equal("csharp", CodeLayout.Language("C#"));
        Assert.Equal("javascript", CodeLayout.Language("js"));
        Assert.Equal("plain", CodeLayout.Language("<script>"));
        Assert.Equal("C#", CodeLayout.LanguageName("csharp"));
    }

    [Theory]
    [InlineData("dark")]
    [InlineData("light")]
    [InlineData("split")]
    public void CodeStyles_AreWellFormed(string variant)
    {
        string html = Code(new CodeContent("Example", ["var x = 1;"], "javascript", Wrap: true), variant);
        Assert.Equal(Regex.Matches(html, "<div[ >]").Count, Regex.Matches(html, "</div>").Count);
        Assert.Contains("umbfy-code--" + (variant == "split" ? "dark" : variant) + " umbfy-code--wrap", html, StringComparison.Ordinal);
        Assert.Equal(variant, CodeLayout.Normalize(CodeBlockComponent.Instance.SupportedVariants.Single(v => v.Id == variant).Name));
        Assert.Equal(string.Empty, Regex.Match(Code(new CodeContent("Empty", []), variant), "<figure").Value);
    }

    [Fact]
    public void Texts_AreTranslatable()
    {
        Assert.Equal("Copy", FormTexts.Default[FormTexts.CodeCopy]);
        Assert.Equal("Show content", FormTexts.Default[FormTexts.EmbedShow]);
        string html = Code(new CodeContent("x", ["a"], Texts: new CodeTexts("Kopieer", "Gekopieerd")));
        Assert.Contains(">Kopieer</span>", html, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-copied=\"Gekopieerd\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Stylesheet_Scripts_Picker_AndSchema_CoverBothBlocks()
    {
        string css = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css");
        foreach (string rule in new[] { ".umbfy-embed-frame {", ".umbfy-embed-frame--tall", ".umbfy-embed__blocked", ".umbfy-code {", ".umbfy-code--light", ".umbfy-code--numbers .umbfy-code__line::before", "html:not(.umbfy-js) .umbfy-code__copy { display: none; }", ".umbfy-code--wrap .umbfy-code__pre code" })
        {
            Assert.Contains(rule, css, StringComparison.Ordinal);
        }

        string js = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-code.js");
        Assert.Contains("navigator.clipboard.writeText(text)", js, StringComparison.Ordinal);
        Assert.Contains("code.textContent", js, StringComparison.Ordinal);
        Assert.Contains("umbfy-code.js", (Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/SiteBuilder/UmbfyHtmlHelperExtensions.cs") + Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-enhance.js")), StringComparison.Ordinal);
        Assert.Contains("App_Plugins/UMBFY.StarterKit/umbfy-code.js", Read("tests/StarterKit/CleanHost/Fixtures/expected-installed.json"), StringComparison.Ordinal);

        string variants = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/src/shared/variants.ts");
        Assert.Contains("\"umbfy.component.embed\":", variants, StringComparison.Ordinal);
        Assert.Contains("\"umbfy.component.code\":", variants, StringComparison.Ordinal);

        Assert.Contains(StarterKitComponentSchemaInstaller.ComponentSettings, c => c.ComponentId == StarterKitConstants.EmbedComponentId);
        Assert.Contains(StarterKitComponentSchemaInstaller.ComponentSettings, c => c.ComponentId == StarterKitConstants.CodeComponentId);
        Assert.Equal(StarterKitComponentSchemaInstaller.EmbedSizeItems.Split(',').Select(i => i.Split('|')[0]), EmbedLayout.Sizes);
        Assert.Equal(StarterKitComponentSchemaInstaller.EmbedLoadItems.Split(',').Select(i => i.Split('|')[0]), EmbedLayout.Loads);
        string grid = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Components/Schema/BlockGridLayout.cs");
        Assert.Contains("WithHeading(\"Safe Embed\"), SiteBuilderAliases.GroupMediaKey", grid, StringComparison.Ordinal);
        Assert.Contains("WithHeading(\"Code Block\"), SiteBuilderAliases.GroupContentKey", grid, StringComparison.Ordinal);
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
