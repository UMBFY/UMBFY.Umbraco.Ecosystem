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
/// CG-09.1 regression: Contact.Link → About via Multi URL Picker must participate in the shared index lifecycle.
/// </summary>
public sealed class MultiUrlPickerLifecycleTests
{
    private static readonly Guid Contact = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid About = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid AnotherPage = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    [Fact]
    public void Engine_ContactLinkToAbout_EmitsEdge()
    {
        var engine = CreateEngine();
        var result = engine.Analyze(Request(LinkJson(About)));

        var dep = Assert.Single(result.Dependencies);
        Assert.Equal(About, dep.Target.Key);
        Assert.Equal(DependencyType.ContentReference, dep.Type);
        Assert.Equal("link", dep.Source.PropertyAlias);
    }

    [Fact]
    public async Task Index_LinkAdded_CreatesEdge()
    {
        var index = CreateIndex();
        await index.IndexSourceAsync(Request(LinkJson(About)));

        var edge = Assert.Single(await index.GetDependenciesFromAsync(Contact));
        Assert.Equal(About, edge.TargetKey);
        Assert.Single(await index.GetDependentsOfAsync(About));
    }

    [Fact]
    public async Task Index_LinkRemoved_RemovesEdge()
    {
        var index = CreateIndex();
        await index.IndexSourceAsync(Request(LinkJson(About)));
        await index.IndexSourceAsync(Request("[]"));

        Assert.Empty(await index.GetDependenciesFromAsync(Contact));
        Assert.Empty(await index.GetDependentsOfAsync(About));
    }

    [Fact]
    public async Task Index_LinkReplaced_ReplacesEdge()
    {
        var index = CreateIndex();
        await index.IndexSourceAsync(Request(LinkJson(About)));
        await index.IndexSourceAsync(Request(LinkJson(AnotherPage)));

        Assert.Equal(AnotherPage, (await index.GetDependenciesFromAsync(Contact)).Single().TargetKey);
        Assert.Empty(await index.GetDependentsOfAsync(About));
        Assert.Single(await index.GetDependentsOfAsync(AnotherPage));
    }

    [Fact]
    public async Task Index_ExternalLink_DoesNotCreateInternalEdge()
    {
        var index = CreateIndex();
        var json = JsonSerializer.Serialize(new[]
        {
            new { name = "Example", url = "https://example.com", type = "external" },
        });
        await index.IndexSourceAsync(Request(json));

        Assert.Empty(await index.GetDependenciesFromAsync(Contact));
        Assert.Empty(await index.GetDependentsOfAsync(About));
    }

    private static DependencyEngine CreateEngine() =>
        new(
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
            NullLogger<DependencyEngine>.Instance);

    private static DependencyIndex CreateIndex() =>
        new(
            CreateEngine(),
            new InMemoryDependencyIndexStore(),
            new EmptyEnumerator(),
            NullLogger<DependencyIndex>.Instance);

    private static DependencyScanRequest Request(string linkJson) =>
        new(
            Contact,
            [
                new DependencyScanProperty(
                    "link",
                    Constants.PropertyEditors.Aliases.MultiUrlPicker,
                    [new DependencyScanValue(null, linkJson)]),
            ]);

    private static string LinkJson(Guid target) =>
        JsonSerializer.Serialize(new[]
        {
            new { name = "Target", udi = $"umb://document/{target:N}" },
        });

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
