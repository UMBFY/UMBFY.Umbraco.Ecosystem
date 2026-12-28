using Umbraco.Cms.Core.Models.Membership;
using UMBFY.Umbraco.ContentStudio.Inventory.Models;

namespace UMBFY.Umbraco.ContentStudio.Inventory;

public interface IContentInventoryService
{
    Task<ContentInventoryPage> GetPageAsync(
        IUser user,
        ContentInventoryQuery query,
        CancellationToken cancellationToken = default);

    Task<ContentInventoryItem?> GetItemAsync(
        IUser user,
        Guid contentKey,
        string? culture,
        CancellationToken cancellationToken = default);
}
