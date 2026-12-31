using NPoco;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Domain.Leads;
using UMBFY.Umbraco.Inqivo.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Inqivo.Persistence.Leads;

internal sealed partial class NPocoLeadStore
{
    private const string Work = InqivoPersistenceConstants.LeadWorkTableName;
    private const string Notes = InqivoPersistenceConstants.LeadNoteTableName;
    private const string Erasures = InqivoPersistenceConstants.LeadErasureTableName;

    public FormResult<InqivoLeadWorkDto> GetWork(FormSiteAccess access, Guid leadId)
    {
        CheckAccess(access);
        using IScope scope = _workScopes.CreateScope();
        if (ReadLead(scope, access, leadId) is not { } lead || !ValidLead(lead))
            return new(FormOperationStatus.NotFound);
        var row = ReadWork(scope, access, leadId);
        scope.Complete();
        return new(FormOperationStatus.Success, row ?? new() { LeadId = leadId, SiteRootKey = access.SiteRootKey });
    }

    public FormResult<InqivoLeadDto> Assign(FormSiteAccess access, Guid leadId, int revision, Guid? userKey)
    {
        if (userKey == Guid.Empty)
            return new(FormOperationStatus.Invalid);
        return EditWork(access, leadId, revision, LeadActivityKind.AssignmentChanged, row =>
        {
            if (row.AssignedUserKey == userKey) return false;
            row.AssignedUserKey = userKey;
            return true;
        });
    }

    public FormResult<InqivoLeadDto> SetFollowUp(FormSiteAccess access, Guid leadId, int revision, DateOnly? due)
    {
        if (due is { Year: < 1900 or > 9998 })
            return new(FormOperationStatus.Invalid);
        DateTime? utc = due?.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        return EditWork(access, leadId, revision, LeadActivityKind.FollowUpChanged, row =>
        {
            if (row.FollowUpDueUtc == utc) return false;
            row.FollowUpDueUtc = utc;
            return true;
        });
    }

    private FormResult<InqivoLeadDto> EditWork(FormSiteAccess access, Guid leadId, int revision,
        LeadActivityKind kind, Func<InqivoLeadWorkDto, bool> edit)
    {
        CheckAccess(access);
        using IScope scope = _workScopes.CreateScope();
        var result = LockForEdit(scope, access, leadId, revision);
        if (result.Value is not { } lead) return result;
        var row = ReadWork(scope, access, leadId);
        bool insert = row is null;
        row ??= new() { Id = Guid.NewGuid(), LeadId = leadId, SiteRootKey = access.SiteRootKey };
        if (edit(row))
        {
            if (insert) scope.Database.Insert(row);
            else if (scope.Database.Update(row) != 1) return new(FormOperationStatus.Conflict);
            if (!Advance(scope, access, lead, kind)) return new(FormOperationStatus.Conflict);
        }
        scope.Complete();
        return new(FormOperationStatus.Success, lead);
    }

    public FormResult<FormPage<InqivoLeadNoteDto>> ListNotes(FormSiteAccess access, Guid leadId, int page, int size)
    {
        CheckAccess(access);
        using IScope scope = _workScopes.CreateScope();
        if (ReadLead(scope, access, leadId) is not { } lead || !ValidLead(lead))
            return new(FormOperationStatus.NotFound);
        var rows = scope.Database.Page<InqivoLeadNoteDto>(page, size, new Sql(
            $"SELECT * FROM {Notes} WHERE siteRootKey = @0 AND leadId = @1 ORDER BY createdUtc DESC, id", access.SiteRootKey, leadId));
        scope.Complete();
        return new(FormOperationStatus.Success, new(rows.TotalItems, rows.Items));
    }

    public FormResult<InqivoLeadDto> AddNote(FormSiteAccess access, Guid leadId, int revision, string body)
    {
        CheckAccess(access);
        if (string.IsNullOrWhiteSpace(body) || body.Length > 2000 ||
            body.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t')))
            return new(FormOperationStatus.Invalid);
        using IScope scope = _workScopes.CreateScope();
        var result = LockForEdit(scope, access, leadId, revision);
        if (result.Value is not { } lead) return result;
        scope.Database.Insert(new InqivoLeadNoteDto
        {
            Id = Guid.NewGuid(), SiteRootKey = access.SiteRootKey, LeadId = leadId,
            ActorKey = access.ActorKey, Body = body.Trim(), CreatedUtc = DateTime.UtcNow,
        });
        if (!Advance(scope, access, lead, LeadActivityKind.NoteAdded)) return new(FormOperationStatus.Conflict);
        scope.Complete();
        return new(FormOperationStatus.Success, lead);
    }

    public FormResult<InqivoLeadDto> DeleteNote(FormSiteAccess access, Guid leadId, Guid noteId, int revision)
    {
        CheckAccess(access);
        if (noteId == Guid.Empty) return new(FormOperationStatus.Invalid);
        using IScope scope = _workScopes.CreateScope();
        var result = LockForEdit(scope, access, leadId, revision);
        if (result.Value is not { } lead) return result;
        if (scope.Database.Execute($"DELETE FROM {Notes} WHERE id = @0 AND siteRootKey = @1 AND leadId = @2",
            noteId, access.SiteRootKey, leadId) != 1)
            return new(FormOperationStatus.NotFound);
        if (!Advance(scope, access, lead, LeadActivityKind.NoteRemoved)) return new(FormOperationStatus.Conflict);
        AppendErasure(scope, access, LeadErasureKind.Note);
        scope.Complete();
        return new(FormOperationStatus.Success, lead);
    }

    public FormPage<InqivoLeadErasureDto> ErasureHistory(FormSiteAccess access, int page, int size)
    {
        CheckAccess(access);
        using IScope scope = _workScopes.CreateScope();
        var rows = scope.Database.Page<InqivoLeadErasureDto>(page, size, new Sql(
            $"SELECT * FROM {Erasures} WHERE siteRootKey = @0 ORDER BY occurredUtc DESC, id", access.SiteRootKey));
        scope.Complete();
        return new(rows.TotalItems, rows.Items);
    }

    private static InqivoLeadWorkDto? ReadWork(IScope scope, FormSiteAccess access, Guid leadId) =>
        scope.Database.FirstOrDefault<InqivoLeadWorkDto>(new Sql(
            $"SELECT * FROM {Work} WHERE siteRootKey = @0 AND leadId = @1", access.SiteRootKey, leadId));

    private static FormResult<InqivoLeadDto> LockForEdit(IScope scope, FormSiteAccess access, Guid id, int revision)
    {
        if (id == Guid.Empty || revision < 1) return new(FormOperationStatus.Invalid);
        if (!LockLead(scope, access, id)) return new(FormOperationStatus.NotFound);
        var lead = ReadLead(scope, access, id);
        if (lead is null || !ValidLead(lead) || lead.Revision == int.MaxValue)
            return new(FormOperationStatus.InvalidStoredDefinition);
        return lead.Revision == revision ? new(FormOperationStatus.Success, lead) : new(FormOperationStatus.Conflict);
    }

    private static bool Advance(IScope scope, FormSiteAccess access, InqivoLeadDto lead, LeadActivityKind kind)
    {
        DateTime now = DateTime.UtcNow;
        if (scope.Database.Execute($"UPDATE {Leads} SET revision = revision + 1, updatedUtc = @0 WHERE id = @1 AND siteRootKey = @2 AND revision = @3",
            now, lead.Id, access.SiteRootKey, lead.Revision) != 1) return false;
        lead.Revision++;
        lead.UpdatedUtc = now;
        AppendActivity(scope, access, lead, kind, null, now);
        return true;
    }

    private static void AppendErasure(IScope scope, FormSiteAccess access, LeadErasureKind kind)
    {
        var now = DateTime.UtcNow;
        scope.Database.Insert(new InqivoLeadErasureDto
        {
            Id = Guid.NewGuid(), SiteRootKey = access.SiteRootKey, ActorKey = access.ActorKey,
            Kind = (int)kind, OccurredUtc = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerSecond)),
        });
    }
}
