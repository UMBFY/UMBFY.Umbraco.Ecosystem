using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.WhereUsed;

public sealed class DependencyIndexPagingTests
{
    private static readonly Guid Target = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    public async Task GetByTargetPaged_ReturnsDeterministicPage()
    {
        var store = new InMemoryDependencyIndexStore();
        for (var i = 0; i < 5; i++)
        {
            var source = Guid.Parse($"10000000-0000-0000-0000-00000000000{i}");
            await store.ReplaceSourceEdgesAsync(source, [
                new IndexedDependencyEdge(
                    source, "cta", "en", null, Target, DependencyTargetKind.Content,
                    DependencyType.ContentReference, $"path{i}", "test", $"edge{i}", DateTimeOffset.UtcNow),
            ]);
        }

        var page = await store.GetByTargetPagedAsync(Target, skip: 1, take: 2);
        Assert.Equal(5, page.Total);
        Assert.Equal(2, page.Items.Count);
        Assert.True(page.Items[0].SourceKey.CompareTo(page.Items[1].SourceKey) < 0);
    }

    [Fact]
    public async Task GetByTargetPaged_FiltersByAuthorizedSources()
    {
        var store = new InMemoryDependencyIndexStore();
        var a = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var b = Guid.Parse("22222222-2222-2222-2222-222222222222");
        await store.ReplaceSourceEdgesAsync(a, [
            new IndexedDependencyEdge(a, "cta", null, null, Target, DependencyTargetKind.Content,
                DependencyType.ContentReference, "a", "test", "ea", DateTimeOffset.UtcNow),
        ]);
        await store.ReplaceSourceEdgesAsync(b, [
            new IndexedDependencyEdge(b, "cta", null, null, Target, DependencyTargetKind.Content,
                DependencyType.ContentReference, "b", "test", "eb", DateTimeOffset.UtcNow),
        ]);

        var page = await store.GetByTargetPagedAsync(Target, 0, 10, [a]);
        Assert.Equal(1, page.Total);
        Assert.Equal(a, Assert.Single(page.Items).SourceKey);
    }

    [Fact]
    public async Task GetDistinctSourceKeysByTarget_IsOrdered()
    {
        var store = new InMemoryDependencyIndexStore();
        var a = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1");
        var b = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2");
        await store.ReplaceSourceEdgesAsync(b, [
            new IndexedDependencyEdge(b, "cta", null, null, Target, DependencyTargetKind.Content,
                DependencyType.ContentReference, "b", "test", "eb", DateTimeOffset.UtcNow),
        ]);
        await store.ReplaceSourceEdgesAsync(a, [
            new IndexedDependencyEdge(a, "cta", null, null, Target, DependencyTargetKind.Content,
                DependencyType.ContentReference, "a", "test", "ea", DateTimeOffset.UtcNow),
        ]);

        var keys = await store.GetDistinctSourceKeysByTargetAsync(Target);
        Assert.Equal([a, b], keys);
    }
}
