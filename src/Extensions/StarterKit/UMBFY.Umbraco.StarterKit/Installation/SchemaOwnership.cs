namespace UMBFY.Umbraco.StarterKit.Installation;

/// <summary>
/// Declares which document/schema ids this package owns across upgrades.
/// </summary>
public sealed record SchemaOwnership(
    string SchemaFamily,
    string MajorVersion,
    string OwningModule);
