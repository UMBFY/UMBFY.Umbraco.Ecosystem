using UMBFY.Umbraco.Inqivo.Domain.Forms;

namespace UMBFY.Umbraco.Inqivo.Application.Submissions;

internal sealed record PublicFormPublication(Guid FormId, Guid VersionId, string DisplayName, FormDefinition Definition);

internal interface IPublicFormReader
{
    PublicFormPublication? Read(SubmissionSite site, Guid formId);
}
