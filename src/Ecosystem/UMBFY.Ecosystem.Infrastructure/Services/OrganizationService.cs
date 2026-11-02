using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class OrganizationService : IOrganizationService
{
    private readonly EcosystemDbContext _db;

    public OrganizationService(EcosystemDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<Organization> CreateAsync(string name, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var organization = new Organization
        {
            Id = Guid.NewGuid(),
            Name = name.Trim(),
            Status = OrganizationStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        _db.Organizations.Add(organization);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return organization;
    }

    public Task<Organization?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        _db.Organizations.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task SetStatusAsync(Guid id, OrganizationStatus status, CancellationToken cancellationToken = default)
    {
        Organization organization = await _db.Organizations
            .FirstAsync(x => x.Id == id, cancellationToken)
            .ConfigureAwait(false);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        switch (status)
        {
            case OrganizationStatus.Active:
                organization.Activate(now);
                break;
            case OrganizationStatus.Suspended:
                organization.Suspend(now);
                break;
            case OrganizationStatus.Archived:
                organization.Archive(now);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(status));
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
