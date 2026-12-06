using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>
/// Activity / jobs list: culture filter must run before skip/take (cultureScoped conventions).
/// </summary>
public sealed class GenerationJobListCultureFilterTests
{
    private static readonly Guid Site = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Content = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    [Fact]
    public async Task ListAsync_ScopesCultureBeforePagination_IncludingBlankSharedRows()
    {
        var store = new InMemoryGenerationJobStore();

        for (int i = 0; i < 30; i++)
            store.SeedRunning(Job(Site, Content, "en-US", $"en-{i}"));
        for (int i = 0; i < 20; i++)
            store.SeedRunning(Job(Site, Content, "da-DK", $"da-{i}"));
        for (int i = 0; i < 5; i++)
            store.SeedRunning(Job(Site, Content, "", $"shared-{i}"));

        GenerationJobListResult page = await store.ListAsync(
            new GenerationJobListQuery
            {
                SiteRootKey = Site,
                Culture = "en-US",
                CultureScoped = true,
                Skip = 0,
                Take = 25,
            });

        Assert.Equal(35, page.Total);
        Assert.Equal(25, page.Items.Count);
        Assert.All(
            page.Items,
            j => Assert.True(
                string.IsNullOrWhiteSpace(j.Culture)
                || string.Equals(j.Culture, "en-US", StringComparison.OrdinalIgnoreCase)));
        Assert.DoesNotContain(page.Items, j => string.Equals(j.Culture, "da-DK", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ListAsync_InvariantCultureScoped_ReturnsBlankRowsOnly()
    {
        var store = new InMemoryGenerationJobStore();
        store.SeedRunning(Job(Site, Content, "en-US", "en"));
        store.SeedRunning(Job(Site, Content, "", "blank"));
        store.SeedRunning(Job(Site, Content, "da-DK", "da"));

        GenerationJobListResult page = await store.ListAsync(
            new GenerationJobListQuery
            {
                SiteRootKey = Site,
                Culture = null,
                CultureScoped = true,
                Skip = 0,
                Take = 20,
            });

        Assert.Equal(1, page.Total);
        Assert.Single(page.Items);
        Assert.True(string.IsNullOrWhiteSpace(page.Items[0].Culture));
    }

    [Fact]
    public async Task ListAsync_WithoutCultureScoped_DoesNotFilterByCulture()
    {
        var store = new InMemoryGenerationJobStore();
        store.SeedRunning(Job(Site, Content, "en-US", "en"));
        store.SeedRunning(Job(Site, Content, "da-DK", "da"));

        GenerationJobListResult page = await store.ListAsync(
            new GenerationJobListQuery
            {
                SiteRootKey = Site,
                Culture = "en-US",
                CultureScoped = false,
                Skip = 0,
                Take = 20,
            });

        Assert.Equal(2, page.Total);
    }

    private static GenerationJobDto Job(Guid site, Guid content, string culture, string stamp) =>
        new()
        {
            Id = Guid.NewGuid(),
            State = GenerationJobStates.Completed,
            Revision = 1,
            SiteRootKey = site,
            ContentKey = content,
            Culture = culture,
            ScopeKind = "Improve",
            JobType = "generate-fields",
            RequestedRolesJson = "[]",
            RequestedByPrincipalKey = Guid.NewGuid(),
            ProviderConnectionId = Guid.NewGuid(),
            ProviderId = "fake",
            ModelId = "fake-model",
            PromptTemplateVersion = "v1",
            ContentVersionId = "v1",
            SchemaFingerprint = "fp",
            MappingRevision = 1,
            IdempotencyKey = Guid.NewGuid().ToString("N") + stamp,
            CorrelationId = Guid.NewGuid(),
            CreatedUtc = DateTime.UtcNow.AddMinutes(-(Math.Abs(stamp.GetHashCode()) % 1000)),
            UpdatedUtc = DateTime.UtcNow,
            ExpiresUtc = DateTime.UtcNow.AddDays(30),
            LeaseOwner = string.Empty,
        };
}
