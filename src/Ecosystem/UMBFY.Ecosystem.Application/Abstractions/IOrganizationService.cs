using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IOrganizationService
{
    Task<Organization> CreateAsync(string name, CancellationToken cancellationToken = default);

    Task<Organization?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task SetStatusAsync(Guid id, OrganizationStatus status, CancellationToken cancellationToken = default);
}
