using UMBFY.Umbraco.MediaOrder.Models;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.MediaOrder.Services;

public interface IMediaInsightsService
{
    Task<MediaInsights> GetInsightsAsync(IUser user, CancellationToken cancellationToken = default);

    /// <summary>
    /// Exports indexed metadata rows the user may access as CSV.
    /// <paramref name="take"/> is capped at <c>min(MaxBatchSize, 1000)</c>.
    /// </summary>
    Task<string> ExportIndexCsvAsync(
        IUser user,
        int skip = 0,
        int take = 0,
        CancellationToken cancellationToken = default);
}
