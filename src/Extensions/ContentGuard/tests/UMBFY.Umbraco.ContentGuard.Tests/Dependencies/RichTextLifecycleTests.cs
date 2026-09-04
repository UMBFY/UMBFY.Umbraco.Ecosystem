using System.Text.Json;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;
using UMBFY.Umbraco.ContentGuard.Tests.Helpers;
using Umbraco.Cms.Core;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Dependencies;

/// <summary>
/// CG-09.3: TipTap/RTE internal links must create shared dependency edges.
/// </summary>
public sealed class RichTextLifecycleTests
{
    private static readonly Guid Contact = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid About = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid AnotherPage = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid MissingTarget = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

    [Fact]
    public void Scanner_TipTapUmbLinkWithUnique_EmitsRichTextLink()
    {
        var deps = Scan(TipTapDoc(UmbLinkMark(About, type: "document", includeUnique: true)));
        var dep = Assert.Single(deps);
        Assert.Equal(About, dep.Target.Key);
        Assert.Equal(DependencyType.RichTextLink, dep.Type);
        Assert.Equal(DependencyTargetKind.Content, dep.Target.Kind);
    }

    [Fact]
    public void Scanner_TipTapLocalLinkHref_EmitsRichTextLink()
    {
        // Production TipTap attrs store unique inside href as /{localLink:guid}.
        var deps = Scan(TipTapDoc(UmbLinkMark(About, type: "document", includeUnique: false)));
        Assert.Equal(About, Assert.Single(deps).Target.Key);
    }

    [Fact]
    public void Scanner_RichTextEditorValueMarkupWrapper_EmitsEdge()
    {
        var wrapper = JsonSerializer.Serialize(new
        {
            markup = TipTapDoc(UmbLinkMark(About, type: "document", includeUnique: false)),
            blocks = (object?)null,
        });
        Assert.Equal(About, Assert.Single(Scan(wrapper)).Target.Key);
    }

    [Fact]
    public void Scanner_HtmlLocalLinkMarkup_EmitsEdge()
    {
        var html = $"<p><a href=\"/{{localLink:{About}}}\">About</a></p>";
        Assert.Equal(About, Assert.Single(Scan(html)).Target.Key);
    }

    [Fact]
    public void Scanner_ExternalLinks_DoNotCreateInternalEdges()
    {
        Assert.Empty(Scan(TipTapDoc(UmbLinkMarkExternal("https://example.com"))));
        Assert.Empty(Scan(TipTapDoc(UmbLinkMarkExternal("mailto:test@example.com"))));
        Assert.Empty(Scan(TipTapDoc(UmbLinkMarkExternal("tel:+123456"))));
    }

    [Fact]
    public void Scanner_BrokenInternalLink_PreservesEdge()
    {
        var dep = Assert.Single(Scan(TipTapDoc(UmbLinkMark(MissingTarget, type: "document", includeUnique: false))));
        Assert.Equal(MissingTarget, dep.Target.Key);
        Assert.Equal(DependencyType.RichTextLink, dep.Type);
    }

    [Fact]
    public async Task Index_RteLinkAdded_CreatesEdge()
    {
        var index = CreateIndex();
        await index.IndexSourceAsync(Request(TipTapDoc(UmbLinkMark(About, type: "document", includeUnique: false))));

        Assert.Equal(About, (await index.GetDependenciesFromAsync(Contact)).Single().TargetKey);
        Assert.Single(await index.GetDependentsOfAsync(About));
    }

    [Fact]
    public async Task Index_RteLinkRemoved_RemovesEdge()
    {
        var index = CreateIndex();
        await index.IndexSourceAsync(Request(TipTapDoc(UmbLinkMark(About, type: "document", includeUnique: false))));
        await index.IndexSourceAsync(Request(TipTapDocEmpty()));

        Assert.Empty(await index.GetDependenciesFromAsync(Contact));
        Assert.Empty(await index.GetDependentsOfAsync(About));
    }

    [Fact]
    public async Task Index_RteLinkReplaced_ReplacesEdge()
    {
        var index = CreateIndex();
        await index.IndexSourceAsync(Request(TipTapDoc(UmbLinkMark(About, type: "document", includeUnique: false))));
        await index.IndexSourceAsync(Request(TipTapDoc(UmbLinkMark(AnotherPage, type: "document", includeUnique: false))));

        Assert.Equal(AnotherPage, (await index.GetDependenciesFromAsync(Contact)).Single().TargetKey);
        Assert.Empty(await index.GetDependentsOfAsync(About));
        Assert.Single(await index.GetDependentsOfAsync(AnotherPage));
    }

    private static IReadOnlyList<ContentDependency> Scan(string value) =>
        new RichTextScanner().Scan(new PropertyScanContext(
            Contact,
            "body",
            Constants.PropertyEditors.Aliases.RichText,
            value,
            null,
            null,
            DependencyPath.Empty.Append("body")));

    private static DependencyIndex CreateIndex() =>
        new(
            new DependencyEngine(
                [
                    new ContentPickerScanner(),
                    new MultiNodeTreePickerScanner(),
                    new MultiUrlPickerScanner(),
                    new MediaPickerScanner(),
                    new BlockListScanner(),
                    new BlockGridScanner(),
                    new RichTextScanner(),
                ],
                new TestElementPropertySchema(),
                NullLogger<DependencyEngine>.Instance),
            new InMemoryDependencyIndexStore(),
            new EmptyEnumerator(),
            NullLogger<DependencyIndex>.Instance);

    private static DependencyScanRequest Request(string rteJson) =>
        new(
            Contact,
            [
                new DependencyScanProperty(
                    "body",
                    Constants.PropertyEditors.Aliases.RichText,
                    [new DependencyScanValue(null, rteJson)]),
            ]);

    private static string TipTapDoc(object mark) =>
        JsonSerializer.Serialize(new
        {
            type = "doc",
            content = new object[]
            {
                new
                {
                    type = "paragraph",
                    content = new object[]
                    {
                        new
                        {
                            type = "text",
                            text = "See About",
                            marks = new[] { mark },
                        },
                    },
                },
            },
        });

    private static string TipTapDocEmpty() =>
        JsonSerializer.Serialize(new
        {
            type = "doc",
            content = new object[]
            {
                new { type = "paragraph", content = Array.Empty<object>() },
            },
        });

    private static object UmbLinkMark(Guid target, string type, bool includeUnique)
    {
        var attrs = new Dictionary<string, object?>
        {
            ["type"] = type,
            ["href"] = $"/{{localLink:{target}}}",
            ["title"] = "About",
        };
        if (includeUnique)
            attrs["unique"] = target.ToString();

        return new { type = "umbLink", attrs };
    }

    private static object UmbLinkMarkExternal(string href) =>
        new
        {
            type = "umbLink",
            attrs = new
            {
                type = "external",
                href,
                title = href,
            },
        };

    private sealed class EmptyEnumerator : IDependencyIndexContentEnumerator
    {
        public async IAsyncEnumerable<DependencyScanRequest> EnumerateAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield break;
        }
    }
}
