using UMBFY.Umbraco.StarterKit.Backoffice;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class PropertyEditorAndAuthTests
{
    [Fact]
    public void Catalog_RegistersEveryEditor()
    {
        Assert.Equal(29, PropertyEditorCatalog.All.Count);
        Assert.Equal(PropertyEditorCatalog.All.Count, PropertyEditorCatalog.All.Select(d => d.Alias).Distinct().Count());
        Assert.Contains(PropertyEditorCatalog.All, d => d.Alias == PropertyEditorCatalog.ColorTokenPicker);
        Assert.Contains(PropertyEditorCatalog.All, d => d.Alias == PropertyEditorCatalog.SectionAppearance);
        Assert.Contains(PropertyEditorCatalog.All, d => d.Alias == PropertyEditorCatalog.ContentStylePicker);
        Assert.Contains(PropertyEditorCatalog.All, d => d.Alias == PropertyEditorCatalog.SectionStylePicker);
    }

    [Fact]
    public void TokenValue_SerializesDeterministically()
    {
        TokenStyleValue value = TokenStyleValue.Preset("color.primary");
        string json = PropertyEditorJson.Serialize(value);
        TokenStyleValue roundTrip = PropertyEditorJson.Deserialize<TokenStyleValue>(json);

        Assert.Equal(StyleValueMode.Preset, roundTrip.Mode);
        Assert.Equal("color.primary", roundTrip.TokenId);
        Assert.Equal(StarterKitSchemaVersions.PropertyEditorValue, roundTrip.SchemaVersion);
        Assert.DoesNotContain("\n", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Validator_RejectsUnsafeCustomColor()
    {
        PropertyEditorValueValidator validator = new();
        PropertyEditorValidationResult result = validator.ValidateToken(new TokenStyleValue(
            StarterKitSchemaVersions.PropertyEditorValue,
            StyleValueMode.Custom,
            CustomValue: "red; } body { background: url(javascript:alert(1))"));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validator_AcceptsSpacingPreset()
    {
        PropertyEditorValueValidator validator = new();
        Assert.True(validator.ValidateSpacing(SpacingStyleValue.FromPreset("comfortable")).IsValid);
    }

    [Fact]
    public void Validator_RejectsBadTrackingEventName()
    {
        PropertyEditorValueValidator validator = new();
        PropertyEditorValidationResult result = validator.ValidateTracking(new TrackingSettingsValue(
            StarterKitSchemaVersions.PropertyEditorValue,
            Enabled: true,
            EventName: "BAD NAME"));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void DenyGate_BlocksPublishSeparatelyFromRead()
    {
        DenyThemeMutationGate gate = new();
        Assert.False(gate.CanPublish);
        Assert.Throws<UnauthorizedAccessException>(gate.EnsureCanPublish);
        Assert.Throws<UnauthorizedAccessException>(gate.EnsureCanActivate);
        Assert.Throws<UnauthorizedAccessException>(gate.EnsureCanRollback);
    }

    [Fact]
    public void Composer_RegistersBackofficeGateNotPermissive()
    {
        string composerPath = Path.Combine(
            FindRepoRoot(),
            "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Composers/StarterKitComposer.cs");
        string source = File.ReadAllText(composerPath);
        Assert.Contains("BackofficeThemeMutationGate", source, StringComparison.Ordinal);
        Assert.DoesNotContain(
            "AddSingleton<IThemeMutationGate, PermissiveThemeMutationGate>",
            source,
            StringComparison.Ordinal);
    }

    [Fact]
    public void AuthorizationService_TypesAreSealed()
    {
        Assert.True(typeof(ThemeAuthorizationService).IsSealed);
        Assert.True(typeof(BackofficeThemeMutationGate).IsSealed);
        Assert.Contains(typeof(IThemeMutationGate), typeof(BackofficeThemeMutationGate).GetInterfaces());
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "UMBFY.Umbraco.Ecosystem.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repository root not found.");
    }
}
