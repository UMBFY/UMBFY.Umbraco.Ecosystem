using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Persistence;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class ThemeEngineTests
{
    private static (ThemeRegistry Registry, ThemeConfigurationValidator Validator, ThemeInheritanceResolver Inheritance) CreateStack()
    {
        ThemeConfigurationValidator validator = new(new DesignTokenValidator());
        ThemeRegistry registry = new(validator);
        ThemeInheritanceResolver inheritance = new(registry, validator);
        return (registry, validator, inheritance);
    }

    private static ThemeResolver CreateResolver(ThemeRegistry registry, ThemeInheritanceResolver inheritance) =>
        new(registry, Options.Create(new StarterKitOptions()), inheritance);

    [Fact]
    public void Registry_RegistersNeutralTheme()
    {
        (ThemeRegistry registry, _, _) = CreateStack();
        ThemeDefinition theme = NeutralTestTheme.Create();
        registry.Register(theme);

        Assert.True(registry.TryGet(StarterKitConstants.DefaultThemeId, out ThemeDefinition? found));
        Assert.NotNull(found);
        Assert.Equal("Neutral", found!.Metadata.Name);
        Assert.True(found.Metadata.IsBuiltIn);
        Assert.Single(registry.GetAll());
    }

    [Fact]
    public void Registry_RejectsDuplicateThemeIds()
    {
        (ThemeRegistry registry, _, _) = CreateStack();
        registry.Register(NeutralTestTheme.Create());

        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => registry.Register(NeutralTestTheme.Create()));

        Assert.Contains("already registered", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Registry_RejectsManagedOverwriteOfBuiltIn()
    {
        (ThemeRegistry registry, _, _) = CreateStack();
        registry.Register(NeutralTestTheme.Create());
        ThemeDefinition attempt = NeutralTestTheme.Create() with
        {
            Metadata = ThemeMetadata.Neutral with { IsBuiltIn = false, Name = "Hijack" },
        };

        Assert.Throws<InvalidOperationException>(() => registry.UpsertManaged(attempt));
    }

    [Fact]
    public void Resolver_ResolvesDefaultThemeAndTokens()
    {
        (ThemeRegistry registry, _, ThemeInheritanceResolver inheritance) = CreateStack();
        registry.Register(NeutralTestTheme.Create());
        ThemeResolver resolver = CreateResolver(registry, inheritance);

        ThemeDefinition active = resolver.ResolveActiveTheme();
        DesignTokens tokens = resolver.ResolveTokens();

        Assert.Equal(StarterKitConstants.DefaultThemeId, active.Metadata.Id);
        Assert.Equal(ColorPalette.NeutralDefaults.Accent, tokens.Colors.Accent);
        Assert.Equal(
            ColorPalette.NeutralDefaults.Background,
            resolver.TryGetTokenValue(DesignTokenIds.ColorBackground));
    }

    [Fact]
    public void Resolver_ThrowsForMissingTheme()
    {
        (ThemeRegistry registry, _, ThemeInheritanceResolver inheritance) = CreateStack();
        ThemeResolver resolver = new(
            registry,
            Options.Create(new StarterKitOptions { ActiveThemeId = "missing.theme" }),
            inheritance);

        Assert.Throws<KeyNotFoundException>(() => resolver.ResolveActiveTheme());
    }

    [Fact]
    public void ThemeConfigurationValidator_RejectsInvalidColorScheme()
    {
        ThemeConfigurationValidator validator = new(new DesignTokenValidator());
        ThemeConfiguration invalid = ThemeConfiguration.CreateNeutral() with
        {
            PreferredColorScheme = "sepia",
        };

        ThemeConfigurationValidationResult result = validator.Validate(invalid);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("PreferredColorScheme", StringComparison.Ordinal));
    }

    [Fact]
    public void Inheritance_MergesParentChildTokens()
    {
        (ThemeRegistry registry, _, ThemeInheritanceResolver inheritance) = CreateStack();
        registry.Register(NeutralTestTheme.Create());

        DesignTokens childTokens = DesignTokens.CreateNeutralDefaults() with
        {
            Colors = ColorPalette.NeutralDefaults with { Accent = "#112233" },
        };
        ThemeDefinition child = new(
            new ThemeMetadata(
                "umbfy.theme.child",
                "Child",
                "1.0.0",
                StarterKitConstants.DefaultThemeId,
                "Child theme",
                Category: ThemeConstants.ThemeCategoryCustomer),
            ThemeConfiguration.CreateNeutral() with
            {
                ThemeId = "umbfy.theme.child",
                Tokens = childTokens,
                SparseTokenOverrides = new Dictionary<string, string>
                {
                    [DesignTokenIds.Space4] = "2rem",
                },
            });
        registry.UpsertManaged(child);

        EffectiveTheme effective = inheritance.ResolveEffective("umbfy.theme.child");
        Assert.Equal("#112233", effective.Tokens.Colors.Accent);
        Assert.Equal(2, effective.InheritanceChain.Count);
        Assert.Equal("2rem", ThemeTokenMerger.ToEffectiveFlatMap(effective.Tokens, child.Configuration.SparseTokenOverrides)[DesignTokenIds.Space4]);
        Assert.Equal("umbfy.theme.child", effective.Provenance[DesignTokenIds.Space4].ThemeId);
    }

    [Fact]
    public void Inheritance_RejectsCircularParents()
    {
        (ThemeRegistry registry, _, ThemeInheritanceResolver inheritance) = CreateStack();
        ThemeDefinition a = new(
            new ThemeMetadata("umbfy.theme.a", "A", "1.0.0", "umbfy.theme.b", "A"),
            ThemeConfiguration.CreateNeutral() with { ThemeId = "umbfy.theme.a" });
        ThemeDefinition b = new(
            new ThemeMetadata("umbfy.theme.b", "B", "1.0.0", "umbfy.theme.a", "B"),
            ThemeConfiguration.CreateNeutral() with { ThemeId = "umbfy.theme.b" });
        registry.UpsertManaged(a);
        registry.UpsertManaged(b);

        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => inheritance.ResolveEffective("umbfy.theme.a"));
        Assert.Contains("Circular", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Inheritance_RejectsMissingParent()
    {
        (ThemeRegistry registry, _, ThemeInheritanceResolver inheritance) = CreateStack();
        ThemeDefinition orphan = new(
            new ThemeMetadata("umbfy.theme.orphan", "Orphan", "1.0.0", "umbfy.theme.missing", "Orphan"),
            ThemeConfiguration.CreateNeutral() with { ThemeId = "umbfy.theme.orphan" });
        registry.UpsertManaged(orphan);

        Assert.Throws<KeyNotFoundException>(() => inheritance.ResolveEffective("umbfy.theme.orphan"));
    }

    [Fact]
    public void ButtonAndComponentPresets_ResolveFromNeutral()
    {
        (ThemeRegistry registry, _, ThemeInheritanceResolver inheritance) = CreateStack();
        registry.Register(NeutralTestTheme.Create());
        EffectiveTheme effective = inheritance.ResolveEffective(StarterKitConstants.DefaultThemeId);

        Assert.Contains("umbfy.preset.hero.default", effective.ComponentPresets.Keys);
        Assert.Contains("umbfy.button.primary", effective.ButtonPresets.Keys);
        Assert.Equal(ButtonStylePreset.VariantPrimary, effective.ButtonPresets["umbfy.button.primary"].Variant);
    }

    [Fact]
    public void ColorScheme_SystemEmitsPrefersMedia()
    {
        (ThemeRegistry registry, _, _) = CreateStack();
        registry.Register(NeutralTestTheme.Create());
        ThemeColorSchemeResolver schemes = new(registry, new CssVariableGenerator());
        string css = schemes.GenerateColorSchemeCss(
            DesignTokens.CreateNeutralDefaults(),
            ThemeConfiguration.ColorSchemeSystem);

        Assert.Contains("prefers-color-scheme: dark", css, StringComparison.Ordinal);
        Assert.Contains("color-scheme: light dark", css, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InMemoryStore_DraftPublishActivateRollback()
    {
        InMemoryThemeStore store = new();
        ThemeMetadata meta = new(
            "umbfy.theme.customer",
            "Customer",
            "1.0.0",
            StarterKitConstants.DefaultThemeId,
            "Customer theme",
            Category: ThemeConstants.ThemeCategoryCustomer);

        ThemeRecord created = await store.UpsertThemeAsync(meta, null);
        ThemeConfiguration config = ThemeConfiguration.CreateNeutral() with { ThemeId = meta.Id };
        ThemeRevision draft = await store.SaveDraftAsync(meta.Id, config, "initial", "tester", created.RowVersion);
        ThemeRecord afterDraft = (await store.GetThemeAsync(meta.Id))!;
        ThemeRevision published = await store.PublishAsync(meta.Id, draft.RevisionId, afterDraft.RowVersion, "tester");

        Assert.Equal(ThemeRevisionState.Published, published.State);
        ThemeActivation activation = await store.ActivateAsync(
            ThemeSiteScope.Default,
            meta.Id,
            published.RevisionId,
            null,
            "tester");
        Assert.Equal(meta.Id, activation.ActiveThemeId);

        ThemeConfiguration v2 = config with
        {
            Tokens = DesignTokens.CreateNeutralDefaults() with
            {
                Colors = ColorPalette.NeutralDefaults with { Accent = "#abcdef" },
            },
        };
        ThemeRecord afterPublish = (await store.GetThemeAsync(meta.Id))!;
        ThemeRevision draft2 = await store.SaveDraftAsync(meta.Id, v2, "v2", "tester", afterPublish.RowVersion);
        ThemeRecord afterDraft2 = (await store.GetThemeAsync(meta.Id))!;
        ThemeRevision published2 = await store.PublishAsync(meta.Id, draft2.RevisionId, afterDraft2.RowVersion, "tester");
        Assert.Equal(ThemeRevisionState.Published, published2.State);

        ThemeRecord beforeRollback = (await store.GetThemeAsync(meta.Id))!;
        ThemeRevision rolled = await store.RollbackAsync(
            meta.Id,
            published.RevisionId,
            beforeRollback.RowVersion,
            "tester",
            "rollback to first");
        Assert.Equal(ThemeRevisionState.Published, rolled.State);
        Assert.NotEqual(published.RevisionId, rolled.RevisionId);
        Assert.Equal(config.Tokens.Colors.Accent, rolled.Configuration.Tokens.Colors.Accent);

        IReadOnlyList<ThemeRevision> history = await store.ListRevisionsAsync(meta.Id);
        Assert.True(history.Count >= 3);
    }

    [Fact]
    public async Task InMemoryStore_ConcurrentPublishConflict()
    {
        InMemoryThemeStore store = new();
        ThemeMetadata meta = new("umbfy.theme.conflict", "Conflict", "1.0.0", null, "x");
        ThemeRecord created = await store.UpsertThemeAsync(meta, null);
        ThemeConfiguration config = ThemeConfiguration.CreateNeutral() with { ThemeId = meta.Id };
        ThemeRevision draft = await store.SaveDraftAsync(meta.Id, config, null, null, created.RowVersion);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => store.PublishAsync(meta.Id, draft.RevisionId, expectedThemeRowVersion: 1, null));
    }

    [Fact]
    public async Task ManagementService_ImportExportAndUnauthorized()
    {
        (ThemeRegistry registry, ThemeConfigurationValidator validator, ThemeInheritanceResolver inheritance) = CreateStack();
        registry.Register(NeutralTestTheme.Create());
        InMemoryThemeStore store = new();
        ThemeEffectiveCache cache = new(new MemoryCache(new MemoryCacheOptions()));
        ThemeCacheInvalidator invalidator = new(cache);
        ThemeImportExportService importExport = new(validator, registry);

        ThemeManagementService permissive = new(
            store,
            registry,
            inheritance,
            validator,
            new PermissiveThemeMutationGate(),
            invalidator,
            cache,
            importExport);

        string exported = await permissive.ExportAsync(StarterKitConstants.DefaultThemeId);
        Assert.Contains(StarterKitSchemaVersions.ThemePackage, exported, StringComparison.Ordinal);

        ThemePackageDocument package = ThemeDocumentSerializer.DeserializePackage(exported);
        package = package with
        {
            Metadata = package.Metadata with
            {
                Id = "umbfy.theme.imported",
                IsBuiltIn = false,
                ParentThemeId = StarterKitConstants.DefaultThemeId,
            },
            Configuration = package.Configuration with { ThemeId = "umbfy.theme.imported" },
        };
        string importJson = ThemeDocumentSerializer.SerializePackage(package);

        ThemeImportResult dry = await permissive.ImportAsync(importJson, dryRun: true);
        Assert.True(dry.Success);

        ThemeImportResult applied = await permissive.ImportAsync(importJson, dryRun: false);
        Assert.True(applied.Success);
        Assert.NotNull(await store.GetDraftAsync("umbfy.theme.imported"));
        Assert.Null(await store.GetPublishedAsync("umbfy.theme.imported"));

        ThemeManagementService denied = new(
            store,
            registry,
            inheritance,
            validator,
            new DenyThemeMutationGate(),
            invalidator,
            cache,
            importExport);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => denied.SaveDraftAsync("umbfy.theme.imported", package.Configuration, null, null, 1));

        ThemeImportResult unsafeImport = await permissive.ImportAsync(
            """{"schemaVersion":"umbfy.starterkit.theme/1","metadata":{"id":"x"},"configuration":{}} <script>alert(1)</script>""",
            dryRun: true);
        Assert.False(unsafeImport.Success);
    }

    [Fact]
    public async Task ManagementService_SiteActivationIsolated()
    {
        (ThemeRegistry registry, ThemeConfigurationValidator validator, ThemeInheritanceResolver inheritance) = CreateStack();
        registry.Register(NeutralTestTheme.Create());
        InMemoryThemeStore store = new();
        ThemeEffectiveCache cache = new(new MemoryCache(new MemoryCacheOptions()));
        ThemeCacheInvalidator invalidator = new(cache);
        ThemeManagementService svc = new(
            store,
            registry,
            inheritance,
            validator,
            new PermissiveThemeMutationGate(),
            invalidator,
            cache,
            new ThemeImportExportService(validator, registry));

        ThemeMetadata meta = new(
            "umbfy.theme.site-a",
            "Site A",
            "1.0.0",
            StarterKitConstants.DefaultThemeId,
            "A");
        ThemeRecord created = await svc.UpsertThemeAsync(meta, null);
        ThemeRevision draft = await svc.SaveDraftAsync(
            meta.Id,
            ThemeConfiguration.CreateNeutral() with { ThemeId = meta.Id },
            "d",
            "u",
            created.RowVersion);
        ThemeRecord afterDraft = (await store.GetThemeAsync(meta.Id))!;
        await svc.PublishAsync(meta.Id, draft.RevisionId, afterDraft.RowVersion, "u");

        ThemeSiteScope siteA = ThemeSiteScope.FromRootKey(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"));
        ThemeSiteScope siteB = ThemeSiteScope.FromRootKey(Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"));
        await svc.ActivateAsync(siteA, meta.Id, null, "u");

        EffectiveTheme forA = await svc.GetEffectiveForSiteAsync(siteA);
        EffectiveTheme forB = await svc.GetEffectiveForSiteAsync(siteB);
        Assert.Equal(meta.Id, forA.ThemeId);
        Assert.Equal(StarterKitConstants.DefaultThemeId, forB.ThemeId);

        // A site without its own activation follows the default site's activated theme.
        await svc.ActivateAsync(ThemeSiteScope.Default, meta.Id, null, "u");
        Assert.Equal(meta.Id, (await svc.GetEffectiveForSiteAsync(siteB)).ThemeId);
        Assert.Equal(meta.Id, (await svc.GetEffectiveForSiteAsync(siteA)).ThemeId);
    }

    [Fact]
    public void MigrationPlan_DefinesThemeTables()
    {
        StarterKitThemePackageMigrationPlan plan = new();
        Assert.Equal(StarterKitConstants.PackageId, plan.PackageId);
        Assert.Contains("AsyncMigrationBase", typeof(CreateStarterKitThemeTables).BaseType?.Name ?? string.Empty, StringComparison.Ordinal);
        Assert.Equal("umbfyStarterKitTheme", ThemeConstants.ThemesTableName);
        Assert.True(typeof(NPocoThemeStore).IsSealed);
        Assert.Contains(typeof(IThemeStore), typeof(NPocoThemeStore).GetInterfaces());
    }

    [Fact]
    public void InteractionTracking_IsExtensionOnly()
    {
        IInteractionTrackingExtensionPoint point = new NullInteractionTrackingExtensionPoint();
        Assert.Equal("umbfy.interaction-tracking.none", point.CapabilityId);
        InteractionTrackingDescriptor descriptor = new(
            "preset.click",
            "button_click",
            new Dictionary<string, string> { ["label"] = "cta" },
            "none",
            "analytics",
            "hero",
            "int-1");
        Assert.Equal("button_click", descriptor.EventName);
    }
}
