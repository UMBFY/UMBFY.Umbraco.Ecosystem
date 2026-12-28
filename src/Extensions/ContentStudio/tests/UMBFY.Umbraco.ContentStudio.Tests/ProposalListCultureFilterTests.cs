using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>
/// AC-05: culture filter must run before skip/take so pages are not under-filled by another culture.
/// </summary>
public sealed class ProposalListCultureFilterTests
{
    private static readonly Guid Site = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Content = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    [Fact]
    public async Task ListAsync_ScopesCultureBeforePagination_IncludingBlankSharedRows()
    {
        var jobs = new InMemoryGenerationJobStore();
        var store = new InMemoryProposalStore(jobs);

        for (int i = 0; i < 30; i++)
            store.Seed(Proposal(Site, Content, "en-US", $"en-{i}"), []);
        for (int i = 0; i < 20; i++)
            store.Seed(Proposal(Site, Content, "da-DK", $"da-{i}"), []);
        for (int i = 0; i < 5; i++)
            store.Seed(Proposal(Site, Content, "", $"shared-{i}"), []);

        ProposalListResult page = await store.ListAsync(
            new ProposalListQuery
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
            p => Assert.True(
                string.IsNullOrWhiteSpace(p.Culture)
                || string.Equals(p.Culture, "en-US", StringComparison.OrdinalIgnoreCase)));
        Assert.DoesNotContain(page.Items, p => string.Equals(p.Culture, "da-DK", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ListAsync_InvariantCultureScoped_ReturnsBlankRowsOnly()
    {
        var jobs = new InMemoryGenerationJobStore();
        var store = new InMemoryProposalStore(jobs);

        store.Seed(Proposal(Site, Content, "en-US", "en"), []);
        store.Seed(Proposal(Site, Content, "", "blank"), []);
        store.Seed(Proposal(Site, Content, "da-DK", "da"), []);

        ProposalListResult page = await store.ListAsync(
            new ProposalListQuery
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
        var jobs = new InMemoryGenerationJobStore();
        var store = new InMemoryProposalStore(jobs);

        store.Seed(Proposal(Site, Content, "en-US", "en"), []);
        store.Seed(Proposal(Site, Content, "da-DK", "da"), []);

        ProposalListResult page = await store.ListAsync(
            new ProposalListQuery
            {
                SiteRootKey = Site,
                Culture = "en-US",
                CultureScoped = false,
                Skip = 0,
                Take = 20,
            });

        Assert.Equal(2, page.Total);
    }

    private static ProposalDto Proposal(Guid site, Guid content, string culture, string stamp) =>
        new()
        {
            Id = Guid.NewGuid(),
            JobId = Guid.NewGuid(),
            State = ProposalStates.ReadyForReview,
            Revision = 1,
            SiteRootKey = site,
            ContentKey = content,
            Culture = culture,
            ContentVersionId = "v1",
            SchemaFingerprint = "fp",
            MappingRevision = 1,
            PromptTemplateVersion = "v1",
            ProviderId = "fake",
            ModelId = "fake",
            CorrelationId = Guid.NewGuid(),
            CreatedUtc = DateTime.UtcNow.AddMinutes(-stamp.GetHashCode() % 1000),
            ExpiresUtc = DateTime.UtcNow.AddDays(7),
            UpdatedUtc = DateTime.UtcNow,
        };
}
