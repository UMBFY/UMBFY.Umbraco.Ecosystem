using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentGuard.WhereUsed;

public interface IWhereUsedService
{
    Task<WhereUsedResult> GetWhereUsedAsync(
        Guid targetKey,
        DependencyTargetKind targetKind,
        WhereUsedQueryOptions options,
        IUser user,
        CancellationToken cancellationToken = default);
}
