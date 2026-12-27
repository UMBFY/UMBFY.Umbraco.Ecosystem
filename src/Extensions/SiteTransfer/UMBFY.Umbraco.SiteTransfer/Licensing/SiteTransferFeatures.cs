namespace UMBFY.Umbraco.SiteTransfer.Licensing;

/// <summary>
/// One thing that a plan includes or not. The key is written into licences and plans, so it is never renamed. A core
/// feature is free and in every plan.
/// </summary>
public sealed record SiteTransferFeature(string Key, string Name, string Group)
{
    public bool Core => SiteTransferEntitlementPolicy.IsFreeCapability(Key);
}

/// <summary>
/// What a plan can include. The UMBFY portal uses a copy of this list; see the PortalCapabilityCatalog test. A paid
/// feature is listed only when an endpoint refuses it without a licence, so a plan never sells a key that does nothing.
/// The other keys in <see cref="SiteTransferCapabilities"/> are reserved: nothing checks them.
/// </summary>
public static class SiteTransferFeatures
{
    public static IReadOnlyList<SiteTransferFeature> All { get; } =
    [
        new(SiteTransferCapabilities.Dashboard, "Overview and activity", "Basics"),
        new(SiteTransferCapabilities.ConnectionDiagnostics, "Connect sites and test the connection", "Basics"),
        new(SiteTransferCapabilities.Snapshots, "Snapshots", "Basics"),
        new(SiteTransferCapabilities.Compare, "Compare two sites", "Basics"),
        new(SiteTransferCapabilities.DriftBasic, "See what changed since a baseline", "Basics"),
        new(SiteTransferCapabilities.PromotionExecute, "Push and pull schema, content and media", "Deployments"),
        new(SiteTransferCapabilities.BootstrapExecute, "Set up an empty site from another one", "Deployments"),
        new(SiteTransferCapabilities.RecoveryExecute, "Roll back a deployment", "Deployments"),
    ];
}
