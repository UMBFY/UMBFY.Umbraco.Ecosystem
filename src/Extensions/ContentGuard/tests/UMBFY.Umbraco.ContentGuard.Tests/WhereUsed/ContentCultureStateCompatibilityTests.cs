using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.WhereUsed;

public sealed class ContentCultureStateCompatibilityTests
{
    [Fact]
    public void UmbracoAccessor_BindsPublishedCultures_AgainstCompileHost()
    {
        var accessor = new UmbracoContentCultureStateAccessor();
        Assert.True(
            accessor.PublishedCulturesApiBound,
            "PublishedCultures must bind via the runtime IContent interface graph on the compile host.");
    }

    [Fact]
    public void WhereUsedSourceResolver_DoesNotCall_IContent_PublishedCultures()
    {
        var source = File.ReadAllText(Path.Combine(
            FindRepoRoot(),
            "src/Extensions/ContentGuard/UMBFY.Umbraco.ContentGuard/WhereUsed/WhereUsedSourceResolver.cs"));

        Assert.DoesNotContain("content.PublishedCultures", source, StringComparison.Ordinal);
        Assert.DoesNotContain("content.AvailableCultures", source, StringComparison.Ordinal);
        Assert.Contains("_cultureState.GetPublishedCultures", source, StringComparison.Ordinal);
        Assert.Contains("_cultureState.GetAvailableCultures", source, StringComparison.Ordinal);
    }

    [Fact]
    public void PackagedAssembly_HasNoCompileTime_IContent_get_PublishedCultures_MemberRef()
    {
        var assemblyPath = typeof(WhereUsedSourceResolver).Assembly.Location;
        using var stream = File.OpenRead(assemblyPath);
        using var pe = new PEReader(stream);
        var md = pe.GetMetadataReader();

        var offenders = new List<string>();
        foreach (var handle in md.MemberReferences)
        {
            var mr = md.GetMemberReference(handle);
            var name = md.GetString(mr.Name);
            if (name is not ("get_PublishedCultures" or "IsCulturePublished" or "get_EditedCultures" or "get_PublishCultureInfos"))
                continue;

            var parent = ParentName(md, mr.Parent);
            // Allowed only if somehow self-referential; Umbraco types must not appear.
            if (parent.Contains("Umbraco.Cms.Core.Models", StringComparison.Ordinal))
                offenders.Add($"{parent}::{name}");
        }

        Assert.True(
            offenders.Count == 0,
            "Assembly must not embed Umbraco culture MemberRefs that differ across U17/U18: "
            + string.Join(", ", offenders));
    }

    [Fact]
    public void AvailableCultures_MayBind_To_IContentBase()
    {
        // IContentBase.AvailableCultures is ABI-stable on U17 and U18; direct use is allowed.
        var assemblyPath = typeof(UmbracoContentCultureStateAccessor).Assembly.Location;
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
