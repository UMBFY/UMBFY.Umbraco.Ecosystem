using UMBFY.Umbraco.MediaOrder.Models;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.MediaOrder.Services;

public interface IMediaInsightsService
{
    Task<MediaInsights> GetInsightsAsync(IUser user, CancellationToken cancellationToken = default);
}
