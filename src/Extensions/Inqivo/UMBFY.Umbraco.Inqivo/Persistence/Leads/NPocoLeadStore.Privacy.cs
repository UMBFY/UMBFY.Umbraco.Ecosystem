using System.Net.Mail;
using NPoco;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Inqivo.Persistence.Leads;

internal sealed record LeadPrivacyQuery(Guid? RecordId, string? Email)
{
    public override string ToString() => nameof(LeadPrivacyQuery);

    internal bool IsValid() => RecordId is Guid id
        ? id != Guid.Empty && Email is null
        : Email is { Length: > 0 and <= 254 } email
            && !email.Any(c => char.IsControl(c) || char.IsWhiteSpace(c))
            && MailAddress.TryCreate(email, out var address)
            && string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase);
}

internal sealed record LeadPrivacyMatch(string Kind, Guid Id, DateTime? ExpectedUpdatedUtc, int? ExpectedRevision, Guid? LeadId = null);
internal sealed record LeadPrivacyResult(IReadOnlyList<LeadPrivacyMatch> Items, bool Truncated);

internal sealed partial class NPocoLeadStore
{
    private const int PrivacyLimit = 25;

    // Only identity and concurrency tokens are returned. Email equality never uses LIKE;
    // recheck in managed code because a database collation may equate different addresses.
    public FormResult<LeadPrivacyResult> LookupPrivacy(FormSiteAccess access, LeadPrivacyQuery query)
    {
        CheckAccess(access);
        if (!query.IsValid())
            return new(FormOperationStatus.Invalid);

        using IScope scope = _workScopes.CreateScope();
        var matches = new List<LeadPrivacyMatch>();
        bool truncated = false;
        if (query.RecordId is Guid id)
        {
            var contact = scope.Database.FirstOrDefault<PrivacyContactRow>(new Sql(
                $"SELECT id, updatedUtc FROM {Contacts} WHERE siteRootKey = @0 AND id = @1", access.SiteRootKey, id));
            if (contact is not null)
            {
                var linked = scope.Database.Page<PrivacyLeadRow>(1, PrivacyLimit, new Sql(
                    $"SELECT id, revision FROM {Leads} WHERE siteRootKey = @0 AND contactId = @1 ORDER BY id", access.SiteRootKey, id));
                matches.AddRange(linked.Items.Select(LeadMatch));
                truncated = linked.TotalItems > PrivacyLimit;
                matches.Add(ContactMatch(contact));
            }
            var lead = scope.Database.FirstOrDefault<PrivacyLeadRow>(new Sql(
                $"SELECT id, revision FROM {Leads} WHERE siteRootKey = @0 AND id = @1", access.SiteRootKey, id));
            if (lead is not null && !matches.Any(m => m.Kind == "lead" && m.Id == lead.Id))
                matches.Add(LeadMatch(lead));
            var note = scope.Database.FirstOrDefault<PrivacyNoteRow>(new Sql(
                $@"SELECT n.id, n.leadId, l.revision FROM {Notes} n
INNER JOIN {Leads} l ON l.id = n.leadId AND l.siteRootKey = n.siteRootKey
WHERE n.siteRootKey = @0 AND n.id = @1", access.SiteRootKey, id));
            if (note is not null)
                matches.Add(new("note", note.Id, null, note.Revision, note.LeadId));
        }
        else
        {
            var contacts = scope.Database.Page<PrivacyContactRow>(1, PrivacyLimit, new Sql(
                $"SELECT id, updatedUtc, email FROM {Contacts} WHERE siteRootKey = @0 AND LOWER(email) = LOWER(@1) ORDER BY id",
                access.SiteRootKey, query.Email));
            var leads = scope.Database.Page<PrivacyLeadRow>(1, PrivacyLimit, new Sql(
                $@"SELECT l.id, l.revision, c.email FROM {Leads} l
INNER JOIN {Contacts} c ON c.id = l.contactId AND c.siteRootKey = l.siteRootKey
WHERE l.siteRootKey = @0 AND LOWER(c.email) = LOWER(@1) ORDER BY l.id", access.SiteRootKey, query.Email));
            matches.AddRange(leads.Items.Where(row => string.Equals(row.Email, query.Email, StringComparison.OrdinalIgnoreCase)).Select(LeadMatch));
            matches.AddRange(contacts.Items.Where(row => string.Equals(row.Email, query.Email, StringComparison.OrdinalIgnoreCase)).Select(ContactMatch));
            truncated = contacts.TotalItems > PrivacyLimit || leads.TotalItems > PrivacyLimit;
        }
        scope.Complete();
        return new(FormOperationStatus.Success, new(matches, truncated));
    }

    private static LeadPrivacyMatch ContactMatch(PrivacyContactRow row) =>
        new("contact", row.Id, DateTime.SpecifyKind(row.UpdatedUtc, DateTimeKind.Utc), null);

    private static LeadPrivacyMatch LeadMatch(PrivacyLeadRow row) => new("lead", row.Id, null, row.Revision);

    internal sealed class PrivacyContactRow
    {
        public Guid Id { get; set; }
        public DateTime UpdatedUtc { get; set; }
        public string? Email { get; set; }
    }

    internal sealed class PrivacyLeadRow
    {
        public Guid Id { get; set; }
        public int Revision { get; set; }
        public string? Email { get; set; }
    }

    internal sealed class PrivacyNoteRow
    {
        public Guid Id { get; set; }
        public Guid LeadId { get; set; }
        public int Revision { get; set; }
    }
}
