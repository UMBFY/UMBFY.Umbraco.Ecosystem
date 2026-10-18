using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class SchemaArchitectureTests
{
    [Fact]
    public void FolderCatalog_HasRequiredDocumentAndDataTypeTrees()
    {
        Assert.Contains(SchemaFolderCatalog.DocumentTypeFolders, f => f.Name == SchemaFolderCatalog.RootName);
        Assert.Contains(SchemaFolderCatalog.DocumentTypeFolders, f => f.Name == SchemaFolderCatalog.Pages);
        Assert.Contains(SchemaFolderCatalog.DocumentTypeFolders, f => f.Name == SchemaFolderCatalog.Components);
        Assert.Contains(SchemaFolderCatalog.DocumentTypeFolders, f => f.Name == SchemaFolderCatalog.HeroesIntroductions);
        Assert.Contains(SchemaFolderCatalog.DocumentTypeFolders, f => f.Name == SchemaFolderCatalog.SharedItems);
        Assert.Contains(SchemaFolderCatalog.DocumentTypeFolders, f => f.Name == SchemaFolderCatalog.Internal);

        Assert.Contains(SchemaFolderCatalog.DataTypeFolders, f => f.Name == SchemaFolderCatalog.DtContent);
        Assert.Contains(SchemaFolderCatalog.DataTypeFolders, f => f.Name == SchemaFolderCatalog.DtMedia);
        Assert.Contains(SchemaFolderCatalog.DataTypeFolders, f => f.Name == SchemaFolderCatalog.DtLinksButtons);
        Assert.Contains(SchemaFolderCatalog.DataTypeFolders, f => f.Name == SchemaFolderCatalog.DtPageBuilder);
        Assert.Contains(SchemaFolderCatalog.DataTypeFolders, f => f.Name == SchemaFolderCatalog.DtThemeAppearance);
        Assert.Contains(SchemaFolderCatalog.DataTypeFolders, f => f.Name == SchemaFolderCatalog.DtLayoutResponsive);
        Assert.Contains(SchemaFolderCatalog.DataTypeFolders, f => f.Name == SchemaFolderCatalog.DtSeoTracking);
    }

    [Fact]
    public void FolderKeys_AreStableAndUnique()
    {
        Guid[] keys = SchemaFolderCatalog.DocumentTypeFolders.Select(f => f.Key)
            .Concat(SchemaFolderCatalog.DataTypeFolders.Select(f => f.Key))
            .ToArray();
        Assert.Equal(keys.Length, keys.Distinct().Count());
        Assert.Equal(SchemaFolderCatalog.DocRootKey, Guid.Parse("a1000001-1111-4000-8000-000000000001"));
        Assert.Equal(SchemaFolderCatalog.DtRootKey, Guid.Parse("a1000001-3333-4000-8000-000000000001"));
    }

    [Fact]
    public void DataTypeCatalog_IncludesNativeAndUmbFyEditors()
    {
        Assert.Contains(StarterKitDataTypeCatalog.AllNamedKeys, x => x.Name == StarterKitDataTypeCatalog.ButtonGroupName);
        Assert.Contains(StarterKitDataTypeCatalog.AllNamedKeys, x => x.Name == StarterKitDataTypeCatalog.SingleImageName);
        Assert.Contains(StarterKitDataTypeCatalog.AllNamedKeys, x => x.Name == StarterKitDataTypeCatalog.SingleLinkName);
        Assert.Contains(StarterKitDataTypeCatalog.AllNamedKeys, x => x.Name == StarterKitDataTypeCatalog.FeatureItemsName);
        Assert.DoesNotContain(StarterKitDataTypeCatalog.AllNamedKeys, x => x.Name == StarterKitDataTypeCatalog.ColorTokenPickerName);
        Assert.Contains(StarterKitDataTypeCatalog.ColorTokenPickerKey, RetiredSchema.DataTypes);
        Assert.Contains(StarterKitDataTypeCatalog.AllNamedKeys, x => x.Name == StarterKitDataTypeCatalog.BackgroundEditorName);
        Assert.Equal(
            ComponentSchemaAliases.ButtonGroupDataTypeKey,
            StarterKitDataTypeCatalog.AllNamedKeys.Single(x => x.Name == StarterKitDataTypeCatalog.ButtonGroupName).Key);
        Assert.Equal(
            PropertyEditorCatalog.ColorTokenPicker,
            StarterKitDataTypeCatalog.UmbFyEditorUiByDataTypeName[StarterKitDataTypeCatalog.ColorTokenPickerName]);
        Assert.Equal("Umb.PropertyEditorUi.BlockList", StarterKitDataTypeCatalog.BlockListUiAlias);
        Assert.Equal("Umb.PropertyEditorUi.BlockGrid", StarterKitDataTypeCatalog.BlockGridUiAlias);
        Assert.Equal("Umb.PropertyEditorUi.Tiptap", StarterKitDataTypeCatalog.RichTextUiAlias);
    }

    [Fact]
    public void RichTextBodyProperties_CoverComponentBodyAndLongCopy()
    {
        (Guid Element, string Alias, string Name)[] bodies =
            StarterKitComponentSchemaInstaller.RichTextBodyProperties;
        Assert.Contains(bodies, x => x.Element == ComponentSchemaAliases.TextSectionContentKey && x.Alias == "body");
        Assert.Contains(bodies, x => x.Element == ComponentSchemaAliases.ContentMediaContentKey && x.Alias == "body");
        Assert.Contains(bodies, x => x.Element == ComponentSchemaAliases.HeroContentKey && x.Alias == "description");
        Assert.Contains(bodies, x => x.Element == ComponentSchemaAliases.FaqItemKey && x.Alias == "answer");
        Assert.Contains(bodies, x => x.Element == ComponentSchemaAliases.TabItemKey && x.Alias == "content");
        Assert.Equal(bodies.Length, bodies.Select(x => (x.Element, x.Alias)).Distinct().Count());
    }

    [Fact]
    public void DropdownItems_AreConstrainedChoices()
    {
        Assert.Contains("h1", StarterKitDataTypeCatalog.HeadingLevelItems);
        Assert.Contains("default", StarterKitDataTypeCatalog.HeroVariantItems);
        Assert.Equal(["small", "medium", "large", "viewport"], StarterKitDataTypeCatalog.HeroHeightItems);
        Assert.Contains(StarterKitDataTypeCatalog.AllNamedKeys, x => x.Name == StarterKitDataTypeCatalog.HeroHeightName);
        Assert.Contains("md", StarterKitDataTypeCatalog.ButtonSizeItems);
        Assert.DoesNotContain(StarterKitDataTypeCatalog.ComponentVariantItems, v => v.Contains(' '));
    }

    [Fact]
    public void LegacyAdapters_PreferStructuredAndPreserveInventory()
    {
        Assert.Equal("structured", LegacyPropertyValueAdapters.PreferStructuredOrLegacy("structured", "[legacy]"));
        Assert.Equal("[legacy]", LegacyPropertyValueAdapters.PreferStructuredOrLegacy(null, "[legacy]"));
        Assert.Null(LegacyPropertyValueAdapters.PreferStructuredOrLegacy("  ", "  "));
        Assert.True(LegacyPropertyValueAdapters.TryParseLegacyJsonArray("[{\"a\":1}]", out _));
        Assert.False(LegacyPropertyValueAdapters.TryParseLegacyJsonArray("not-json", out _));
        Assert.Contains("buttonsJson", LegacyPropertyValueAdapters.InventoryLegacyAliases());
        Assert.Equal("buttons", LegacyPropertyValueAdapters.StructuredReplacements["buttonsJson"]);
        Assert.Equal("items", LegacyPropertyValueAdapters.StructuredReplacements["itemsJson"]);
        Assert.Equal("media", LegacyPropertyValueAdapters.StructuredReplacements["mediaUrl"]);
    }

    [Fact]
    public void SchemaInstallerVersion_IsV7()
    {
        Assert.Equal("starter-kit-component-schema-v17", ComponentSchemaAliases.SchemaInstallerVersion);
        Assert.Equal("umbfy.starterkit.component-schema/4", Core.StarterKitSchemaVersions.ComponentSchemaInstaller);
    }

    [Fact]
    public void ItemDesignSettings_HaveStableAliasesAndKeys()
    {
        Assert.Equal("umbfyFeatureItemSettings", SiteBuilderAliases.FeatureItemSettings);
        Assert.Equal("umbfyStatisticItemSettings", SiteBuilderAliases.StatisticItemSettings);
        Assert.Equal("umbfyTestimonialItemSettings", SiteBuilderAliases.TestimonialItemSettings);
        Assert.Equal("umbfyPricingPlanSettings", SiteBuilderAliases.PricingPlanSettings);
        Assert.Equal(Guid.Parse("a1000001-0008-4000-8000-0000000000ba"), SiteBuilderAliases.StatisticItemSettingsKey);
        Assert.Equal(Guid.Parse("a1000001-0008-4000-8000-0000000000bb"), SiteBuilderAliases.TestimonialItemSettingsKey);
        Assert.Equal(Guid.Parse("a1000001-0008-4000-8000-0000000000bc"), SiteBuilderAliases.PricingPlanSettingsKey);
        Assert.Contains(StarterKitComponentSchemaInstaller.ContentLabels, x => x.ElementKey == ComponentSchemaAliases.StatisticItemKey);
        Assert.Contains(StarterKitComponentSchemaInstaller.ContentLabels, x => x.ElementKey == ComponentSchemaAliases.PricingPlanKey);
        Assert.Contains(StarterKitComponentSchemaInstaller.ContentLabels, x => x.ElementKey == ComponentSchemaAliases.FeatureItemKey);
    }

    [Fact]
    public void InstallerServices_ArePublicContracts()
    {
        Assert.True(typeof(IStarterKitSchemaFolderInstaller).IsInterface);
        Assert.True(typeof(IStarterKitDataTypeInstaller).IsInterface);
        Assert.True(typeof(IStarterKitSchemaValidator).IsInterface);
        Assert.True(typeof(IStarterKitComponentSchemaInstaller).IsAssignableFrom(typeof(StarterKitComponentSchemaInstaller)));
    }
}
