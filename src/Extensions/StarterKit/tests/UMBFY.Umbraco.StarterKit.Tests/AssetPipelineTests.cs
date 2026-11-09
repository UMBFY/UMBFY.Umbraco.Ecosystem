using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.AssetPipeline.Compilation;
using UMBFY.Umbraco.StarterKit.AssetPipeline.Storage;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class AssetPipelineTests
{
    private static (ThemeRegistry Registry, ThemeConfigurationValidator Validator, ThemeInheritanceResolver Inheritance) CreateStack()
    {
        DesignTokenValidator tokenValidator = new();
        ThemeConfigurationValidator validator = new(tokenValidator);
        ThemeRegistry registry = new(validator);
        ThemeInheritanceResolver inheritance = new(registry, validator);
        return (registry, validator, inheritance);
    }

    private static EffectiveTheme NeutralEffective()
    {
        (ThemeRegistry registry, _, ThemeInheritanceResolver inheritance) = CreateStack();
        registry.Register(NeutralTestTheme.Create());
        return inheritance.ResolveEffective(StarterKitConstants.DefaultThemeId);
    }

    private static (ThemeCssCompiler Compiler, CssOptimizer Optimizer, AssetPipelineDiagnostics Diagnostics) CreateCompiler()
    {
        AssetPipelineDiagnostics diagnostics = new();
        CssOptimizer optimizer = new();
        ThemeCssCompiler compiler = new(new CssVariableGenerator(), optimizer, diagnostics);
        return (compiler, optimizer, diagnostics);
    }

    [Fact]
    public void Compiler_IsDeterministic_AndIncludesButtonPresets()
    {
        (ThemeCssCompiler compiler, _, _) = CreateCompiler();
        EffectiveTheme effective = NeutralEffective();

        CssCompilationResult a = compiler.Compile(effective);
        CssCompilationResult b = compiler.Compile(effective);

        Assert.Equal(a.ContentHash, b.ContentHash);
        Assert.Equal(a.MinifiedCss, b.MinifiedCss);
        Assert.Contains("umbfy-btn--primary", a.Css, StringComparison.Ordinal);
        Assert.Contains("[data-umbfy-theme=\"umbfy.theme.neutral\"]", a.Css, StringComparison.Ordinal);
        Assert.Contains("prefers-reduced-motion", a.Css, StringComparison.Ordinal);
        Assert.Equal(ThemeCssCompiler.CompilerVersion, a.CompilerVersion);
    }

    [Fact]
    public void Compiler_ComponentContracts_UsePaddingBlock_AndHeroSpace20()
    {
        (ThemeCssCompiler compiler, _, _) = CreateCompiler();
        EffectiveTheme effective = NeutralEffective();
        CssCompilationResult withContracts = compiler.Compile(effective);
        CssCompilationResult tokensOnly = compiler.Compile(
            effective,
            new ThemeCssCompileOptions(IncludeComponentContracts: false));

        Assert.Contains("padding-block: var(--umbfy-space-20", withContracts.Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-component--hero {", withContracts.Css, StringComparison.Ordinal);
        // Shorthand padding would reset inline axes and fight umbfy-site.css.
        Assert.DoesNotContain(
            ".umbfy-component--hero {\n  background: var(--umbfy-color-surface-secondary);\n  color: var(--umbfy-color-foreground);\n  padding: var(--",
            withContracts.Css,
            StringComparison.Ordinal);
        Assert.DoesNotContain(".umbfy-component--hero {", tokensOnly.Css, StringComparison.Ordinal);
    }

    [Fact]
    public void Optimizer_PreservesCustomProperties_AndCalc()
    {
        CssOptimizer optimizer = new();
        string input = """
            :root {
              /* ordinary comment */
              --umbfy-color-primary: #2563eb;
              --umbfy-space-4: calc(1rem + 2px);
            }
            """;

        string minified = optimizer.Minify(input);
        Assert.DoesNotContain("ordinary comment", minified, StringComparison.Ordinal);
        Assert.Contains("--umbfy-color-primary:#2563eb", minified, StringComparison.Ordinal);
        // Whitespace around "+" inside calc() is required by CSS; "calc(1rem+2px)" is invalid.
        Assert.Contains("calc(1rem + 2px)", minified, StringComparison.Ordinal);
    }

    [Fact]
    public void ContentHash_DerivesFromFinalBytes()
    {
        string css = ".umbfy-btn{color:red}";
        string hash = CssContentHasher.ComputeSha256Hex(css);
        Assert.Equal(64, hash.Length);
        Assert.StartsWith("umbfy-theme.", CssContentHasher.ToFileName(hash), StringComparison.Ordinal);
        Assert.StartsWith("sha256-", CssContentHasher.ToIntegrity(hash), StringComparison.Ordinal);
    }

    [Fact]
    public void AssetPathValidation_RejectsTraversal()
    {
        Assert.Throws<InvalidOperationException>(() => AssetPathValidation.NormalizeRelativePath("../secrets.css"));
        Assert.Throws<InvalidOperationException>(() => AssetPathValidation.NormalizeRelativePath("themes/evil.exe"));
        Assert.Equal("themes/umbfy-theme.abc.css", AssetPathValidation.ThemeCssRelativePath("umbfy-theme.abc.css"));
    }

    [Fact]
    public async Task LocalStorage_AtomicWrite_Idempotent_AndRejectsMutation()
    {
        string root = Path.Combine(Path.GetTempPath(), "umbfy-sk04-" + Guid.NewGuid().ToString("N"));
        try
        {
            LocalFileAssetStorageProvider storage = new(root);
            string path = AssetPathValidation.ThemeCssRelativePath("umbfy-theme.deadbeefdeadbeef.css");
            byte[] payload = Encoding.UTF8.GetBytes("body{color:red}");
            await using MemoryStream first = new(payload);
            await storage.WriteAsync(path, first);

            Assert.True(await storage.ExistsAsync(path));
            await using MemoryStream again = new(payload);
            await storage.WriteAsync(path, again); // identical → idempotent

            await using MemoryStream different = new(Encoding.UTF8.GetBytes("body{color:blue}"));
            await Assert.ThrowsAsync<InvalidOperationException>(() => storage.WriteAsync(path, different));

            Assert.True(await storage.VerifyIntegrityAsync(path, CssContentHasher.ComputeSha256Hex(payload)));
            Assert.False(await storage.ExistsAsync(AssetPathValidation.ThemeCssRelativePath("umbfy-theme.missingmissing.css")));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void CdnUrlResolution_RejectsUnsafeBase()
    {
        AssetPipelineOptionsAccessor bad = new(Options.Create(new StarterKitOptions
        {
            AssetPublicBaseUrl = "javascript:alert(1)",
        }));
        Assert.Throws<InvalidOperationException>(() =>
            bad.ResolvePublicUrl("themes/umbfy-theme.aaaaaaaaaaaaaaaa.css"));

        AssetPipelineOptionsAccessor good = new(Options.Create(new StarterKitOptions
        {
            AssetPublicBaseUrl = "https://cdn.example.com/",
        }));
        string url = good.ResolvePublicUrl("themes/umbfy-theme.aaaaaaaaaaaaaaaa.css");
        Assert.StartsWith("https://cdn.example.com/", url, StringComparison.Ordinal);
        Assert.Contains("umbfy-theme.aaaaaaaaaaaaaaaa.css", url, StringComparison.Ordinal);
    }

    [Fact]
    public void Benchmark_CompilationSizeAndDeterminism()
    {
        (ThemeCssCompiler compiler, _, AssetPipelineDiagnostics diagnostics) = CreateCompiler();
        EffectiveTheme effective = NeutralEffective();

        Stopwatch sw = Stopwatch.StartNew();
        CssCompilationResult first = compiler.Compile(effective);
        sw.Stop();
        long firstMs = sw.ElapsedMilliseconds;

        sw.Restart();
        CssCompilationResult second = compiler.Compile(effective);
        sw.Stop();

        Assert.Equal(first.ContentHash, second.ContentHash);
        Assert.True(first.ByteLength > 500, $"Expected meaningful CSS size, got {first.ByteLength}");
        Assert.True(firstMs < 5000, $"Cold compile too slow: {firstMs}ms");
        AssetPipelineDiagnosticsSnapshot snap = diagnostics.Snapshot();
        Assert.True(snap.Compilations >= 2);
        Assert.Equal(first.ByteLength, snap.LastCssBytes);
    }

    [Fact]
    public void OptionsValidator_RejectsCredentialedCdnUrl()
    {
        StarterKitOptionsValidator validator = new();
        ValidateOptionsResult result = validator.Validate(
            StarterKitOptions.SectionName,
            new StarterKitOptions { AssetPublicBaseUrl = "https://user:pass@cdn.example.com" });
        Assert.False(result.Succeeded);
    }

    [Fact]
    public void ExistingCssGenerator_RemainsCompatible()
    {
        ICssGenerator generator = new CssVariableGenerator();
        string css = generator.GenerateFromDesignTokens(DesignPresets.NeutralLight());
        Assert.Contains("--umbfy-color-primary:", css, StringComparison.Ordinal);
        Assert.Contains(":root", css, StringComparison.Ordinal);
    }
}
