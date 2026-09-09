using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.WhereUsed;

public sealed class UmbracoEntityKeyLookupCompatibilityTests
{
    [Fact]
    public void WhereUsedSourceResolver_DoesNotCall_IContentService_GetByIds_Guid()
    {
        var source = File.ReadAllText(Path.Combine(
            FindRepoRoot(),
            "src/Extensions/ContentGuard/UMBFY.Umbraco.ContentGuard/WhereUsed/WhereUsedSourceResolver.cs"));

        Assert.DoesNotContain("_contentService.GetByIds", source, StringComparison.Ordinal);
        Assert.Contains("UmbracoEntityKeyLookup.GetContentByKeys", source, StringComparison.Ordinal);
        Assert.Contains("UmbracoEntityKeyLookup.GetContentByKey", source, StringComparison.Ordinal);
    }

    [Fact]
    public void ContentKeyLookup_Uses_IContentServiceBase_GetById()
    {
        var source = File.ReadAllText(Path.Combine(
            FindRepoRoot(),
            "src/Extensions/ContentGuard/UMBFY.Umbraco.ContentGuard/WhereUsed/UmbracoEntityKeyLookup.cs"));

        Assert.Contains("IContentServiceBase<IContent> service = contentService", source, StringComparison.Ordinal);
        Assert.Contains("IContentServiceBase<IMedia> service = mediaService", source, StringComparison.Ordinal);
        Assert.Contains("service.GetById(key)", source, StringComparison.Ordinal);
        Assert.DoesNotContain("contentService.GetByIds", source, StringComparison.Ordinal);
    }

    [Fact]
    public void HelperType_IsPresentInAssembly()
    {
        Assert.NotNull(typeof(WhereUsedSourceResolver).Assembly.GetType(
            "UMBFY.Umbraco.ContentGuard.WhereUsed.UmbracoEntityKeyLookup"));
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "UMBFY.Umbraco.Ecosystem.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repo root not found.");
    }
}
