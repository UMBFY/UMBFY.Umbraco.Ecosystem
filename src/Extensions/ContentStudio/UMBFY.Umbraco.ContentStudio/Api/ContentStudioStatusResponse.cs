namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>Public, non-sensitive package identity shown on the Content Studio dashboard.</summary>
public sealed record ContentStudioStatusResponse(string PackageId, string Name, string Version)
{
    public static ContentStudioStatusResponse From(IContentStudioModule module)
    {
        ArgumentNullException.ThrowIfNull(module);
        return new ContentStudioStatusResponse(module.PackageId, ContentStudioConstants.PackageName, module.Version);
    }
}
