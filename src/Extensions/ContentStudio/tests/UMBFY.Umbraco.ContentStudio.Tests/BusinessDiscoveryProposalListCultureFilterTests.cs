using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>
/// Discovery proposals: culture + site filters must run before skip/take (cultureScoped conventions).
/// </summary>
public sealed class BusinessDiscoveryProposalListCultureFilterTests
{
    private static readonly Guid Profile = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
    private static readonly Guid SiteA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid SiteB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    [Fact]
    public async Task ListByProfileAsync_ScopesCultureBeforePagination_IncludingBlankSharedRows()
    {
        var jobs = new InMemoryGenerationJobStore();
        var store = new InMemoryBusinessDiscoveryProposalStore(jobs);

        for (int i = 0; i < 30; i++)
            store.Seed(Proposal(SiteA, "en-US", $"en-{i}"));
        for (int i = 0; i < 20; i++)
            store.Seed(Proposal(SiteA, "da-DK", $"da-{i}"));
        for (int i = 0; i < 5; i++)
            store.Seed(Proposal(SiteA, "", $"shared-{i}"));
        // Other website must never bleed into SiteA totals/pages.
        for (int i = 0; i < 10; i++)
            store.Seed(Proposal(SiteB, "en-US", $"other-{i}"));

        BusinessDiscoveryProposalListResult page = await store.ListByProfileAsync(
            new BusinessDiscoveryProposalListQuery
            {
                ProfileId = Profile,
                SiteRootKey = SiteA,
                Culture = "en-US",
                CultureScoped = true,
                Skip = 0,
                Take = 25,
            });

        Assert.Equal(35, page.Total);
        Assert.Equal(25, page.Items.Count);
        Assert.All(page.Items, p => Assert.Equal(SiteA, p.SiteRootKey));
        Assert.All(
            page.Items,
            p => Assert.True(
                string.IsNullOrWhiteSpace(p.Culture)
                || string.Equals(p.Culture, "en-US", StringComparison.OrdinalIgnoreCase)));
        Assert.DoesNotContain(page.Items, p => string.Equals(p.Culture, "da-DK", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ListByProfileAsync_InvariantCultureScoped_ReturnsBlankRowsOnly()
    {
        var jobs = new InMemoryGenerationJobStore();
        var store = new InMemoryBusinessDiscoveryProposalStore(jobs);

        store.Seed(Proposal(SiteA, "en-US", "en"));
        store.Seed(Proposal(SiteA, "", "blank"));
        store.Seed(Proposal(SiteA, "da-DK", "da"));

        BusinessDiscoveryProposalListResult page = await store.ListByProfileAsync(
            new BusinessDiscoveryProposalListQuery
            {
                ProfileId = Profile,
                SiteRootKey = SiteA,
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
    public async Task ListByProfileAsync_WithoutCultureScoped_DoesNotFilterByCulture()
    {
        var jobs = new InMemoryGenerationJobStore();
        var store = new InMemoryBusinessDiscoveryProposalStore(jobs);

        store.Seed(Proposal(SiteA, "en-US", "en"));
        store.Seed(Proposal(SiteA, "da-DK", "da"));

        BusinessDiscoveryProposalListResult page = await store.ListByProfileAsync(
            new BusinessDiscoveryProposalListQuery
            {
                ProfileId = Profile,
                SiteRootKey = SiteA,
                Culture = "en-US",
                CultureScoped = false,
                Skip = 0,
                Take = 20,
            });

        Assert.Equal(2, page.Total);
    }

    private static BusinessDiscoveryProposalDto Proposal(Guid site, string culture, string stamp)
    {
        var now = DateTime.UtcNow.AddMinutes(-(Math.Abs(stamp.GetHashCode()) % 1000));
        return new BusinessDiscoveryProposalDto
        {
            Id = Guid.NewGuid(),
            JobId = Guid.NewGuid(),
            ProfileId = Profile,
            State = BusinessDiscoveryProposalStates.ReadyForReview,
            Revision = 1,
            SiteRootKey = site,
            Culture = culture,
            ScopesJson = "[\"company\"]",
            PromptTemplateVersion = "v1",
            ProviderId = "fake",
            ModelId = "fake",
            CorrelationId = Guid.NewGuid(),
            CreatedUtc = now,
            UpdatedUtc = now,
            ExpiresUtc = now.AddDays(30),
        };
    }
}
