using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Application.Services;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class SupportSubmissionService : ISupportSubmissionService
{
    private readonly EcosystemDbContext _db;
    private readonly INotificationPublisher _notifications;

    public SupportSubmissionService(EcosystemDbContext db, INotificationPublisher notifications)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _notifications = notifications ?? throw new ArgumentNullException(nameof(notifications));
    }

    public async Task<SupportSubmission> CreateAsync(
        Guid installationId,
        SupportSubmissionCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        SupportSubmission? existing = await _db.SupportSubmissions
            .FirstOrDefaultAsync(
                x => x.InstallationId == installationId && x.ClientSubmissionId == request.ClientSubmissionId,
                cancellationToken)
            .ConfigureAwait(false);
        if (existing is not null)
        {
            return existing;
        }

        Installation installation = await _db.Installations
            .FirstAsync(x => x.Id == installationId, cancellationToken)
            .ConfigureAwait(false);

        DateTimeOffset now = DateTimeOffset.UtcNow;
        string? sanitizedDiagnostics = request.DiagnosticsIncluded
            ? DiagnosticsJsonSanitizer.SanitizeOrNull(request.DiagnosticsJson)
            : null;

        var submission = new SupportSubmission
        {
            Id = Guid.NewGuid(),
            ClientSubmissionId = request.ClientSubmissionId,
            InstallationId = installationId,
            OrganizationId = installation.OrganizationId,
            PackageId = string.IsNullOrWhiteSpace(request.PackageId) ? null : request.PackageId.Trim(),
            PackageVersion = string.IsNullOrWhiteSpace(request.PackageVersion) ? null : request.PackageVersion.Trim(),
            Type = request.Type,
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Severity = request.Severity,
            Status = SupportSubmissionStatus.Received,
            DiagnosticsIncluded = request.DiagnosticsIncluded && sanitizedDiagnostics is not null,
            DiagnosticsJson = sanitizedDiagnostics,
            CreatedUtc = now,
            UpdatedUtc = now,
        };

        _db.SupportSubmissions.Add(submission);
        try
        {
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                await _notifications.PublishAsync(
                    new NotificationPublishRequest(
                        NotificationEventTypes.SupportRequestCreated,
                        $"SupportCreated:{submission.Id:N}",
                        OrganizationId: submission.OrganizationId,
                        InstallationId: submission.InstallationId,
                        PackageId: submission.PackageId,
                        RelatedEntityType: "SupportSubmission",
                        RelatedEntityId: submission.Id.ToString("D"),
                        PayloadJson: System.Text.Json.JsonSerializer.Serialize(new { SupportTitle = submission.Title })),
                    cancellationToken).ConfigureAwait(false);
            }
            catch { }
            return submission;
        }
        catch (DbUpdateException)
        {
            SupportSubmission? raced = await _db.SupportSubmissions
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.InstallationId == installationId && x.ClientSubmissionId == request.ClientSubmissionId,
                    cancellationToken)
                .ConfigureAwait(false);
            if (raced is not null)
            {
                return raced;
            }

            throw;
        }
    }

    public Task<SupportSubmission?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        _db.SupportSubmissions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
}
