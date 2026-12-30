using NPoco;
using UMBFY.Umbraco.Inqivo.Application.Submissions;
using UMBFY.Umbraco.Inqivo.Domain.Forms;
using UMBFY.Umbraco.Inqivo.Domain.Submissions;
using UMBFY.Umbraco.Inqivo.Domain.Workflows;
using UMBFY.Umbraco.Inqivo.Persistence.Dtos;
using UMBFY.Umbraco.Inqivo.Persistence.Workflows;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Inqivo.Persistence.Submissions;

/// <summary>Serializes acceptance with publication/archive on the parent form row and writes evidence atomically.
/// Public transport is separate; this store never registers routes or executes external work.</summary>
internal sealed class NPocoSubmissionStore(IScopeProvider scopeProvider, WorkflowActionCatalog catalog) : ISubmissionStore
{
    private const string Forms = InqivoPersistenceConstants.FormTableName;
    private const string Versions = InqivoPersistenceConstants.FormVersionTableName;
    private const string Submissions = InqivoPersistenceConstants.SubmissionTableName;
    private const string Erasures = InqivoPersistenceConstants.ErasureTableName;

    public SubmissionResult Accept(SubmissionSite site, SubmissionAttempt attempt)
    {
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(attempt);
        if (site.SiteRootKey == Guid.Empty)
            throw new ArgumentException("A verified site is required.", nameof(site));
        if (attempt.FormId == Guid.Empty || attempt.FormVersionId == Guid.Empty || attempt.IdempotencyKey == Guid.Empty)
            return new(SubmissionStatus.Invalid, Issues: [new(null, "invalidIdentity")]);
        if (SubmissionValueValidator.CheckShape(attempt.Fields) is { } shape)
            return new(SubmissionStatus.Invalid, Issues: [shape]);

        using IScope scope = scopeProvider.CreateScope();

        // Acquire the writer before any reads (including on SQLite). This no-op UPDATE takes the same
        // row write lock as publish and archive on SQL Server; it never advances the draft revision.
        // The lock is held through validation, idempotency lookup and both inserts until the scope completes.
        int locked = scope.Database.Execute(
            $@"UPDATE {Forms} SET revision = revision
WHERE id = @0 AND siteRootKey = @1 AND archivedUtc IS NULL AND publishedVersionNumber IS NOT NULL",
            attempt.FormId, site.SiteRootKey);
        if (locked != 1)
            return new(SubmissionStatus.Unavailable);

        InqivoFormDto? form = scope.Database.FirstOrDefault<InqivoFormDto>(new Sql(
            $"SELECT id, siteRootKey, publishedVersionNumber, archivedUtc FROM {Forms} WHERE id = @0 AND siteRootKey = @1",
            attempt.FormId, site.SiteRootKey));
        if (form is null || form.ArchivedUtc is not null || form.PublishedVersionNumber is null)
            return new(SubmissionStatus.Unavailable);
        int publishedNumber = form.PublishedVersionNumber.GetValueOrDefault();
        if (publishedNumber < 1)
            return new(SubmissionStatus.InvalidStoredDefinition);

        InqivoFormVersionDto? publication = scope.Database.FirstOrDefault<InqivoFormVersionDto>(
            new Sql($@"SELECT v.* FROM {Versions} v INNER JOIN {Forms} f ON f.id = v.formId
WHERE f.id = @0 AND f.siteRootKey = @1 AND v.versionNumber = @2",
                attempt.FormId, site.SiteRootKey, publishedNumber));
        if (publication is null)
            return new(SubmissionStatus.InvalidStoredDefinition);
        if (publication.Id != attempt.FormVersionId)
            return new(SubmissionStatus.StaleVersion);
        if (!FormDefinitionCodec.TryRead(publication.SchemaVersion, publication.DefinitionJson, out FormDefinition? definition)
            || FormDefinitionValidator.Validate(publication.DisplayName, definition, publishing: true).Count != 0)
            return new(SubmissionStatus.InvalidStoredDefinition);

        SubmissionValidation validation = SubmissionValueValidator.Normalize(definition!, attempt.Fields);
        if (validation.Value is not { } normalized)
            return new(SubmissionStatus.Invalid, Issues: validation.Issues);

        // An erased receipt must never be recreated by replaying the original protected context.
        // Held under the same form write fence as erasure; only the high-entropy key fingerprint is retained.
        string fingerprint = SubmissionReplayFingerprint.Create(site.SiteRootKey, attempt.FormId, attempt.IdempotencyKey);
        if (scope.Database.ExecuteScalar<int>($"SELECT COUNT(*) FROM {Erasures} WHERE siteRootKey = @0 AND replayFingerprint = @1",
                site.SiteRootKey, fingerprint) != 0)
            return new(SubmissionStatus.IdempotencyConflict);

        // The parent write lock serializes simultaneous use of the same key, even across hosts.
        // Compare canonical stored values without storing a separate potentially guessable payload hash.
        InqivoSubmissionDto? previous = scope.Database.FirstOrDefault<InqivoSubmissionDto>(
            new Sql($@"SELECT * FROM {Submissions}
WHERE formId = @0 AND siteRootKey = @1 AND idempotencyKey = @2",
                attempt.FormId, site.SiteRootKey, attempt.IdempotencyKey));
        if (previous is not null)
        {
            if (previous.ValuesSchemaVersion != SubmissionValueValidator.SchemaVersion)
                return new(SubmissionStatus.InvalidStoredDefinition);
            if (previous.FormVersionId != publication.Id || !string.Equals(previous.ValuesJson, normalized.ValuesJson, StringComparison.Ordinal))
                return new(SubmissionStatus.IdempotencyConflict);
            scope.Complete();
            return new(SubmissionStatus.AlreadyAccepted, Receipt(previous));
        }

        // Only new receipts select the current configuration; replays never enqueue or rebind an execution.
        if (!WorkflowEnqueue.TrySelect(scope, site.SiteRootKey, publication, definition!, catalog, out WorkflowEnqueue? workflow))
            return new(SubmissionStatus.InvalidStoredDefinition);

        DateTime now = DateTime.UtcNow;
        var submission = new InqivoSubmissionDto
        {
            Id = Guid.NewGuid(),
            SiteRootKey = site.SiteRootKey,
            FormId = form.Id,
            FormVersionId = publication.Id,
            IdempotencyKey = attempt.IdempotencyKey,
            ValuesSchemaVersion = SubmissionValueValidator.SchemaVersion,
            ValuesJson = normalized.ValuesJson,
            // Whole UTC seconds round-trip identically on SQLite and SQL Server datetime storage.
            AcceptedUtc = new DateTime(now.Ticks - (now.Ticks % TimeSpan.TicksPerSecond), DateTimeKind.Utc),
        };
        scope.Database.Insert(submission);
        foreach (ConsentEvidence evidence in normalized.Consents)
        {
            scope.Database.Insert(new InqivoConsentDto
            {
                Id = Guid.NewGuid(),
                SubmissionId = submission.Id,
                FieldId = evidence.FieldId,
                Granted = evidence.Granted,
                Label = evidence.Label,
                HelpText = evidence.HelpText,
            });
        }
        // Preserve the immutable workflow identity and atomically enqueue with the receipt and consent.
        workflow?.Insert(scope, submission);
        scope.Complete();
        return new(SubmissionStatus.Accepted, Receipt(submission));
    }

    private static SubmissionReceipt Receipt(InqivoSubmissionDto submission) =>
        new(submission.Id, DateTime.SpecifyKind(submission.AcceptedUtc, DateTimeKind.Utc));
}
