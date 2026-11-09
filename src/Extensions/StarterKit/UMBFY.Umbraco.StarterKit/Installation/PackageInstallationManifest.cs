using UMBFY.Umbraco.StarterKit.Core;

namespace UMBFY.Umbraco.StarterKit.Installation;

/// <summary>
/// Upgrade-safe package installation manifest.
/// </summary>
public sealed record PackageInstallationManifest(
    string SchemaVersion,
    string PackageId,
    string PackageVersion,
    IReadOnlyList<SchemaOwnership> OwnedSchemas)
{
    public static PackageInstallationManifest CreateCurrent(string packageVersion) =>
        new(
            SchemaVersion: StarterKitSchemaVersions.InstallationManifest,
            PackageId: StarterKitConstants.PackageId,
            PackageVersion: packageVersion,
            OwnedSchemas:
            [
                new SchemaOwnership("umbfy.starterkit.design-tokens", "1", "DesignSystem"),
                new SchemaOwnership("umbfy.starterkit.theme-configuration", "1", "ThemeEngine"),
                new SchemaOwnership("umbfy.content.text-section", "1", "Components"),
                new SchemaOwnership("umbfy.appearance.basic", "1", "DesignSystem"),
                new SchemaOwnership("umbfy.appearance.component", "1", "DesignSystem"),
                new SchemaOwnership("umbfy.starterkit.theme-asset-manifest", "1", "AssetPipeline"),
                new SchemaOwnership("umbfy.starterkit.component-schema", "3", "Components"),
                new SchemaOwnership("umbfy.starterkit.site-configuration", "1", "Components"),
                new SchemaOwnership("umbfy.content.hero", "1", "Components"),
                new SchemaOwnership("umbfy.content.feature-grid", "1", "Components"),
                new SchemaOwnership("umbfy.content.cta-banner", "1", "Components"),
            ]);
}
