using NPoco;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Domain.Leads;
using UMBFY.Umbraco.Inqivo.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Inqivo.Persistence.Leads;

/// <summary>
/// Internal persistence only. Callers must supply authorized, server-resolved site and actor access.
/// Interactive operations preserve source ownership of workflow-generated records.
/// </summary>
internal sealed partial class NPocoLeadStore(IScopeProvider scopeProvider)
{
    private readonly IScopeProvider _workScopes = scopeProvider;
    private const string Contacts = InqivoPersistenceConstants.ContactTableName;
    private const string Leads = InqivoPersistenceConstants.LeadTableName;
    private const string Associations = InqivoPersistenceConstants.LeadSubmissionTableName;
    private const string Activity = InqivoPersistenceConstants.LeadActivityTableName;
    private const string Forms = InqivoPersistenceConstants.FormTableName;
    private const string Versions = InqivoPersistenceConstants.FormVersionTableName;
    private const string Submissions = InqivoPersistenceConstants.SubmissionTableName;

    public FormResult<InqivoContactDto> CreateContact(FormSiteAccess access, string displayName, string? email, string? phone)
    {
        CheckAccess(access);
        if (!ValidText(displayName, 200) || !ValidOptionalText(email, 254) || !ValidOptionalText(phone, 50))
            return new(FormOperationStatus.Invalid);

        DateTime now = DateTime.UtcNow;
        var row = new InqivoContactDto
        {
            Id = Guid.NewGuid(),
            SiteRootKey = access.SiteRootKey,
            DisplayName = displayName.Trim(),
            Email = OptionalText(email),
            Phone = OptionalText(phone),
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        using IScope scope = _workScopes.CreateScope();
        // Deliberately no unique email or phone key, lookup, merge or copied submission values.
        scope.Database.Insert(row);
        var saved = ReadContact(scope, access, row.Id);
        if (saved is null)
            return new(FormOperationStatus.InvalidStoredDefinition);
        scope.Complete();
        return new(FormOperationStatus.Success, saved);
    }

    public FormResult<InqivoContactDto> GetContact(FormSiteAccess access, Guid contactId)
    {
        CheckAccess(access);
        using IScope scope = _workScopes.CreateScope();
        InqivoContactDto? row = ReadContact(scope, access, contactId);
        scope.Complete();
        return row is null ? new(FormOperationStatus.NotFound) : new(FormOperationStatus.Success, row);
    }

    public FormResult<InqivoLeadDto> CreateLead(FormSiteAccess access, string displayName, Guid? contactId = null)
    {
        CheckAccess(access);
        if (!ValidText(displayName, 200) || contactId == Guid.Empty)
            return new(FormOperationStatus.Invalid);

        using IScope scope = _workScopes.CreateScope();
        if (contactId is Guid contact)
        {
            if (!LockContact(scope, access, contact))
                return new(FormOperationStatus.NotFound);
            if (WorkflowLeadOriginStore.ByContact(scope, contact) is not null)
                return new(FormOperationStatus.Conflict);
        }

        DateTime now = DateTime.UtcNow;
        var row = new InqivoLeadDto
        {
            Id = Guid.NewGuid(),
            SiteRootKey = access.SiteRootKey,
            DisplayName = displayName.Trim(),
            ContactId = contactId,
            Status = (int)LeadStatus.New,
            Revision = 1,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        scope.Database.Insert(row);
        AppendActivity(scope, access, row, LeadActivityKind.Created, null, now);
        scope.Complete();
        return new(FormOperationStatus.Success, row);
    }

    public FormResult<InqivoLeadDto> GetLead(FormSiteAccess access, Guid leadId)
    {
        CheckAccess(access);
        using IScope scope = _workScopes.CreateScope();
        InqivoLeadDto? row = ReadLead(scope, access, leadId);
        scope.Complete();
        if (row is null)
            return new(FormOperationStatus.NotFound);
        return ValidLead(row) ? new(FormOperationStatus.Success, row) : new(FormOperationStatus.InvalidStoredDefinition);
    }

    public FormResult<InqivoLeadDto> ChangeStatus(FormSiteAccess access, Guid leadId, int expectedRevision, LeadStatus status)
    {
        CheckAccess(access);
        if (leadId == Guid.Empty || expectedRevision < 1 || !Enum.IsDefined(status))
            return new(FormOperationStatus.Invalid);

        using IScope scope = _workScopes.CreateScope();
        // Acquire the row write fence before reading, also on SQLite. It serializes metadata updates.
        int locked = scope.Database.Execute($"UPDATE {Leads} SET revision = revision WHERE id = @0 AND siteRootKey = @1",
            leadId, access.SiteRootKey);
        if (locked != 1)
            return new(FormOperationStatus.NotFound);

        InqivoLeadDto? row = ReadLead(scope, access, leadId);
        if (row is null || !ValidLead(row) || row.Revision == int.MaxValue)
            return new(FormOperationStatus.InvalidStoredDefinition);
        if (row.Revision != expectedRevision)
            return new(FormOperationStatus.Conflict);
        int previous = row.Status;
        if (previous == (int)status)
        {
            scope.Complete();
            return new(FormOperationStatus.Success, row);
        }

        DateTime now = DateTime.UtcNow;
        int updated = scope.Database.Execute($@"UPDATE {Leads}
SET status = @0, revision = revision + 1, updatedUtc = @1
WHERE id = @2 AND siteRootKey = @3 AND revision = @4",
            (int)status, now, leadId, access.SiteRootKey, expectedRevision);
        if (updated != 1)
            return new(FormOperationStatus.Conflict);

        row.Status = (int)status;
        row.Revision++;
        row.UpdatedUtc = now;
        AppendActivity(scope, access, row, LeadActivityKind.StatusChanged, previous, now);
        scope.Complete();
        return new(FormOperationStatus.Success, row);
    }

    public FormOperationStatus LinkSubmission(FormSiteAccess access, Guid leadId, Guid formId, Guid submissionId)
    {
        CheckAccess(access);
        if (leadId == Guid.Empty || formId == Guid.Empty || submissionId == Guid.Empty)
            return FormOperationStatus.Invalid;

        using IScope scope = _workScopes.CreateScope();
        // Same first write as acceptance and erasure. It orders link creation against erasure
        // on both providers; the submission cannot disappear between verification and the insert.
        int locked = scope.Database.Execute($"UPDATE {Forms} SET revision = revision WHERE id = @0 AND siteRootKey = @1",
            formId, access.SiteRootKey);
        if (locked != 1)
            return FormOperationStatus.NotFound;

        // The exact accepted submission, immutable version and owning form must agree on scope.
        int count = scope.Database.ExecuteScalar<int>($@"SELECT COUNT(*) FROM {Submissions} s
INNER JOIN {Forms} f ON f.id = s.formId AND f.siteRootKey = s.siteRootKey
INNER JOIN {Versions} v ON v.id = s.formVersionId AND v.formId = s.formId
WHERE s.id = @0 AND s.formId = @1 AND s.siteRootKey = @2", submissionId, formId, access.SiteRootKey);
        if (count != 1 || !LockLead(scope, access, leadId))
            return FormOperationStatus.NotFound;
        InqivoLeadDto? lead = ReadLead(scope, access, leadId);
        if (lead is null)
            return FormOperationStatus.NotFound;
        if (!ValidLead(lead))
            return FormOperationStatus.InvalidStoredDefinition;

        var leadOrigin = WorkflowLeadOriginStore.ByLead(scope, leadId);
        var sourceOrigin = WorkflowLeadOriginStore.BySubmission(scope, submissionId);
        if (leadOrigin is not null && (leadOrigin.SiteRootKey != access.SiteRootKey || leadOrigin.SubmissionId != submissionId)
            || sourceOrigin is not null && (sourceOrigin.SiteRootKey != access.SiteRootKey || sourceOrigin.LeadId != leadId))
            return FormOperationStatus.Conflict;

        var existing = scope.Database.FirstOrDefault<InqivoLeadSubmissionDto>(
            new Sql($"SELECT * FROM {Associations} WHERE submissionId = @0", submissionId));
        if (existing is not null)
        {
            if (existing.SiteRootKey != access.SiteRootKey)
                return FormOperationStatus.InvalidStoredDefinition;
            if (existing.LeadId != leadId)
                return FormOperationStatus.Conflict;
            scope.Complete();
            return FormOperationStatus.Success;
        }

        scope.Database.Insert(new InqivoLeadSubmissionDto
        {
            Id = Guid.NewGuid(),
            SiteRootKey = access.SiteRootKey,
            LeadId = leadId,
            SubmissionId = submissionId,
        });
        // No submission-specific activity event or payload survives future submission erasure.
        scope.Complete();
        return FormOperationStatus.Success;
    }

    public FormPage<InqivoLeadActivityDto> History(FormSiteAccess access, Guid leadId, int page, int pageSize)
    {
        CheckAccess(access);
        if (page is < 1 or > 100_000 || pageSize is < 1 or > 100)
            throw new ArgumentException("Invalid activity pagination.");

        using IScope scope = _workScopes.CreateScope();
        // Verify the owner rather than trusting the denormalized activity scope.
        if (ReadLead(scope, access, leadId) is not { } lead || !ValidLead(lead))
        {
            scope.Complete();
            return new(0, []);
        }
        Page<InqivoLeadActivityDto> rows = scope.Database.Page<InqivoLeadActivityDto>(page, pageSize,
            new Sql($"SELECT * FROM {Activity} WHERE siteRootKey = @0 AND leadId = @1 ORDER BY revision DESC, id", access.SiteRootKey, leadId));
        scope.Complete();
        return new(rows.TotalItems, rows.Items);
    }

    private static InqivoContactDto? ReadContact(IScope scope, FormSiteAccess access, Guid contactId)
    {
        var row = scope.Database.FirstOrDefault<InqivoContactDto>(
            new Sql($"SELECT * FROM {Contacts} WHERE id = @0 AND siteRootKey = @1", contactId, access.SiteRootKey));
        if (row is not null)
            row.SourceOwned = WorkflowLeadOriginStore.ByContact(scope, contactId) is not null;
        return row;
    }

    private static InqivoLeadDto? ReadLead(IScope scope, FormSiteAccess access, Guid leadId)
    {
        var row = scope.Database.FirstOrDefault<InqivoLeadDto>(
            new Sql($@"SELECT l.* FROM {Leads} l LEFT JOIN {Contacts} c ON c.id = l.contactId AND c.siteRootKey = l.siteRootKey
WHERE l.id = @0 AND l.siteRootKey = @1 AND (l.contactId IS NULL OR c.id IS NOT NULL)", leadId, access.SiteRootKey));
        if (row is not null)
            row.SourceOwned = WorkflowLeadOriginStore.ByLead(scope, leadId) is not null;
        return row;
    }

    private static void AppendActivity(IScope scope, FormSiteAccess access, InqivoLeadDto row,
        LeadActivityKind kind, int? previousStatus, DateTime now) =>
        scope.Database.Insert(new InqivoLeadActivityDto
        {
            Id = Guid.NewGuid(),
            SiteRootKey = access.SiteRootKey,
            LeadId = row.Id,
            ActorKey = access.ActorKey,
            Kind = (int)kind,
            Revision = row.Revision,
            PreviousStatus = previousStatus,
            CurrentStatus = row.Status,
            OccurredUtc = now,
        });

    private static bool ValidLead(InqivoLeadDto row) =>
        row.Revision > 0 && Enum.IsDefined((LeadStatus)row.Status);

    private static bool ValidText(string? value, int maxLength) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= maxLength && !value.Any(char.IsControl);

    private static bool ValidOptionalText(string? value, int maxLength) =>
        value is null || (value.Length <= maxLength && !value.Any(char.IsControl));

    private static string? OptionalText(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void CheckAccess(FormSiteAccess access)
    {
        ArgumentNullException.ThrowIfNull(access);
        if (access.SiteRootKey == Guid.Empty || access.ActorKey == Guid.Empty)
            throw new ArgumentException("A verified site and actor are required.", nameof(access));
    }


    public FormPage<InqivoContactDto> ListContacts(FormSiteAccess access, int page, int size, string search)
    {
        CheckAccess(access);
        var sql = new Sql($@"SELECT id, displayName, updatedUtc FROM {Contacts} WHERE siteRootKey = @0
AND LOWER(displayName) LIKE LOWER(@1) ESCAPE '~' ORDER BY displayName, id", access.SiteRootKey, SearchPattern(search));
        using IScope scope = _workScopes.CreateScope();
        Page<InqivoContactDto> rows = scope.Database.Page<InqivoContactDto>(page, size, sql);
        scope.Complete();
        return new(rows.TotalItems, rows.Items);
    }

    public FormPage<InqivoLeadDto> ListLeads(FormSiteAccess access, int page, int size, string search, LeadStatus? status, LeadWorkFilter workFilter = LeadWorkFilter.All)
    {
        CheckAccess(access);
        var sql = new Sql($@"SELECT l.* FROM {Leads} l LEFT JOIN {Contacts} c ON c.id = l.contactId AND c.siteRootKey = l.siteRootKey
LEFT JOIN {Work} w ON w.leadId = l.id AND w.siteRootKey = l.siteRootKey
WHERE l.siteRootKey = @0 AND (l.contactId IS NULL OR c.id IS NOT NULL)
AND l.status BETWEEN 0 AND 4 AND l.revision > 0 AND LOWER(l.displayName) LIKE LOWER(@1) ESCAPE '~'", access.SiteRootKey, SearchPattern(search));
        if (status.HasValue)
            sql.Append("AND l.status = @0", (int)status.Value);
        switch (workFilter)
        {
            case LeadWorkFilter.Mine: sql.Append("AND w.assignedUserKey = @0", access.ActorKey); break;
            case LeadWorkFilter.Unassigned: sql.Append("AND w.assignedUserKey IS NULL"); break;
            case LeadWorkFilter.Upcoming: sql.Append("AND l.status < 3 AND w.followUpDueUtc >= @0", DateTime.UtcNow.Date); break;
            case LeadWorkFilter.Overdue: sql.Append("AND l.status < 3 AND w.followUpDueUtc < @0", DateTime.UtcNow.Date); break;
            case LeadWorkFilter.All: break;
            default: throw new ArgumentException("Invalid lead work filter.", nameof(workFilter));
        }
        sql.Append("ORDER BY l.updatedUtc DESC, l.id");
        using IScope scope = _workScopes.CreateScope();
        Page<InqivoLeadDto> rows = scope.Database.Page<InqivoLeadDto>(page, size, sql);
        scope.Complete();
        return new(rows.TotalItems, rows.Items);
    }

    public FormResult<InqivoContactDto> UpdateContact(FormSiteAccess access, Guid id, DateTime expectedUpdatedUtc,
        string displayName, string? email, string? phone)
    {
        CheckAccess(access);
        if (!ValidText(displayName, 200) || !ValidOptionalText(email, 254) || !ValidOptionalText(phone, 50)
            || expectedUpdatedUtc == default || id == Guid.Empty)
            return new(FormOperationStatus.Invalid);
        using IScope scope = _workScopes.CreateScope();
        if (!LockContact(scope, access, id))
            return new(FormOperationStatus.NotFound);
        var row = ReadContact(scope, access, id);
        if (row is null)
            return new(FormOperationStatus.NotFound);
        if (row.UpdatedUtc.Ticks != expectedUpdatedUtc.Ticks)
            return new(FormOperationStatus.Conflict);

        // Use the persisted timestamp as a concurrency token; advance by at least a representable
        // SQL Server datetime increment, and round-trip the stored value for the next request.
        DateTime now = DateTime.UtcNow;
        if (row.UpdatedUtc > DateTime.MaxValue.AddSeconds(-1))
            return new(FormOperationStatus.InvalidStoredDefinition);
        DateTime next = now > row.UpdatedUtc.AddMilliseconds(10) ? now : row.UpdatedUtc.AddMilliseconds(10);
        int updated = scope.Database.Execute($@"UPDATE {Contacts}
SET displayName = @0, email = @1, phone = @2, updatedUtc = @3 WHERE id = @4 AND siteRootKey = @5",
            displayName.Trim(), (object?)OptionalText(email) ?? DBNull.Value, (object?)OptionalText(phone) ?? DBNull.Value, next, id, access.SiteRootKey);
        if (updated != 1)
            return new(FormOperationStatus.Conflict);
        var saved = ReadContact(scope, access, id);
        if (saved is null)
            return new(FormOperationStatus.InvalidStoredDefinition);
        scope.Complete();
        return new(FormOperationStatus.Success, saved);
    }

    public FormResult<InqivoLeadDto> UpdateLead(FormSiteAccess access, Guid id, int expectedRevision,
        string displayName, Guid? contactId, LeadStatus status)
    {
        CheckAccess(access);
        if (!ValidText(displayName, 200) || contactId == Guid.Empty || id == Guid.Empty || expectedRevision < 1
            || !Enum.IsDefined(status))
            return new(FormOperationStatus.Invalid);
        using IScope scope = _workScopes.CreateScope();
        // Contact first: contact erasure cannot race a new attachment. No form lock is needed here.
        if (contactId is Guid contact && !LockContact(scope, access, contact))
            return new(FormOperationStatus.NotFound);
        if (!LockLead(scope, access, id))
            return new(FormOperationStatus.NotFound);

        var row = ReadLead(scope, access, id);
        if (row is null)
            return new(FormOperationStatus.NotFound);
        if (!ValidLead(row) || row.Revision == int.MaxValue)
            return new(FormOperationStatus.InvalidStoredDefinition);
        if (row.Revision != expectedRevision)
            return new(FormOperationStatus.Conflict);

        var leadOrigin = WorkflowLeadOriginStore.ByLead(scope, id);
        var contactOrigin = contactId is Guid ownerContact ? WorkflowLeadOriginStore.ByContact(scope, ownerContact) : null;
        if (leadOrigin is not null && (leadOrigin.SiteRootKey != access.SiteRootKey || contactId != leadOrigin.ContactId)
            || contactOrigin is not null && (contactOrigin.SiteRootKey != access.SiteRootKey || contactOrigin.LeadId != id))
            return new(FormOperationStatus.Conflict);

        int previous = row.Status;
        DateTime now = DateTime.UtcNow;
        int updated = scope.Database.Execute($@"UPDATE {Leads}
SET displayName = @0, contactId = @1, status = @2, revision = revision + 1, updatedUtc = @3
WHERE id = @4 AND siteRootKey = @5 AND revision = @6",
            displayName.Trim(), (object?)contactId ?? DBNull.Value, (int)status, now, id, access.SiteRootKey, expectedRevision);
        if (updated != 1)
            return new(FormOperationStatus.Conflict);
        row.DisplayName = displayName.Trim();
        row.ContactId = contactId;
        row.Status = (int)status;
        row.Revision++;
        row.UpdatedUtc = now;
        if (previous != row.Status)
            AppendActivity(scope, access, row, LeadActivityKind.StatusChanged, previous, now);
        scope.Complete();
        return new(FormOperationStatus.Success, row);
    }

    public FormResult<FormPage<LeadSubmissionRow>> ListAssociations(FormSiteAccess access, Guid leadId, int page, int size)
    {
        CheckAccess(access);
        using IScope scope = _workScopes.CreateScope();
        if (ReadLead(scope, access, leadId) is not { } lead || !ValidLead(lead))
            return new(FormOperationStatus.NotFound);
        var sql = new Sql($@"SELECT s.id AS SubmissionId, s.formId AS FormId, v.displayName AS FormName, s.acceptedUtc AS AcceptedUtc
FROM {Associations} a INNER JOIN {Submissions} s ON s.id = a.submissionId AND s.siteRootKey = a.siteRootKey
INNER JOIN {Forms} f ON f.id = s.formId AND f.siteRootKey = s.siteRootKey
INNER JOIN {Versions} v ON v.id = s.formVersionId AND v.formId = s.formId
INNER JOIN {Leads} l ON l.id = a.leadId AND l.siteRootKey = a.siteRootKey
WHERE a.leadId = @0 AND a.siteRootKey = @1 ORDER BY s.acceptedUtc DESC, s.id", leadId, access.SiteRootKey);
        Page<LeadSubmissionRow> rows = scope.Database.Page<LeadSubmissionRow>(page, size, sql);
        scope.Complete();
        return new(FormOperationStatus.Success, new(rows.TotalItems, rows.Items));
    }

    public FormOperationStatus UnlinkSubmission(FormSiteAccess access, Guid leadId, Guid formId, Guid submissionId)
    {
        CheckAccess(access);
        if (leadId == Guid.Empty || formId == Guid.Empty || submissionId == Guid.Empty)
            return FormOperationStatus.Invalid;
        using IScope scope = _workScopes.CreateScope();
        // Same order as link and submission erasure: form fence, then lead fence.
        int locked = scope.Database.Execute($"UPDATE {Forms} SET revision = revision WHERE id = @0 AND siteRootKey = @1",
            formId, access.SiteRootKey);
        if (locked != 1 || !LockLead(scope, access, leadId))
            return FormOperationStatus.NotFound;
        if (ReadLead(scope, access, leadId) is not { } lead || !ValidLead(lead))
            return FormOperationStatus.NotFound;
        int count = scope.Database.ExecuteScalar<int>($@"SELECT COUNT(*) FROM {Submissions} s
INNER JOIN {Forms} f ON f.id = s.formId AND f.siteRootKey = s.siteRootKey
INNER JOIN {Versions} v ON v.id = s.formVersionId AND v.formId = s.formId
WHERE s.id = @0 AND s.formId = @1 AND s.siteRootKey = @2", submissionId, formId, access.SiteRootKey);
        if (count != 1)
            return FormOperationStatus.NotFound;
        if (WorkflowLeadOriginStore.ByLead(scope, leadId) is not null || WorkflowLeadOriginStore.BySubmission(scope, submissionId) is not null)
            return FormOperationStatus.Conflict;
        int removed = scope.Database.Execute($"DELETE FROM {Associations} WHERE leadId = @0 AND siteRootKey = @1 AND submissionId = @2",
            leadId, access.SiteRootKey, submissionId);
        if (removed != 1)
            return FormOperationStatus.NotFound;
        scope.Complete();
        return FormOperationStatus.Success;
    }

    public FormOperationStatus DeleteLead(FormSiteAccess access, Guid id, int expectedRevision)
    {
        CheckAccess(access);
        if (id == Guid.Empty || expectedRevision < 1)
            return FormOperationStatus.Invalid;
        using IScope scope = _workScopes.CreateScope();
        if (!LockLead(scope, access, id))
            return FormOperationStatus.NotFound;
        var row = ReadLead(scope, access, id);
        if (row is null)
            return FormOperationStatus.NotFound;
        if (row.Revision != expectedRevision)
            return FormOperationStatus.Conflict;

        // Verified owner; remove only dependent identity links and operational activity.
        // The lead fence serializes against linking and status updates. No submission or contact is deleted.
        scope.Database.Execute($"DELETE FROM {Notes} WHERE leadId = @0", id);
        scope.Database.Execute($"DELETE FROM {Work} WHERE leadId = @0", id);
        scope.Database.Execute($"DELETE FROM {Associations} WHERE leadId = @0", id);
        scope.Database.Execute($"DELETE FROM {Activity} WHERE leadId = @0", id);
        if (scope.Database.Execute($"DELETE FROM {Leads} WHERE id = @0 AND siteRootKey = @1", id, access.SiteRootKey) != 1)
            return FormOperationStatus.Conflict;
        AppendErasure(scope, access, LeadErasureKind.Lead);
        scope.Complete();
        return FormOperationStatus.Success;
    }

    public FormOperationStatus DeleteContact(FormSiteAccess access, Guid id, DateTime expectedUpdatedUtc)
    {
        CheckAccess(access);
        if (id == Guid.Empty || expectedUpdatedUtc == default)
            return FormOperationStatus.Invalid;
        using IScope scope = _workScopes.CreateScope();
        if (!LockContact(scope, access, id))
            return FormOperationStatus.NotFound;
        var contact = ReadContact(scope, access, id);
        if (contact is null)
            return FormOperationStatus.NotFound;
        if (contact.UpdatedUtc.Ticks != expectedUpdatedUtc.Ticks ||
            scope.Database.ExecuteScalar<int>($"SELECT COUNT(*) FROM {Leads} WHERE contactId = @0", id) != 0)
            return FormOperationStatus.Conflict;
        if (scope.Database.Execute($"DELETE FROM {Contacts} WHERE id = @0 AND siteRootKey = @1", id, access.SiteRootKey) != 1)
            return FormOperationStatus.Conflict;
        AppendErasure(scope, access, LeadErasureKind.Contact);
        scope.Complete();
        return FormOperationStatus.Success;
    }

    private static bool LockContact(IScope scope, FormSiteAccess access, Guid id) =>
        scope.Database.Execute($"UPDATE {Contacts} SET updatedUtc = updatedUtc WHERE id = @0 AND siteRootKey = @1", id, access.SiteRootKey) == 1;

    private static bool LockLead(IScope scope, FormSiteAccess access, Guid id) =>
        scope.Database.Execute($"UPDATE {Leads} SET revision = revision WHERE id = @0 AND siteRootKey = @1", id, access.SiteRootKey) == 1;

    private static string SearchPattern(string value) =>
        "%" + value.Replace("~", "~~", StringComparison.Ordinal).Replace("%", "~%", StringComparison.Ordinal)
            .Replace("_", "~_", StringComparison.Ordinal).Replace("[", "~[", StringComparison.Ordinal) + "%";
}

internal sealed class LeadSubmissionRow
{
    public Guid SubmissionId { get; set; }
    public Guid FormId { get; set; }
    public string FormName { get; set; } = string.Empty;
    public DateTime AcceptedUtc { get; set; }
}
