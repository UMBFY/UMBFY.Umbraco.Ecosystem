using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class PortalSupportService : IPortalSupportService
{
    private readonly EcosystemDbContext _db;
    private readonly IPortalAuthorizationService _authz;
    private readonly INotificationPublisher _notifications;

    public PortalSupportService(EcosystemDbContext db, IPortalAuthorizationService authz, INotificationPublisher notifications)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _authz = authz ?? throw new ArgumentNullException(nameof(authz));
        _notifications = notifications ?? throw new ArgumentNullException(nameof(notifications));
    }

    public async Task<IReadOnlyList<PortalSupportDto>> ListByOrgAsync(
        Guid userId,
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        if (!await _authz.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false))
        {
            return Array.Empty<PortalSupportDto>();
        }

        List<SupportSubmission> items = await _db.SupportSubmissions
            .AsNoTracking()
            .Where(x => x.OrganizationId == organizationId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return items
            .OrderByDescending(x => x.CreatedUtc)
            .Take(100)
            .Select(Map)
            .ToList();
    }

    public async Task<PortalSupportDto?> GetAsync(
        Guid userId,
        Guid organizationId,
        Guid submissionId,
        CancellationToken cancellationToken = default)
    {
        if (!await _authz.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false))
        {
            return null;
        }

        SupportSubmission? submission = await _db.SupportSubmissions
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Id == submissionId && x.OrganizationId == organizationId,
                cancellationToken)
            .ConfigureAwait(false);

        return submission is null ? null : Map(submission);
    }

    public async Task<PortalSupportDto> CreateAsync(
        Guid userId,
        Guid organizationId,
        PortalSupportCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await _authz.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false))
        {
            throw new UnauthorizedAccessException("Not a member of this organization.");
        }

        if (string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.Description))
        {
            throw new ArgumentException("Title and description are required.");
        }

        Guid? installationId = null;
        if (request.InstallationId is { } requestedInstallationId && requestedInstallationId != Guid.Empty)
        {
            bool belongs = await _db.Installations
                .AsNoTracking()
                .AnyAsync(
                    x => x.Id == requestedInstallationId && x.OrganizationId == organizationId,
                    cancellationToken)
                .ConfigureAwait(false);
            if (!belongs)
            {
                throw new UnauthorizedAccessException("Installation does not belong to this organization.");
            }

            installationId = requestedInstallationId;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        var submission = new SupportSubmission
        {
            Id = Guid.NewGuid(),
            ClientSubmissionId = Guid.NewGuid(),
            InstallationId = installationId,
            OrganizationId = organizationId,
            PackageId = string.IsNullOrWhiteSpace(request.PackageId) ? null : request.PackageId.Trim(),
            PackageVersion = string.IsNullOrWhiteSpace(request.PackageVersion) ? null : request.PackageVersion.Trim(),
            Type = request.Type,
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Severity = request.Severity,
            Status = SupportSubmissionStatus.Received,
            DiagnosticsIncluded = false,
            DiagnosticsJson = null,
            CreatedUtc = now,
            UpdatedUtc = now,
        };

        _db.SupportSubmissions.Add(submission);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Map(submission);
    }

    internal static PortalSupportDto Map(SupportSubmission submission) => new()
    {
        Id = submission.Id,
        ClientSubmissionId = submission.ClientSubmissionId,
        InstallationId = submission.InstallationId,
        PackageId = submission.PackageId,
        PackageVersion = submission.PackageVersion,
        Type = submission.Type.ToString(),
        Title = submission.Title,
        Description = submission.Description,
        Severity = submission.Severity?.ToString(),
        Status = submission.Status.ToString(),
        CreatedUtc = submission.CreatedUtc,
        UpdatedUtc = submission.UpdatedUtc,
    };
}
