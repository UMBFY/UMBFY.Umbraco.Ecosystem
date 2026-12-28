using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.AssetPipeline.Compilation;
using UMBFY.Umbraco.StarterKit.AssetPipeline.Storage;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Themes;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.68 theme engine fixes: Custom CSS / JS that works as written, SRI on theme files.</summary>
public sealed class Sk068ThemeEngineTests
{
    private const string Script = "document.querySelectorAll('a').forEach(a => { if (a.href.length > 0) a.dataset.x = '1'; });";

    [Fact]
    public void CustomCss_KeepsTheChildCombinator()
    {
        Assert.Equal(".nav > a { color: red; }", ThemeCustomCss.Sanitize(".nav > a { color: red; }"));
        Assert.Null(ThemeCustomCss.Sanitize(".a { color: red; }</style><script>x</script>"));
        Assert.Equal(".a { color: red; }", ThemeCustomCss.Sanitize(".a { color: red; }<"));
    }

    [Theory]
    [InlineData("input[value^=a] { background: url(https://evil.test/a) }")]
    [InlineData(".x { background: url('//evil.test/a.png') }")]
    [InlineData(".x { background: url(\"http://evil.test/a.png\") }")]
    [InlineData(".x { background-image: url( data:image/svg+xml,abc) }")]
    public void CustomCss_RejectsRemoteAndSchemeUrls(string css) => Assert.Null(ThemeCustomCss.Sanitize(css));

    [Fact]
    public void CustomCss_AllowsSiteRelativeUrls() =>
        Assert.NotNull(ThemeCustomCss.Sanitize(".hero { background-image: url(/media/abc/hero.jpg) }"));

    [Fact]
    public void CustomJs_KeepsOrdinaryOperators()
    {
        ThemeRecipe recipe = new ThemeRecipe { CustomJs = Script }.Normalize();
        Assert.Equal(Script, recipe.CustomJs);
    }

    [Fact]
    public async Task ThemeScripts_ArePublishedOnlyWhenTheServerAllowsThem()
    {
        UmbfyThemeAssetSet off = await BuildAsync(allowScripts: false);
        Assert.Null(off.ScriptHref);
        Assert.StartsWith("sha256-", off.StylesheetIntegrity, StringComparison.Ordinal);

        UmbfyThemeAssetSet on = await BuildAsync(allowScripts: true);
        Assert.NotNull(on.ScriptHref);
        Assert.Matches(@"^/assets/umbfy/themes/umbfy-theme\.[0-9a-f]{16}\.js$", on.ScriptHref);
        Assert.StartsWith("sha256-", on.ScriptIntegrity, StringComparison.Ordinal);
        Assert.Equal(off.StylesheetHref, on.StylesheetHref);
    }

    [Fact]
    public void ThemeScriptPath_IsAllowedButOnlyUnderThemes()
    {
        Assert.Equal("themes/umbfy-theme.0123456789abcdef.js", AssetPathValidation.ThemeScriptRelativePath("umbfy-theme.0123456789abcdef.js"));
        Assert.Throws<InvalidOperationException>(() => AssetPathValidation.NormalizeRelativePath("other/x.js"));
        Assert.Equal("umbfy-theme.0123456789abcdef.js", CssContentHasher.ToScriptFileName("0123456789abcdef" + new string('a', 48)));
    }

    private static async Task<UmbfyThemeAssetSet> BuildAsync(bool allowScripts)
    {
        string root = Path.Combine(Path.GetTempPath(), "umbfy-sk068-" + Guid.NewGuid().ToString("N"));
        try
        {
            AssetPipelineDiagnostics diagnostics = new();
            UmbfyThemeAssets assets = new(
                new ThemeCssCompiler(new CssVariableGenerator(), new CssOptimizer(), diagnostics),
                new LocalFileAssetStorageProvider(root, diagnostics),
                new AssetPipelineOptionsAccessor(Options.Create(new StarterKitOptions { AllowThemeScripts = allowScripts })),
                new MemoryCache(new MemoryCacheOptions()),
                new NoHttp(),
                NullLogger<UmbfyThemeAssets>.Instance);
            UmbfyThemeAssetSet set = await assets.ForRecipeAsync(
                new ThemeRecipe { CustomJs = Script }.Normalize(),
                Guid.Parse("68686868-6868-6868-6868-686868686868"),
                "Sk068",
                CancellationToken.None);
            if (set.ScriptHref is { } href)
            {
                Assert.Equal(Script, await File.ReadAllTextAsync(Path.Combine(root, "themes", href[(href.LastIndexOf('/') + 1)..])));
            }

            return set;
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private sealed class NoHttp : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => throw new InvalidOperationException("No HTTP in tests.");
    }
}
