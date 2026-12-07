using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Application.Services;

namespace UMBFY.Ecosystem.Application.Abstractions;

/// <summary>Anonymous usage statistics from websites that opted in.</summary>
public interface IAnonymousUsageService
{
    /// <summary>Stores or refreshes the site's latest report (validate with <see cref="AnonymousUsageRules"/> first).</summary>
    Task RecordAsync(AnonymousUsageReportRequest request, CancellationToken cancellationToken = default);

    /// <summary>Aggregates of the sites seen in the last <paramref name="days"/> days.</summary>
    Task<AdminUsageSummaryDto> SummarizeAsync(int days, CancellationToken cancellationToken = default);
}
