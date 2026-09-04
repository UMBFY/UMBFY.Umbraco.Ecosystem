using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentGuard.WhereUsed;

public interface IWhereUsedAuthorizationService
{
    Task<bool> CanBrowseTargetAsync(
        IUser user,
        Guid targetKey,
        WhereUsedSourceKind targetKind,
        CancellationToken cancellationToken = default);

    Task<bool> CanBrowseSourceAsync(
        IUser user,
        Guid sourceKey,
        WhereUsedSourceKind sourceKind,
        CancellationToken cancellationToken = default);
}
