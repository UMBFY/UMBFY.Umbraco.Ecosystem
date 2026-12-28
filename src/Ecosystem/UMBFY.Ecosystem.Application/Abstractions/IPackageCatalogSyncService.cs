namespace UMBFY.Ecosystem.Application.Abstractions;

/// <summary>
/// Brings the catalogue in line with what is actually on the feed.
/// </summary>
/// <remarks>
/// Two jobs with different owners. What exists and at what version is a fact, so it is taken from
/// the feed and kept current. What something costs, how many sites it covers and which features it
/// sells are commercial decisions a feed knows nothing about, so a synced product is created as a
/// draft and waits for an operator to give it a plan and a price.
/// </remarks>
public interface IPackageCatalogSyncService
{
    Task<PackageCatalogSyncResult> SyncAsync(
        Guid? operatorId = null,
        string? operatorEmail = null,
        CancellationToken cancellationToken = default);
}

/// <param name="Discovered">Packages the feed returned.</param>
/// <param name="PackagesAdded">Catalogue entries created.</param>
/// <param name="PackagesUpdated">Catalogue entries whose version or description moved.</param>
/// <param name="DraftProductsCreated">Products created, always as drafts.</param>
/// <param name="Skipped">
/// Packages left alone because a product already exists for them, retired ones included: retiring a
/// product is how an operator says a package is not something to sell.
/// </param>
public readonly record struct PackageCatalogSyncResult(
    int Discovered,
    int PackagesAdded,
    int PackagesUpdated,
    int DraftProductsCreated,
    int Skipped);
