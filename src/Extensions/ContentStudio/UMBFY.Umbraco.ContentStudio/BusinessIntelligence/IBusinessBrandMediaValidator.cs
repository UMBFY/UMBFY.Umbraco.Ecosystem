using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.BusinessIntelligence;

public interface IBusinessBrandMediaValidator
{
    /// <summary>Ensures each logo key exists as media and the user may browse it.</summary>
    Task EnsureWritableLogoMediaAsync(
        IUser user,
        IReadOnlyList<Guid> logoMediaKeys,
        CancellationToken cancellationToken = default);

    /// <summary>Returns only logo keys the user may browse (drops missing/inaccessible).</summary>
    Task<IReadOnlyList<Guid>> FilterReadableLogoMediaAsync(
        IUser user,
        IReadOnlyList<Guid> logoMediaKeys,
        CancellationToken cancellationToken = default);
}
