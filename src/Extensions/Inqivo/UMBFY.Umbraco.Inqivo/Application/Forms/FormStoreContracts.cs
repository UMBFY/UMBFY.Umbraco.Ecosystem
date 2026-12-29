using UMBFY.Umbraco.Inqivo.Domain.Forms;

namespace UMBFY.Umbraco.Inqivo.Application.Forms;

/// <summary>Server-resolved resource scope and actor; never obtained from a form request payload.</summary>
internal sealed record FormSiteAccess(Guid SiteRootKey, Guid ActorKey);

internal enum FormOperationStatus
{
    Success,
    Forbidden,
    NotFound,
    Invalid,
    Conflict,
    Archived,
    InvalidStoredDefinition,
}

internal sealed record FormSummary(
    Guid Id, Guid SiteRootKey, string DisplayName, int Revision, int? PublishedVersionNumber,
    DateTime CreatedUtc, DateTime UpdatedUtc, DateTime? ArchivedUtc);

internal sealed record FormDraft(FormSummary Summary, FormDefinition Definition);

internal sealed record FormVersionSummary(Guid Id, int Number, string DisplayName, DateTime PublishedUtc, Guid PublishedBy);

internal sealed record FormVersion(FormVersionSummary Summary, FormDefinition Definition);

internal sealed record FormPage<T>(long Total, IReadOnlyList<T> Items);

internal sealed record FormResult<T>(FormOperationStatus Status, T? Value = null, IReadOnlyList<FormValidationIssue>? Issues = null) where T : class;

/// <summary>Only the internal application layer uses this scoped persistence contract.</summary>
internal interface IFormStore
{
    FormPage<FormSummary> List(FormSiteAccess access, int page, int pageSize);
    FormResult<FormDraft> GetDraft(FormSiteAccess access, Guid formId);
    FormResult<FormDraft> Create(FormSiteAccess access, string displayName, FormDefinition definition);
    FormResult<FormDraft> SaveDraft(FormSiteAccess access, Guid formId, int expectedRevision, string displayName, FormDefinition definition);
    FormResult<FormDraft> Publish(FormSiteAccess access, Guid formId, int expectedRevision);
    FormResult<FormDraft> Archive(FormSiteAccess access, Guid formId, int expectedRevision);
    FormPage<FormVersionSummary> ListVersions(FormSiteAccess access, Guid formId, int page, int pageSize);
    FormResult<FormVersion> GetVersion(FormSiteAccess access, Guid formId, int number);
}
