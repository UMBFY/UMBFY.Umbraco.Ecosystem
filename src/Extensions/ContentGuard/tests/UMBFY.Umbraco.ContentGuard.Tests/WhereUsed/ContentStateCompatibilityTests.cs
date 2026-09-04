using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.WhereUsed;

public sealed class ContentStateCompatibilityTests
{
    [Fact]
    public void UmbracoAccessor_BindsPublishedAndCultures_AgainstCompileHost()
    {
        var accessor = new UmbracoContentStateAccessor();
        Assert.True(
            accessor.PublishedApiBound,
            "Published must bind via the runtime IContent interface graph on the compile host.");
        Assert.True(
            accessor.PublishedCulturesApiBound,
            "PublishedCultures must bind via the runtime IContent interface graph on the compile host.");
    }

    [Fact]
    public void WhereUsedSourceResolver_DoesNotCall_VersionSensitive_IContent_Members()
    {
        var source = File.ReadAllText(Path.Combine(
            FindRepoRoot(),
            "src/Extensions/ContentGuard/UMBFY.Umbraco.ContentGuard/WhereUsed/WhereUsedSourceResolver.cs"));

        Assert.DoesNotContain("content.PublishedCultures", source, StringComparison.Ordinal);
        Assert.DoesNotContain("content.AvailableCultures", source, StringComparison.Ordinal);
        Assert.DoesNotContain("content.Published", source, StringComparison.Ordinal);
        Assert.Contains("_contentState.IsPublished", source, StringComparison.Ordinal);
        Assert.Contains("_contentState.GetPublishedCultures", source, StringComparison.Ordinal);
        Assert.Contains("_contentState.GetAvailableCultures", source, StringComparison.Ordinal);
    }

    [Fact]
    public void PackagedAssembly_HasNoCompileTime_Moved_IContent_MemberRefs()
    {
        var assemblyPath = typeof(WhereUsedSourceResolver).Assembly.Location;
        using var stream = File.OpenRead(assemblyPath);
        using var pe = new PEReader(stream);
        var md = pe.GetMetadataReader();

        // Members that moved from IContent (U17) to IPublishableContentBase (U18).
        var banned = new HashSet<string>(StringComparer.Ordinal)
        {
            "get_Published",
            "get_PublishedCultures",
            "IsCulturePublished",
            "get_Edited",
            "get_EditedCultures",
            "get_PublishCultureInfos",
            "get_PublishedState",
        };

        var offenders = new List<string>();
        foreach (var handle in md.MemberReferences)
        {
            var mr = md.GetMemberReference(handle);
            var name = md.GetString(mr.Name);
            if (!banned.Contains(name))
                continue;

            var parent = ParentName(md, mr.Parent);
            if (parent.Contains("Umbraco.Cms.Core.Models", StringComparison.Ordinal))
                offenders.Add($"{parent}::{name}");
        }

        Assert.True(
            offenders.Count == 0,
            "Assembly must not embed Umbraco publish/culture MemberRefs that differ across U17/U18: "
            + string.Join(", ", offenders));
    }

    [Fact]
    public void AvailableCultures_MayBind_To_IContentBase()
    {
        // IContentBase.AvailableCultures is ABI-stable on U17 and U18; direct use is allowed.
        var assemblyPath = typeof(UmbracoContentStateAccessor).Assembly.Location;
        using var stream = File.OpenRead(assemblyPath);
        using var pe = new PEReader(stream);
        var md = pe.GetMetadataReader();

        var found = false;
        foreach (var handle in md.MemberReferences)
        {
            var mr = md.GetMemberReference(handle);
            if (md.GetString(mr.Name) != "get_AvailableCultures")
                continue;
            var parent = ParentName(md, mr.Parent);
            if (parent.Contains("IContentBase", StringComparison.Ordinal))
                found = true;
            Assert.DoesNotContain("IContent::", parent + "::", StringComparison.Ordinal);
        }

        Assert.True(found, "Expected IContentBase.get_AvailableCultures MemberRef.");
    }

    [Fact]
    public void FixedContentStateAccessor_ProjectsConfiguredState()
    {
        var accessor = new FixedContentStateAccessor(
            published: false,
            available: ["en-US", "ar-SA"],
            publishedCultures: ["en-US"]);

        // Fixed double ignores the content instance; only configured projection matters.
        Assert.False(accessor.IsPublished(null!));
        Assert.Equal(2, accessor.GetAvailableCultures(null!).Count);
        Assert.True(accessor.IsCulturePublished(null!, "en-US"));
        Assert.False(accessor.IsCulturePublished(null!, "ar-SA"));
    }

    private static string ParentName(MetadataReader md, EntityHandle parent)
    {
        if (parent.Kind == HandleKind.TypeReference)
        {
            var tr = md.GetTypeReference((TypeReferenceHandle)parent);
            var ns = md.GetString(tr.Namespace);
            var name = md.GetString(tr.Name);
            return string.IsNullOrEmpty(ns) ? name : ns + "." + name;
        }

        return parent.Kind.ToString();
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
