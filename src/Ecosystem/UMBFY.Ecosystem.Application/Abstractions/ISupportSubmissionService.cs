using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface ISupportSubmissionService
{
    Task<SupportSubmission> CreateAsync(
        Guid installationId,
        SupportSubmissionCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<SupportSubmission?> GetAsync(Guid id, CancellationToken cancellationToken = default);
}
