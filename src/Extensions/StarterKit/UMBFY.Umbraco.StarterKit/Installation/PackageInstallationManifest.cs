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
            ]);
}
