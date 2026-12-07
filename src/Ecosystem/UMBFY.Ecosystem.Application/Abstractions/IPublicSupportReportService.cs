using UMBFY.Ecosystem.Application.Services;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Application.Abstractions;

/// <summary>Stores bug reports and suggestions sent by websites that are not connected to UMBFY.</summary>
public interface IPublicSupportReportService
{
    /// <summary>
    /// Stores the report (validate it with <see cref="PublicSupportReportRules"/> first). Idempotent per
    /// <see cref="PublicSupportReportRequest.ClientSubmissionId"/>.
    /// </summary>
    Task<SupportSubmission> CreateAsync(PublicSupportReportRequest request, CancellationToken cancellationToken = default);
}
