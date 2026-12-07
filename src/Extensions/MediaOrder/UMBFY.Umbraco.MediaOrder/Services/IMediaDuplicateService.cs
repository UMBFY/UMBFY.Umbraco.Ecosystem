using UMBFY.Umbraco.MediaOrder.Models;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.MediaOrder.Services;

public interface IMediaDuplicateService
{
    Task<MediaDuplicateReport> GetDuplicatesAsync(
        IUser user,
        int skip,
        int take,
        CancellationToken cancellationToken = default);
}
