using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Application.Services;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

/// <summary>
/// Public reports become ordinary support submissions without an installation or organisation, so they appear in
/// Admin › Support next to the reports from connected sites.
/// </summary>
public sealed class PublicSupportReportService : IPublicSupportReportService
{
    private readonly EcosystemDbContext _db;
    private readonly INotificationPublisher _notifications;

    public PublicSupportReportService(EcosystemDbContext db, INotificationPublisher notifications)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _notifications = notifications ?? throw new ArgumentNullException(nameof(notifications));
    }

    public async Task<SupportSubmission> CreateAsync(PublicSupportReportRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        SupportSubmission? existing = await FindAsync(request.ClientSubmissionId, cancellationToken).ConfigureAwait(false);
        if (existing is not null)
        {
            return existing;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        string? diagnostics = request.DiagnosticsIncluded
            ? DiagnosticsJsonSanitizer.SanitizeOrNull(request.DiagnosticsJson)
            : null;
        SupportSubmission submission = new()
        {
            Id = Guid.NewGuid(),
            ClientSubmissionId = request.ClientSubmissionId,
            InstallationId = null,
            OrganizationId = null,
            PackageId = TrimOrNull(request.PackageId),
            PackageVersion = TrimOrNull(request.PackageVersion),
            Type = request.Type,
            Title = request.Title!.Trim(),
            Description = PublicSupportReportRules.ComposeDescription(request),
            Severity = request.Severity,
            Status = SupportSubmissionStatus.Received,
            DiagnosticsIncluded = diagnostics is not null,
            DiagnosticsJson = diagnostics,
            CreatedUtc = now,
            UpdatedUtc = now,
        };

        _db.SupportSubmissions.Add(submission);
        try
        {
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            SupportSubmission? raced = await FindAsync(request.ClientSubmissionId, cancellationToken).ConfigureAwait(false);
            if (raced is not null)
            {
                return raced;
            }

            throw;
        }

        try
        {
            await _notifications.PublishAsync(
                new NotificationPublishRequest(
                    NotificationEventTypes.SupportRequestCreated,
                    $"SupportCreated:{submission.Id:N}",
                    OrganizationId: null,
                    InstallationId: null,
                    PackageId: submission.PackageId,
                    RelatedEntityType: "SupportSubmission",
                    RelatedEntityId: submission.Id.ToString("D"),
                    PayloadJson: System.Text.Json.JsonSerializer.Serialize(new { SupportTitle = submission.Title })),
                cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // A notification failure never loses the report.
        }

        return submission;
    }

    private Task<SupportSubmission?> FindAsync(Guid clientSubmissionId, CancellationToken cancellationToken) =>
        _db.SupportSubmissions
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.InstallationId == null && x.OrganizationId == null && x.ClientSubmissionId == clientSubmissionId,
                cancellationToken);

    private static string? TrimOrNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
