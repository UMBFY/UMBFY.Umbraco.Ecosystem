using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.AssetPipeline.Compilation;
using UMBFY.Umbraco.StarterKit.AssetPipeline.Storage;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Persistence;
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
    public async Task Publisher_PrepareActivate_Resolve_AndRollback()
    {
        string root = Path.Combine(Path.GetTempPath(), "umbfy-sk04-pub-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            AssetPipelineDiagnostics diagnostics = new();
            LocalFileAssetStorageProvider storage = new(root, diagnostics);
            ThemeAssetManifestService manifests = new(storage);
            (ThemeRegistry registry, _, ThemeInheritanceResolver inheritance) = CreateStack();
            registry.Register(NeutralTestTheme.Create());
            InMemoryThemeStore store = new();
            ThemeEffectiveCache cache = new(new MemoryCache(new MemoryCacheOptions()));
            ThemeCacheInvalidator invalidator = new(cache);

            AssetInvalidationCoordinator invalidation = new(
                invalidator,
                manifests,
                new ServiceCollection().BuildServiceProvider(),
                diagnostics,
                NullLogger<AssetInvalidationCoordinator>.Instance);

            AssetPipelineOptionsAccessor options = new(Options.Create(new StarterKitOptions()));
            ThemeCssCompiler compiler = new(new CssVariableGenerator(), new CssOptimizer(), diagnostics);
            ThemeAssetPublisher publisher = new(
                compiler,
                storage,
                manifests,
                invalidation,
                options,
                diagnostics,
                NullLogger<ThemeAssetPublisher>.Instance);

            EffectiveTheme effective = inheritance.ResolveEffective(StarterKitConstants.DefaultThemeId);
            Guid revision1 = Guid.Parse("11111111-1111-1111-1111-111111111111");
            ThemeAssetPublicationResult pub1 = await publisher.PublishForRevisionAsync(
                ThemeConstants.DefaultSiteScopeId,
                effective,
                revision1);

            Assert.False(string.IsNullOrWhiteSpace(pub1.Reference.PublicUrl));
            Assert.StartsWith("/assets/umbfy/themes/", pub1.Reference.PublicUrl, StringComparison.Ordinal);
            Assert.True(await storage.ExistsAsync(pub1.Reference.RelativePath));

            ThemeAssetResolver resolver = new(manifests, store, options, diagnostics);
            ThemeStylesheetReference? resolved = await resolver.ResolvePublishedAsync(ThemeConstants.DefaultSiteScopeId);
            Assert.NotNull(resolved);
            Assert.Equal(pub1.Reference.ContentHash, resolved!.ContentHash);

            // Second publish with mutated color → new hash, old asset retained
            ThemeConfiguration mutated = ThemeConfiguration.CreateNeutral() with
            {
                ThemeId = "umbfy.theme.mut",
                Tokens = DesignTokens.CreateNeutralDefaults() with
                {
                    Colors = ColorPalette.NeutralDefaults with { Accent = "#112233" },
                },
            };
            ThemeMetadata childMeta = new("umbfy.theme.mut", "Mut", "1.0.0", StarterKitConstants.DefaultThemeId, "m");
            ThemeDefinition child = new(childMeta, mutated);
            registry.UpsertManaged(child);
            EffectiveTheme effective2 = inheritance.ResolveEffective("umbfy.theme.mut");
            Guid revision2 = Guid.Parse("22222222-2222-2222-2222-222222222222");
            ThemeAssetPublicationResult pub2 = await publisher.PublishForRevisionAsync(
                ThemeConstants.DefaultSiteScopeId,
                effective2,
                revision2);
            Assert.NotEqual(pub1.Reference.ContentHash, pub2.Reference.ContentHash);
            Assert.True(await storage.ExistsAsync(pub1.Reference.RelativePath));
            Assert.True(await storage.ExistsAsync(pub2.Reference.RelativePath));

            ThemeAssetRecoveryService recovery = new(
                publisher,
                manifests,
                storage,
                invalidation,
                diagnostics,
                NullLogger<ThemeAssetRecoveryService>.Instance);
            ThemeAssetPublicationResult rolled = await recovery.RollbackAssetsAsync(
                ThemeConstants.DefaultSiteScopeId,
                effective,
                revision1);
            Assert.Equal(pub1.Reference.ContentHash, rolled.Reference.ContentHash);

            ThemeStylesheetReference? afterRollback = await resolver.ResolvePublishedAsync(ThemeConstants.DefaultSiteScopeId);
            Assert.Equal(revision1, afterRollback!.RevisionId);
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
    public async Task Preview_RequiresAuthorization_AndDoesNotActivatePublic()
    {
        string root = Path.Combine(Path.GetTempPath(), "umbfy-sk04-prev-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            AssetPipelineDiagnostics diagnostics = new();
            LocalFileAssetStorageProvider storage = new(root, diagnostics);
            ThemeAssetManifestService manifests = new(storage);
            (ThemeRegistry registry, _, ThemeInheritanceResolver inheritance) = CreateStack();
            registry.Register(NeutralTestTheme.Create());
            InMemoryThemeStore store = new();
            ThemeEffectiveCache cache = new(new MemoryCache(new MemoryCacheOptions()));
            ThemeCacheInvalidator invalidator = new(cache);
            AssetInvalidationCoordinator invalidation = new(
                invalidator,
                manifests,
                new ServiceCollection().BuildServiceProvider(),
                diagnostics,
                NullLogger<AssetInvalidationCoordinator>.Instance);
            AssetPipelineOptionsAccessor options = new(Options.Create(new StarterKitOptions()));
            ThemeAssetPublisher publisher = new(
                new ThemeCssCompiler(new CssVariableGenerator(), new CssOptimizer(), diagnostics),
                storage,
                manifests,
                invalidation,
                options,
                diagnostics,
                NullLogger<ThemeAssetPublisher>.Instance);

            ThemeMetadata meta = new("umbfy.theme.prev", "Prev", "1.0.0", StarterKitConstants.DefaultThemeId, "p");
            ThemeRecord created = await store.UpsertThemeAsync(meta, null);
            ThemeRevision draft = await store.SaveDraftAsync(
                meta.Id,
                ThemeConfiguration.CreateNeutral() with { ThemeId = meta.Id },
                "d",
                "u",
                created.RowVersion);

            ThemePreviewCssService denied = new(
                store,
                registry,
                inheritance,
                publisher,
                new DenyThemeMutationGate(),
                options);
            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => denied.CreatePreviewAsync(meta.Id, draft.RevisionId));

            ThemePreviewCssService allowed = new(
                store,
                registry,
                inheritance,
                publisher,
                new PermissiveThemeMutationGate(),
                options);
            ThemeStylesheetReference preview = await allowed.CreatePreviewAsync(meta.Id, draft.RevisionId);
            Assert.True(preview.IsPreview);
            Assert.Contains("/assets/umbfy/previews/", preview.PublicUrl, StringComparison.Ordinal);

            ThemeAssetManifest? active = await manifests.GetActiveAsync(ThemeConstants.DefaultSiteScopeId);
            Assert.Null(active);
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
    public async Task CrossNode_SharedStorage_IndependentCaches()
    {
        // Two logically independent service graphs sharing one storage root + manifest files.
        string root = Path.Combine(Path.GetTempPath(), "umbfy-sk04-2n-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            async Task<(ThemeAssetPublisher Publisher, ThemeAssetResolver Resolver, ThemeAssetManifestService Manifests, ThemeCacheInvalidator Invalidator)> CreateNodeAsync()
            {
                AssetPipelineDiagnostics diagnostics = new();
                LocalFileAssetStorageProvider storage = new(root, diagnostics);
                ThemeAssetManifestService manifests = new(storage);
                ThemeEffectiveCache cache = new(new MemoryCache(new MemoryCacheOptions()));
                ThemeCacheInvalidator invalidator = new(cache);
                AssetInvalidationCoordinator invalidation = new(
                    invalidator,
                    manifests,
                    new ServiceCollection().BuildServiceProvider(),
                    diagnostics,
                    NullLogger<AssetInvalidationCoordinator>.Instance);
                AssetPipelineOptionsAccessor options = new(Options.Create(new StarterKitOptions
                {
                    AssetStorageRoot = root,
                }));
                ThemeAssetPublisher publisher = new(
                    new ThemeCssCompiler(new CssVariableGenerator(), new CssOptimizer(), diagnostics),
                    storage,
                    manifests,
                    invalidation,
                    options,
                    diagnostics,
                    NullLogger<ThemeAssetPublisher>.Instance);
                InMemoryThemeStore store = new();
                ThemeAssetResolver resolver = new(manifests, store, options, diagnostics);
                await Task.CompletedTask;
                return (publisher, resolver, manifests, invalidator);
            }

            var nodeA = await CreateNodeAsync();
            var nodeB = await CreateNodeAsync();

            (ThemeRegistry registry, _, ThemeInheritanceResolver inheritance) = CreateStack();
            registry.Register(NeutralTestTheme.Create());
            EffectiveTheme effective = inheritance.ResolveEffective(StarterKitConstants.DefaultThemeId);
            Guid revision = Guid.Parse("33333333-3333-3333-3333-333333333333");

            ThemeAssetPublicationResult published = await nodeA.Publisher.PublishForRevisionAsync(
                ThemeConstants.DefaultSiteScopeId,
                effective,
                revision);

            // Simulate distributed invalidation arriving on node B
            nodeB.Invalidator.InvalidateAll();
            nodeB.Manifests.InvalidateLocal(ThemeConstants.DefaultSiteScopeId, effective.ThemeId);

            ThemeStylesheetReference? fromB = await nodeB.Resolver.ResolvePublishedAsync(ThemeConstants.DefaultSiteScopeId);
            Assert.NotNull(fromB);
            Assert.Equal(published.Reference.ContentHash, fromB!.ContentHash);
            Assert.Equal(published.Reference.RelativePath, fromB.RelativePath);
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
