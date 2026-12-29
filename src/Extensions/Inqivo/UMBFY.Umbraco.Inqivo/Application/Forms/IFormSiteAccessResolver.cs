namespace UMBFY.Umbraco.Inqivo.Application.Forms;

internal interface IFormSiteAccessResolver
{
    Task<FormSiteAccess?> ResolveAsync(Guid siteRootKey, CancellationToken cancellationToken = default);
}
