namespace UMBFY.Umbraco.StarterKit.StarterKits;

/// <summary>
/// Contract boundary for the future <c>UMBFY.Umbraco.StarterKit.Corporate</c> package.
/// Corporate themes and page schemas are not packaged in SK-00.
/// </summary>
public interface ICorporateStarterKitContract
{
    string PackageId { get; }

    string DefaultCorporateThemeId { get; }

    IReadOnlyList<string> PageSchemaIds { get; }
}

/// <summary>
/// Planned commercial package identifiers. Only the base package is scaffolded in SK-00.
/// </summary>
public static class StarterKitPackageIds
{
    public const string Base = StarterKitConstants.PackageId;
    public const string Corporate = "UMBFY.Umbraco.StarterKit.Corporate";
    public const string Pro = "UMBFY.Umbraco.StarterKit.Pro";
    public const string Enterprise = "UMBFY.Umbraco.StarterKit.Enterprise";
}
