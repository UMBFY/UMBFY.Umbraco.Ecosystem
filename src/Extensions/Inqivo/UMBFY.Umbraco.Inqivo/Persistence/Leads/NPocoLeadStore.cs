using NPoco;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Domain.Leads;
using UMBFY.Umbraco.Inqivo.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Inqivo.Persistence.Leads;

/// <summary>
/// Internal persistence only. Callers must supply authorized, server-resolved site and actor access.
/// No management endpoint, automatic extraction, merging, workflow action or scheduled job calls this store.
/// </summary>
internal sealed class NPocoLeadStore(IScopeProvider scopeProvider)
{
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
        using IScope scope = scopeProvider.CreateScope();
        // Deliberately no unique email or phone key, lookup, merge or copied submission values.
        scope.Database.Insert(row);
        scope.Complete();
        return new(FormOperationStatus.Success, row);
    }

    public FormResult<InqivoContactDto> GetContact(FormSiteAccess access, Guid contactId)
    {
        CheckAccess(access);
        using IScope scope = scopeProvider.CreateScope();
        InqivoContactDto? row = ReadContact(scope, access, contactId);
        scope.Complete();
        return row is null ? new(FormOperationStatus.NotFound) : new(FormOperationStatus.Success, row);
    }

    public FormResult<InqivoLeadDto> CreateLead(FormSiteAccess access, string displayName, Guid? contactId = null)
    {
        CheckAccess(access);
        if (!ValidText(displayName, 200) || contactId == Guid.Empty)
            return new(FormOperationStatus.Invalid);

        using IScope scope = scopeProvider.CreateScope();
        if (contactId is Guid contact && ReadContact(scope, access, contact) is null)
            return new(FormOperationStatus.NotFound);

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
        using IScope scope = scopeProvider.CreateScope();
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

        using IScope scope = scopeProvider.CreateScope();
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

        using IScope scope = scopeProvider.CreateScope();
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
        InqivoLeadDto? lead = ReadLead(scope, access, leadId);
        if (count != 1 || lead is null)
            return FormOperationStatus.NotFound;
        if (!ValidLead(lead))
            return FormOperationStatus.InvalidStoredDefinition;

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

        using IScope scope = scopeProvider.CreateScope();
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

    private static InqivoContactDto? ReadContact(IScope scope, FormSiteAccess access, Guid contactId) =>
        scope.Database.FirstOrDefault<InqivoContactDto>(
            new Sql($"SELECT * FROM {Contacts} WHERE id = @0 AND siteRootKey = @1", contactId, access.SiteRootKey));

    private static InqivoLeadDto? ReadLead(IScope scope, FormSiteAccess access, Guid leadId) =>
        scope.Database.FirstOrDefault<InqivoLeadDto>(
            new Sql($@"SELECT l.* FROM {Leads} l LEFT JOIN {Contacts} c ON c.id = l.contactId AND c.siteRootKey = l.siteRootKey
WHERE l.id = @0 AND l.siteRootKey = @1 AND (l.contactId IS NULL OR c.id IS NOT NULL)", leadId, access.SiteRootKey));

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
}
