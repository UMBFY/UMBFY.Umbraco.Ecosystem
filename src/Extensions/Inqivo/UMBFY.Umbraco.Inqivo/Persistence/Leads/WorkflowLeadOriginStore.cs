using NPoco;
using UMBFY.Umbraco.Inqivo.Domain.Leads;
using UMBFY.Umbraco.Inqivo.Domain.Workflows;
using UMBFY.Umbraco.Inqivo.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Inqivo.Persistence.Leads;

/// <summary>All creation/erasure calls require the caller's verified source form write fence and transaction.
/// Origin rows also serve as durable tombstones for manually deleted generated records.</summary>
internal static class WorkflowLeadOriginStore
{
    private const string Origins = InqivoPersistenceConstants.WorkflowLeadOriginTableName;
    private const string Contacts = InqivoPersistenceConstants.ContactTableName;
    private const string Leads = InqivoPersistenceConstants.LeadTableName;
    private const string Associations = InqivoPersistenceConstants.LeadSubmissionTableName;
    private const string Activity = InqivoPersistenceConstants.LeadActivityTableName;
    private const string Work = InqivoPersistenceConstants.LeadWorkTableName;
    private const string Notes = InqivoPersistenceConstants.LeadNoteTableName;

    internal static InqivoWorkflowLeadOriginDto? BySubmission(IScope scope, Guid id) =>
        scope.Database.FirstOrDefault<InqivoWorkflowLeadOriginDto>(new Sql($"SELECT * FROM {Origins} WHERE submissionId = @0", id));
    internal static InqivoWorkflowLeadOriginDto? ByLead(IScope scope, Guid id) =>
        scope.Database.FirstOrDefault<InqivoWorkflowLeadOriginDto>(new Sql($"SELECT * FROM {Origins} WHERE leadId = @0", id));
    internal static InqivoWorkflowLeadOriginDto? ByContact(IScope scope, Guid id) =>
        scope.Database.FirstOrDefault<InqivoWorkflowLeadOriginDto>(new Sql($"SELECT * FROM {Origins} WHERE contactId = @0", id));

    private static bool Valid(InqivoWorkflowLeadOriginDto origin, Guid root, Guid source) =>
        origin.Id != Guid.Empty && origin.SiteRootKey == root && root != Guid.Empty && origin.SubmissionId == source
        && source != Guid.Empty && origin.ContactId != Guid.Empty && origin.LeadId != Guid.Empty;

    /// <summary>No matching or merging; at most one generated pair per submission, even for repeat actions or retries.</summary>
    internal static bool Create(IScope scope, Guid root, Guid source, WorkflowLeadValues? values, DateTime now)
    {
        InqivoWorkflowLeadOriginDto? prior = BySubmission(scope, source);
        if (prior is not null)
            return Valid(prior, root, source); // Never recreate manually erased records.
        if (values is null)
            return false;
        // A manually linked record is not ours to update or replace.
        if (scope.Database.ExecuteScalar<int>($"SELECT COUNT(*) FROM {Associations} WHERE submissionId = @0", source) != 0)
            return false;
        Guid contactId = Guid.NewGuid(), leadId = Guid.NewGuid();
        scope.Database.Insert(new InqivoContactDto
        {
            Id = contactId, SiteRootKey = root, DisplayName = values.Name, Email = values.Email,
            Phone = values.Telephone, CreatedUtc = now, UpdatedUtc = now,
        });
        scope.Database.Insert(new InqivoLeadDto
        {
            Id = leadId, SiteRootKey = root, ContactId = contactId, DisplayName = values.Name,
            Status = (int)LeadStatus.New, Revision = 1, CreatedUtc = now, UpdatedUtc = now,
        });
        scope.Database.Insert(new InqivoLeadSubmissionDto
        {
            Id = Guid.NewGuid(), SiteRootKey = root, LeadId = leadId, SubmissionId = source,
        });
        scope.Database.Insert(new InqivoLeadActivityDto
        {
            Id = Guid.NewGuid(), SiteRootKey = root, LeadId = leadId, ActorKey = Guid.Empty,
            Kind = (int)LeadActivityKind.WorkflowCreated, Revision = 1, CurrentStatus = (int)LeadStatus.New, OccurredUtc = now,
        });
        scope.Database.Insert(new InqivoWorkflowLeadOriginDto
        {
            Id = Guid.NewGuid(), SiteRootKey = root, SubmissionId = source, ContactId = contactId, LeadId = leadId,
        });
        return true;
    }

    /// <summary>Erase source-owned records and dependent work in the original submission transaction.
    /// Contact then lead fence matches the interactive update order. Missing rows were manually erased.
    /// Fail closed on scope/association inconsistency, never erase an independent contact or lead.</summary>
    internal static bool Erase(IScope scope, Guid root, Guid source)
    {
        InqivoWorkflowLeadOriginDto? origin = BySubmission(scope, source);
        if (origin is null)
            return true;
        if (!Valid(origin, root, source))
            return false;
        int contactLocked = scope.Database.Execute($"UPDATE {Contacts} SET updatedUtc = updatedUtc WHERE id = @0 AND siteRootKey = @1", origin.ContactId, root);
        int leadLocked = scope.Database.Execute($"UPDATE {Leads} SET revision = revision WHERE id = @0 AND siteRootKey = @1", origin.LeadId, root);
        if (contactLocked == 0 && scope.Database.ExecuteScalar<int>($"SELECT COUNT(*) FROM {Contacts} WHERE id = @0", origin.ContactId) != 0
            || leadLocked == 0 && scope.Database.ExecuteScalar<int>($"SELECT COUNT(*) FROM {Leads} WHERE id = @0", origin.LeadId) != 0)
            return false;
        if (leadLocked == 1)
        {
            InqivoLeadDto? lead = scope.Database.FirstOrDefault<InqivoLeadDto>(new Sql($"SELECT * FROM {Leads} WHERE id = @0 AND siteRootKey = @1", origin.LeadId, root));
            if (lead is null || lead.ContactId != origin.ContactId || contactLocked != 1)
                return false;
            // A live generated lead must retain its original link and explicit system-generated
            // creation event. A corrupt origin pointing at an independent pair is not authority to erase it.
            if (scope.Database.ExecuteScalar<int>($"SELECT COUNT(*) FROM {Associations} WHERE leadId = @0 AND submissionId = @1 AND siteRootKey = @2", origin.LeadId, source, root) != 1
                || scope.Database.ExecuteScalar<int>($"SELECT COUNT(*) FROM {Associations} WHERE leadId = @0 AND (submissionId <> @1 OR siteRootKey <> @2)", origin.LeadId, source, root) != 0
                || scope.Database.ExecuteScalar<int>($"SELECT COUNT(*) FROM {Activity} WHERE leadId = @0 AND siteRootKey = @1 AND revision = 1 AND kind = @2 AND actorKey = @3",
                    origin.LeadId, root, (int)LeadActivityKind.WorkflowCreated, Guid.Empty) != 1)
                return false;
        }
        if (scope.Database.ExecuteScalar<int>($"SELECT COUNT(*) FROM {Leads} WHERE contactId = @0 AND id <> @1", origin.ContactId, origin.LeadId) != 0)
            return false;
        // The known generated lead owns all its work/notes/activity; scope mismatch is corruption.
        if (leadLocked == 1)
        {
            foreach (string table in new[] { Notes, Work, Associations, Activity })
            {
                if (scope.Database.ExecuteScalar<int>($"SELECT COUNT(*) FROM {table} WHERE leadId = @0 AND siteRootKey <> @1", origin.LeadId, root) != 0)
                    return false;
            }
            foreach (string table in new[] { Notes, Work, Associations, Activity })
                scope.Database.Execute($"DELETE FROM {table} WHERE leadId = @0 AND siteRootKey = @1", origin.LeadId, root);
            if (scope.Database.Execute($"DELETE FROM {Leads} WHERE id = @0 AND siteRootKey = @1", origin.LeadId, root) != 1)
                return false;
        }
        if (contactLocked == 1 && scope.Database.Execute($"DELETE FROM {Contacts} WHERE id = @0 AND siteRootKey = @1", origin.ContactId, root) != 1)
            return false;
        return scope.Database.Execute($"DELETE FROM {Origins} WHERE id = @0 AND siteRootKey = @1 AND submissionId = @2", origin.Id, root, source) == 1;
    }
}
