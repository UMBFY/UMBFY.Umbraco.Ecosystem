using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Inventory;
using UMBFY.Umbraco.ContentStudio.Inventory.Models;
using UMBFY.Umbraco.ContentStudio.Knowledge;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Semantics;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Umbraco.Cms.Core.Models.Membership;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class KnowledgeExtractionServiceTests
{
    private static readonly Guid SiteA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid ContentA = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid TypeA = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid Actor = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public async Task SourceDetail_RedactsInaccessibleWithGenericLabel()
    {
        Fixture fx = await CreateFixtureAsync();
        fx.Knowledge.Existing.Remove(ContentA);

        KnowledgeSourceDetailView detail = await fx.Service.GetSourceDetailAsync(fx.SourceId, Manager());

        Assert.False(detail.Source.ContentAccessible);
        Assert.Equal("(content inaccessible)", detail.Source.DisplayLabel);
        Assert.Null(detail.Source.ContentKey);
        Assert.Empty(detail.SampleItems);
    }

    [Fact]
    public async Task Discover_RequiresLanguagePermission_BeforeReturningCultureScopedCandidates()
    {
        Fixture fx = await CreateFixtureAsync();
        fx.Cultures.DeniedCultures.Add("en-US");

        await Assert.ThrowsAsync<KnowledgeExtractionForbiddenException>(() =>
            fx.Service.DiscoverEligibleAsync(
                fx.ProfileId,
                new KnowledgeDiscoverRequest
                {
                    SiteRootKey = SiteA,
                    Culture = "en-US",
                    ContentKeys = [ContentA],
                },
                Manager()));
    }

    [Fact]
    public async Task Preflight_RequiresLanguagePermission_WhenCultureRevoked()
    {
        Fixture fx = await CreateFixtureAsync();
        fx.Cultures.DeniedCultures.Add("en-US");

        await Assert.ThrowsAsync<KnowledgeExtractionForbiddenException>(() =>
            fx.Service.PreflightAsync(
                fx.ProfileId,
                new KnowledgeExtractionPreflightRequest
                {
                    SiteRootKey = SiteA,
                    Culture = "en-US",
                    SourceIds = [fx.SourceId],
                },
                Manager()));
    }

    [Fact]
    public async Task ListInventory_RequiresLanguagePermission_ForExplicitCultureFilter()
    {
        Fixture fx = await CreateFixtureAsync();
        fx.Cultures.DeniedCultures.Add("en-US");

        await Assert.ThrowsAsync<KnowledgeExtractionForbiddenException>(() =>
            fx.Service.ListInventoryAsync(
                fx.ProfileId,
                new KnowledgeInventoryQuery { Culture = "en-US", Take = 10 },
                Manager()));
    }

    [Fact]
    public async Task ListInventory_QuietlyOmitsSourcesForDeniedCultures_WhenCultureNotFiltered()
    {
        Fixture fx = await CreateFixtureAsync();
        fx.Cultures.DeniedCultures.Add("en-US");

        KnowledgeInventoryPage page = await fx.Service.ListInventoryAsync(
            fx.ProfileId,
            new KnowledgeInventoryQuery { Take = 10 },
            Manager());

        Assert.Empty(page.Items);
        Assert.Equal(0, page.Total);
    }

    [Fact]
    public async Task GetSourceDetail_RequiresLanguagePermission_ForSourceCulture()
    {
        Fixture fx = await CreateFixtureAsync();
        fx.Cultures.DeniedCultures.Add("en-US");

        await Assert.ThrowsAsync<KnowledgeExtractionForbiddenException>(() =>
            fx.Service.GetSourceDetailAsync(fx.SourceId, Manager()));
    }

    [Fact]
    public async Task OmittedCulture_RequiresAllCulturesSentinelPermission()
    {
        Fixture fx = await CreateFixtureAsync();
        fx.Cultures.AllowAllCulturesSentinel = false;

        await Assert.ThrowsAsync<KnowledgeExtractionForbiddenException>(() =>
            fx.Service.DiscoverEligibleAsync(
                fx.ProfileId,
                new KnowledgeDiscoverRequest
                {
                    SiteRootKey = SiteA,
                    Culture = null,
                    ContentKeys = [ContentA],
                },
                Manager()));
    }

    [Fact]
    public async Task ExecuteJob_ExtractsContentNode_PlainText()
    {
        Fixture fx = await CreateFixtureAsync();
        fx.Reader.Snapshots[ContentA] = new GenerationContentSnapshot
        {
            ContentKey = ContentA,
            ContentTypeKey = TypeA,
            ContentTypeAlias = "home",
            ContentVersionId = "42",
            IsExcluded = false,
            IsPublished = true,
            PropertyValues = new Dictionary<string, string?>
            {
                ["pageTitle"] = "Welcome",
                ["mainBody"] = "<p>Hello <strong>body</strong></p>",
                ["heroImage"] = "umb://media/x",
            },
        };

        await fx.Service.StartExtractionAsync(
            fx.ProfileId,
            new KnowledgeExtractionStartRequest
            {
                SiteRootKey = SiteA,
                Culture = "en-US",
                SourceIds = [fx.SourceId],
            },
            Manager());

        KnowledgeExtractionJobDto claimed = (await fx.Store.TryClaimNextAsync(
            "test-worker",
            DateTime.UtcNow.AddMinutes(5),
            DateTime.UtcNow))!;
        await fx.Service.ExecuteJobAsync(claimed.Id, "test-worker");

        KnowledgeExtractionJobDto? completed = await fx.Store.GetJobAsync(claimed.Id);
        Assert.Equal(KnowledgeExtractionJobStates.Completed, completed!.State);

        IReadOnlyList<KnowledgeItemDto> items = await fx.Store.ListItemsBySourceAsync(fx.SourceId);
        Assert.Contains(items, i => i.PropertyAlias == "pageTitle" && i.ExtractedText == "Welcome");
        Assert.Contains(items, i => i.PropertyAlias == "mainBody" && i.ExtractedText == "Hello body");

        KnowledgeSourceDetailView detail = await fx.Service.GetSourceDetailAsync(fx.SourceId, Manager());
        Assert.Equal(KnowledgeSourceStatus.PartiallyExtracted, detail.Source.Status);
        Assert.Equal("42", detail.Source.SourceRevision);
        Assert.False(string.IsNullOrWhiteSpace(detail.Source.ContentFingerprint));
    }

    [Fact]
    public async Task ExecuteJob_SkipsUnsupportedEditors()
    {
        Fixture fx = await CreateFixtureAsync(includeUnsupportedOnly: true);
        fx.Reader.Snapshots[ContentA] = new GenerationContentSnapshot
        {
            ContentKey = ContentA,
            ContentTypeKey = TypeA,
            ContentTypeAlias = "home",
            ContentVersionId = "7",
            IsExcluded = false,
            IsPublished = true,
            PropertyValues = new Dictionary<string, string?> { ["heroImage"] = "umb://media/x" },
        };

        await fx.Service.StartExtractionAsync(
            fx.ProfileId,
            new KnowledgeExtractionStartRequest
            {
                SiteRootKey = SiteA,
                Culture = "en-US",
                SourceIds = [fx.SourceId],
            },
            Manager());

        KnowledgeExtractionJobDto claimed = (await fx.Store.TryClaimNextAsync("w", DateTime.UtcNow.AddMinutes(5), DateTime.UtcNow))!;
        await fx.Service.ExecuteJobAsync(claimed.Id, "w");

        IReadOnlyList<KnowledgeItemDto> items = await fx.Store.ListItemsBySourceAsync(fx.SourceId);
        Assert.Empty(items);
    }

    [Fact]
    public async Task SourceDetail_DetectsStaleRevision()
    {
        Fixture fx = await CreateFixtureAsync();
        fx.Reader.Snapshots[ContentA] = Snapshot("10", "Title v1");

        await fx.Service.StartExtractionAsync(
            fx.ProfileId,
            new KnowledgeExtractionStartRequest
            {
                SiteRootKey = SiteA,
                Culture = "en-US",
                SourceIds = [fx.SourceId],
            },
            Manager());
        KnowledgeExtractionJobDto claimed = (await fx.Store.TryClaimNextAsync("w", DateTime.UtcNow.AddMinutes(5), DateTime.UtcNow))!;
        await fx.Service.ExecuteJobAsync(claimed.Id, "w");

        fx.Reader.Snapshots[ContentA] = Snapshot("11", "Title v2");
        KnowledgeSourceDetailView detail = await fx.Service.GetSourceDetailAsync(fx.SourceId, Manager());
        Assert.True(detail.IsStale);
        Assert.Equal("11", detail.CurrentContentRevision);
        Assert.Equal("10", detail.Source.SourceRevision);
    }

    [Fact]
    public async Task CancelJob_MarksQueuedJobCancelled()
    {
        Fixture fx = await CreateFixtureAsync();
        KnowledgeExtractionJobView started = await fx.Service.StartExtractionAsync(
            fx.ProfileId,
            new KnowledgeExtractionStartRequest
            {
                SiteRootKey = SiteA,
                Culture = "en-US",
                SourceIds = [fx.SourceId],
            },
            Manager());

        KnowledgeExtractionJobView cancelled = await fx.Service.CancelJobAsync(fx.ProfileId, started.Id, Manager());
        Assert.Equal(KnowledgeExtractionJobStates.Cancelled, cancelled.State);
    }

    [Fact]
    public async Task ExecuteJob_FailsClosed_WhenPermissionsRevokedAfterEnqueue()
    {
        Fixture fx = await CreateFixtureAsync();
        fx.Reader.Snapshots[ContentA] = Snapshot("1", "Title");
        await fx.Service.StartExtractionAsync(
            fx.ProfileId,
            new KnowledgeExtractionStartRequest
            {
                SiteRootKey = SiteA,
                Culture = "en-US",
                SourceIds = [fx.SourceId],
            },
            Manager());

        fx.Access.DeniedSites.Add(SiteA);
        KnowledgeExtractionJobDto claimed = (await fx.Store.TryClaimNextAsync("w", DateTime.UtcNow.AddMinutes(5), DateTime.UtcNow))!;
        await fx.Service.ExecuteJobAsync(claimed.Id, "w");

        KnowledgeExtractionJobDto? failed = await fx.Store.GetJobAsync(claimed.Id);
        Assert.Equal(KnowledgeExtractionJobStates.Failed, failed!.State);
        Assert.Contains("Browse", failed.FailureMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(await fx.Store.ListItemsBySourceAsync(fx.SourceId));
    }

    [Fact]
    public async Task ExecuteJob_FailsClosed_WhenRequesterUnavailable()
    {
        Fixture fx = await CreateFixtureAsync();
        fx.Reader.Snapshots[ContentA] = Snapshot("1", "Title");
        await fx.Service.StartExtractionAsync(
            fx.ProfileId,
            new KnowledgeExtractionStartRequest
            {
                SiteRootKey = SiteA,
                Culture = "en-US",
                SourceIds = [fx.SourceId],
            },
            Manager());

        fx.Users.Users.Clear();
        KnowledgeExtractionJobDto claimed = (await fx.Store.TryClaimNextAsync("w", DateTime.UtcNow.AddMinutes(5), DateTime.UtcNow))!;
        await fx.Service.ExecuteJobAsync(claimed.Id, "w");

        KnowledgeExtractionJobDto? failed = await fx.Store.GetJobAsync(claimed.Id);
        Assert.Equal(KnowledgeExtractionJobStates.Failed, failed!.State);
        Assert.Contains("requesting user", failed.FailureMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExecuteJob_SkipsOtherCultureSources()
    {
        Fixture fx = await CreateFixtureAsync();
        fx.Reader.Snapshots[ContentA] = Snapshot("1", "Title");

        // Re-register the same content under a different culture source row.
        DateTime now = DateTime.UtcNow;
        var daSource = new KnowledgeSourceDto
        {
            Id = Guid.NewGuid(),
            ProfileId = fx.ProfileId,
            SourceKind = KnowledgeSourceKind.ContentNode,
            ContentKey = ContentA,
            SiteRootKey = SiteA,
            Culture = "da-DK",
            DisplayLabel = "Home DA",
            Status = KnowledgeSourceStatus.Registered,
            Revision = 1,
            CreatedUtc = now,
            CreatedBy = Actor,
            UpdatedUtc = now,
            UpdatedBy = Actor,
        };
        await fx.Profiles.InsertKnowledgeSourceAsync(
            daSource,
            new BusinessAuditDto
            {
                Id = Guid.NewGuid(),
                OccurredUtc = now,
                ActorKey = Actor,
                Action = BusinessAuditAction.KnowledgeRegister,
                EntityKind = BusinessAuditEntityKind.KnowledgeSource,
                EntityId = daSource.Id,
                ProfileId = fx.ProfileId,
                Detail = "culture-isolation",
            });

        await fx.Service.StartExtractionAsync(
            fx.ProfileId,
            new KnowledgeExtractionStartRequest
            {
                SiteRootKey = SiteA,
                Culture = "en-US",
                SourceIds = [fx.SourceId, daSource.Id],
            },
            Manager());

        KnowledgeExtractionJobDto claimed = (await fx.Store.TryClaimNextAsync("w", DateTime.UtcNow.AddMinutes(5), DateTime.UtcNow))!;
        await fx.Service.ExecuteJobAsync(claimed.Id, "w");

        Assert.NotEmpty(await fx.Store.ListItemsBySourceAsync(fx.SourceId));
        Assert.Empty(await fx.Store.ListItemsBySourceAsync(daSource.Id));
    }

    [Fact]
    public async Task ExecuteJob_DoesNotExtractUnpublishedDraft_WithoutExplicitAuthorization()
    {
        Fixture fx = await CreateFixtureAsync();
        fx.Reader.Snapshots[ContentA] = Snapshot("1", "Draft title", published: false);

        await fx.Service.StartExtractionAsync(
            fx.ProfileId,
            new KnowledgeExtractionStartRequest
            {
                SiteRootKey = SiteA,
                Culture = "en-US",
                SourceIds = [fx.SourceId],
            },
            Manager());

        KnowledgeExtractionJobDto claimed = (await fx.Store.TryClaimNextAsync("w", DateTime.UtcNow.AddMinutes(5), DateTime.UtcNow))!;
        await fx.Service.ExecuteJobAsync(claimed.Id, "w");

        Assert.Empty(await fx.Store.ListItemsBySourceAsync(fx.SourceId));
        KnowledgeSourceDetailView detail = await fx.Service.GetSourceDetailAsync(fx.SourceId, Manager());
        Assert.Equal(KnowledgeSourceStatus.Inaccessible, detail.Source.Status);
    }

    [Fact]
    public async Task ListInventory_ExcludesInaccessibleFromTotalsAndSearch()
    {
        Fixture fx = await CreateFixtureAsync();
        fx.Reader.Snapshots[ContentA] = Snapshot("1", "Secret title");
        await fx.Service.StartExtractionAsync(
            fx.ProfileId,
            new KnowledgeExtractionStartRequest
            {
                SiteRootKey = SiteA,
                Culture = "en-US",
                SourceIds = [fx.SourceId],
            },
            Manager());
        KnowledgeExtractionJobDto claimed = (await fx.Store.TryClaimNextAsync("w", DateTime.UtcNow.AddMinutes(5), DateTime.UtcNow))!;
        await fx.Service.ExecuteJobAsync(claimed.Id, "w");

        fx.Knowledge.DeniedBrowse.Add(ContentA);
        KnowledgeInventoryPage page = await fx.Service.ListInventoryAsync(
            fx.ProfileId,
            new KnowledgeInventoryQuery { Search = "Secret", Take = 25 },
            Manager());

        Assert.Equal(0, page.Total);
        Assert.Empty(page.Items);
    }

    [Fact]
    public async Task ListInventory_ScopesSiteAndCultureBeforePagination_ForSharedProfile()
    {
        Fixture fx = await CreateFixtureAsync();
        Guid siteB = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

        // Shared business profile with >50 items across sites/cultures.
        for (int i = 0; i < 40; i++)
        {
            fx.Store.SeedItem(new KnowledgeItemDto
            {
                Id = Guid.NewGuid(),
                ProfileId = fx.ProfileId,
                SourceId = fx.SourceId,
                SiteRootKey = SiteA,
                ContentKey = ContentA,
                ContentTypeKey = TypeA,
                PropertyAlias = $"a-en-{i}",
                Culture = "en-US",
                ExtractedText = $"Site A EN {i}",
                SourceRevision = "1",
                ExtractedUtc = DateTime.UtcNow.AddMinutes(-i),
                ContentFingerprint = $"a-en-{i}",
                ExtractionStatus = "Extracted",
                Revision = 1,
            });
        }

        for (int i = 0; i < 20; i++)
        {
            fx.Store.SeedItem(new KnowledgeItemDto
            {
                Id = Guid.NewGuid(),
                ProfileId = fx.ProfileId,
                SourceId = fx.SourceId,
                SiteRootKey = SiteA,
                ContentKey = ContentA,
                ContentTypeKey = TypeA,
                PropertyAlias = $"a-ar-{i}",
                Culture = "ar-SA",
                ExtractedText = $"Site A AR {i}",
                SourceRevision = "1",
                ExtractedUtc = DateTime.UtcNow.AddMinutes(-i),
                ContentFingerprint = $"a-ar-{i}",
                ExtractionStatus = "Extracted",
                Revision = 1,
            });
        }

        for (int i = 0; i < 15; i++)
        {
            fx.Store.SeedItem(new KnowledgeItemDto
            {
                Id = Guid.NewGuid(),
                ProfileId = fx.ProfileId,
                SourceId = fx.SourceId,
                SiteRootKey = siteB,
                ContentKey = ContentA,
                ContentTypeKey = TypeA,
                PropertyAlias = $"b-en-{i}",
                Culture = "en-US",
                ExtractedText = $"Site B EN {i}",
                SourceRevision = "1",
                ExtractedUtc = DateTime.UtcNow.AddMinutes(-i),
                ContentFingerprint = $"b-en-{i}",
                ExtractionStatus = "Extracted",
                Revision = 1,
            });
        }

        // Empty-culture shared rows for site A (included when culture-scoped).
        for (int i = 0; i < 5; i++)
        {
            fx.Store.SeedItem(new KnowledgeItemDto
            {
                Id = Guid.NewGuid(),
                ProfileId = fx.ProfileId,
                SourceId = fx.SourceId,
                SiteRootKey = SiteA,
                ContentKey = ContentA,
                ContentTypeKey = TypeA,
                PropertyAlias = $"a-shared-{i}",
                Culture = "",
                ExtractedText = $"Site A shared {i}",
                SourceRevision = "1",
                ExtractedUtc = DateTime.UtcNow.AddMinutes(-i),
                ContentFingerprint = $"a-shared-{i}",
                ExtractionStatus = "Extracted",
                Revision = 1,
            });
        }

        KnowledgeInventoryPage page = await fx.Service.ListInventoryAsync(
            fx.ProfileId,
            new KnowledgeInventoryQuery
            {
                SiteRootKey = SiteA,
                Culture = "en-US",
                CultureScoped = true,
                Skip = 0,
                Take = 25,
            },
            Manager());

        Assert.Equal(45, page.Total); // 40 en-US + 5 shared; not ar-SA or site B
        Assert.Equal(25, page.Items.Count);
        Assert.All(page.Items, item =>
        {
            Assert.Equal(SiteA, item.SiteRootKey);
            Assert.True(
                string.IsNullOrEmpty(item.Culture)
                || string.Equals(item.Culture, "en-US", StringComparison.OrdinalIgnoreCase));
        });

        KnowledgeInventoryPage legacy = await fx.Service.ListInventoryAsync(
            fx.ProfileId,
            new KnowledgeInventoryQuery { Skip = 0, Take = 25 },
            Manager());
        Assert.True(legacy.Total >= 80);
    }

    [Fact]
    public async Task ExecuteJob_FailsClosed_WhenProfileArchived()
    {
        Fixture fx = await CreateFixtureAsync();
        fx.Reader.Snapshots[ContentA] = Snapshot("1", "Title");
        await fx.Service.StartExtractionAsync(
            fx.ProfileId,
            new KnowledgeExtractionStartRequest
            {
                SiteRootKey = SiteA,
                Culture = "en-US",
                SourceIds = [fx.SourceId],
            },
            Manager());

        BusinessProfileDto profile = (await fx.Profiles.GetProfileAsync(fx.ProfileId))!;
        profile.Status = BusinessProfileStatus.Archived;
        await fx.Profiles.UpdateProfileAsync(
            profile,
            profile.Revision,
            new BusinessAuditDto
            {
                Id = Guid.NewGuid(),
                OccurredUtc = DateTime.UtcNow,
                ActorKey = Actor,
                Action = BusinessAuditAction.ProfileArchive,
                EntityKind = BusinessAuditEntityKind.Profile,
                EntityId = fx.ProfileId,
                ProfileId = fx.ProfileId,
                Detail = "test",
            });

        KnowledgeExtractionJobDto claimed = (await fx.Store.TryClaimNextAsync("w", DateTime.UtcNow.AddMinutes(5), DateTime.UtcNow))!;
        await fx.Service.ExecuteJobAsync(claimed.Id, "w");

        KnowledgeExtractionJobDto? failed = await fx.Store.GetJobAsync(claimed.Id);
        Assert.Equal(KnowledgeExtractionJobStates.Failed, failed!.State);
        Assert.Contains("archived", failed.FailureMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExecuteJob_FailsClosed_WhenWebsiteReassignedAway()
    {
        Fixture fx = await CreateFixtureAsync();
        fx.Reader.Snapshots[ContentA] = Snapshot("1", "Title");
        await fx.Service.StartExtractionAsync(
            fx.ProfileId,
            new KnowledgeExtractionStartRequest
            {
                SiteRootKey = SiteA,
                Culture = "en-US",
                SourceIds = [fx.SourceId],
            },
            Manager());

        IReadOnlyList<BusinessSiteAssignmentDto> assignments = await fx.Profiles.ListAssignmentsAsync(fx.ProfileId);
        foreach (BusinessSiteAssignmentDto assignment in assignments)
        {
            await fx.Profiles.DeleteAssignmentAsync(
                assignment.Id,
                assignment.Revision,
                new BusinessAuditDto
                {
                    Id = Guid.NewGuid(),
                    OccurredUtc = DateTime.UtcNow,
                    ActorKey = Actor,
                    Action = BusinessAuditAction.AssignmentClear,
                    EntityKind = BusinessAuditEntityKind.Assignment,
                    EntityId = assignment.Id,
                    ProfileId = fx.ProfileId,
                    Detail = "test",
                });
        }

        KnowledgeExtractionJobDto claimed = (await fx.Store.TryClaimNextAsync("w", DateTime.UtcNow.AddMinutes(5), DateTime.UtcNow))!;
        await fx.Service.ExecuteJobAsync(claimed.Id, "w");

        KnowledgeExtractionJobDto? failed = await fx.Store.GetJobAsync(claimed.Id);
        Assert.Equal(KnowledgeExtractionJobStates.Failed, failed!.State);
        Assert.Contains("assigned", failed.FailureMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExecuteJob_DoesNotExposeSensitiveExceptionText_InLogsFailuresOrApi()
    {
        const string sensitive = "SENSITIVE_PROPERTY_VALUE_kx_regression_9f3a";
        CapturingLogger logger = new();
        Fixture fx = await CreateFixtureAsync(logger: logger);
        fx.Reader.ThrowOnGet = new InvalidOperationException(
            $"Extractor blew up while reading '{sensitive}' from pageTitle.");

        await fx.Service.StartExtractionAsync(
            fx.ProfileId,
            new KnowledgeExtractionStartRequest
            {
                SiteRootKey = SiteA,
                Culture = "en-US",
                SourceIds = [fx.SourceId],
            },
            Manager());

        KnowledgeExtractionJobDto claimed = (await fx.Store.TryClaimNextAsync("w", DateTime.UtcNow.AddMinutes(5), DateTime.UtcNow))!;
        await fx.Service.ExecuteJobAsync(claimed.Id, "w");

        KnowledgeExtractionJobDto? job = await fx.Store.GetJobAsync(claimed.Id);
        Assert.DoesNotContain(sensitive, job!.FailureMessage ?? string.Empty, StringComparison.Ordinal);
        Assert.DoesNotContain(sensitive, job.ProgressJson ?? string.Empty, StringComparison.Ordinal);

        KnowledgeSourceDto? persistedSource = await fx.Profiles.GetKnowledgeSourceAsync(fx.SourceId);
        Assert.DoesNotContain(sensitive, persistedSource!.LastError ?? string.Empty, StringComparison.Ordinal);
        Assert.Equal(KnowledgeSourceStatus.Failed, persistedSource.Status);

        fx.Reader.ThrowOnGet = null; // clear so the API surface can be inspected without rethrowing
        KnowledgeSourceDetailView detail = await fx.Service.GetSourceDetailAsync(fx.SourceId, Manager());
        Assert.DoesNotContain(sensitive, detail.Source.LastError ?? string.Empty, StringComparison.Ordinal);
        Assert.DoesNotContain(sensitive, detail.Source.DisplayLabel ?? string.Empty, StringComparison.Ordinal);
        foreach (KnowledgeItemView item in detail.SampleItems)
            Assert.DoesNotContain(sensitive, item.ExtractedText ?? string.Empty, StringComparison.Ordinal);

        KnowledgeExtractionJobView? apiJob = await fx.Service.GetJobAsync(fx.ProfileId, claimed.Id, Manager());
        Assert.DoesNotContain(sensitive, apiJob!.FailureMessage ?? string.Empty, StringComparison.Ordinal);

        Assert.NotEmpty(logger.Entries);
        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Debug || e.Level == LogLevel.Warning || e.Level == LogLevel.Information);
        foreach (CapturedLog entry in logger.Entries)
        {
            Assert.DoesNotContain(sensitive, entry.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(sensitive, entry.ExceptionText ?? string.Empty, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task ExecuteJob_RevalidatesAuth_ImmediatelyBeforeCommit()
    {
        Fixture fx = await CreateFixtureAsync();
        fx.Reader.Snapshots[ContentA] = Snapshot("1", "Title");

        await fx.Service.StartExtractionAsync(
            fx.ProfileId,
            new KnowledgeExtractionStartRequest
            {
                SiteRootKey = SiteA,
                Culture = "en-US",
                SourceIds = [fx.SourceId],
            },
            Manager());

        // After enqueue/preflight calls: allow one more Ensure (start of ExtractOneSource), deny pre-commit.
        fx.Knowledge.DenyBrowseAfterCalls = fx.Knowledge.CallCount + 1;

        KnowledgeExtractionJobDto claimed = (await fx.Store.TryClaimNextAsync("w", DateTime.UtcNow.AddMinutes(5), DateTime.UtcNow))!;
        await fx.Service.ExecuteJobAsync(claimed.Id, "w");

        Assert.Empty(await fx.Store.ListItemsBySourceAsync(fx.SourceId));
        KnowledgeSourceDto source = (await fx.Profiles.GetKnowledgeSourceAsync(fx.SourceId))!;
        Assert.Equal(KnowledgeSourceStatus.Inaccessible, source.Status);
        Assert.True(fx.Knowledge.CallCount > fx.Knowledge.DenyBrowseAfterCalls);
    }

    [Fact]
    public async Task TryReplaceSourceItems_RejectsCancelledJobAndWrongLeaseOwner()
    {
        Fixture fx = await CreateFixtureAsync();
        await fx.Service.StartExtractionAsync(
            fx.ProfileId,
            new KnowledgeExtractionStartRequest
            {
                SiteRootKey = SiteA,
                Culture = "en-US",
                SourceIds = [fx.SourceId],
            },
            Manager());
        KnowledgeExtractionJobDto claimed = (await fx.Store.TryClaimNextAsync("w", DateTime.UtcNow.AddMinutes(5), DateTime.UtcNow))!;
        KnowledgeSourceDto source = (await fx.Profiles.GetKnowledgeSourceAsync(fx.SourceId))!;

        bool wrongOwner = await fx.Store.TryReplaceSourceItemsAsync(
            source,
            source.Revision,
            [],
            new KnowledgeExtractionWriteFence(claimed.Id, "other-worker", claimed.Revision, DateTime.UtcNow),
            CancellationToken.None);
        Assert.False(wrongOwner);

        KnowledgeExtractionJobCancelResult cancel = await fx.Store.TryCancelAsync(claimed.Id, DateTime.UtcNow);
        Assert.True(cancel.Changed || cancel.Job?.CancelRequestedUtc is not null || cancel.AlreadyTerminal);

        KnowledgeExtractionJobDto after = (await fx.Store.GetJobAsync(claimed.Id))!;
        // Running+cancel-requested or already Cancelled both must refuse item commits.
        bool cancelled = await fx.Store.TryReplaceSourceItemsAsync(
            source,
            source.Revision,
            [],
            new KnowledgeExtractionWriteFence(after.Id, "w", after.Revision, DateTime.UtcNow),
            CancellationToken.None);
        Assert.False(cancelled);
    }

    [Fact]
    public async Task TryReplaceSourceItems_RejectsExpiredLease()
    {
        Fixture fx = await CreateFixtureAsync();
        fx.Reader.Snapshots[ContentA] = Snapshot("1", "Title");
        await fx.Service.StartExtractionAsync(
            fx.ProfileId,
            new KnowledgeExtractionStartRequest
            {
                SiteRootKey = SiteA,
                Culture = "en-US",
                SourceIds = [fx.SourceId],
            },
            Manager());
        KnowledgeExtractionJobDto claimed = (await fx.Store.TryClaimNextAsync("w", DateTime.UtcNow.AddMinutes(5), DateTime.UtcNow))!;

        KnowledgeSourceDto source = (await fx.Profiles.GetKnowledgeSourceAsync(fx.SourceId))!;
        var fence = new KnowledgeExtractionWriteFence(
            claimed.Id,
            "w",
            claimed.Revision,
            DateTime.UtcNow.AddHours(1));

        // Expire the lease before writing.
        claimed.LeaseExpiresUtc = DateTime.UtcNow.AddSeconds(-1);
        await fx.Store.TryHeartbeatAsync(claimed.Id, "w", claimed.Revision, claimed.LeaseExpiresUtc, DateTime.UtcNow);

        bool wrote = await fx.Store.TryReplaceSourceItemsAsync(
            source,
            source.Revision,
            [],
            fence with { NowUtc = DateTime.UtcNow },
            CancellationToken.None);
        Assert.False(wrote);
    }

    private static GenerationContentSnapshot Snapshot(string revision, string title, bool published = true) =>
        new()
        {
            ContentKey = ContentA,
            ContentTypeKey = TypeA,
            ContentTypeAlias = "home",
            ContentVersionId = revision,
            IsExcluded = false,
            IsPublished = published,
            PropertyValues = new Dictionary<string, string?> { ["pageTitle"] = title },
        };

    private sealed record Fixture(
        KnowledgeExtractionService Service,
        InMemoryKnowledgeExtractionStore Store,
        FakeKnowledgeContentValidator Knowledge,
        FakeContentReader Reader,
        InMemoryBusinessProfileStore Profiles,
        FakeAccessService Access,
        FakeUserResolver Users,
        FakeCultureCatalog Cultures,
        Guid ProfileId,
        Guid SourceId);

    private static async Task<Fixture> CreateFixtureAsync(
        bool includeUnsupportedOnly = false,
        ILogger<KnowledgeExtractionService>? logger = null)
    {
        var profiles = new InMemoryBusinessProfileStore();
        var access = new FakeAccessService { SettingsSection = true };
        var roots = new FakeWebsiteRootValidator();
        roots.ValidRoots.Add(SiteA);
        var cultures = new FakeCultureCatalog();
        var knowledge = new FakeKnowledgeContentValidator();
        knowledge.Existing.Add(ContentA);
        knowledge.ContentToSiteRoot[ContentA] = SiteA;
        var media = new FakeBrandMediaValidator();
        var profileService = new BusinessProfileService(profiles, access, roots, cultures, media, knowledge);

        IUser manager = Manager();
        var users = new FakeUserResolver();
        users.Users[manager.Key] = manager;

        BusinessProfileView profile = await profileService.CreateAsync(
            new BusinessProfileCreateRequest { DisplayName = "KX Co", Status = BusinessProfileStatus.Active },
            manager);
        await profileService.AssignSiteAsync(
            profile.Id,
            new BusinessSiteAssignmentRequest { SiteRootKey = SiteA },
            manager);
        KnowledgeSourceView source = await profileService.RegisterKnowledgeSourceAsync(
            profile.Id,
            new KnowledgeSourceWriteRequest
            {
                SourceKind = KnowledgeSourceKind.ContentNode,
                SiteRootKey = SiteA,
                ContentKey = ContentA,
                Culture = "en-US",
                DisplayLabel = "Home",
            },
            manager);

        var kxStore = new InMemoryKnowledgeExtractionStore(profiles);
        var reader = new FakeContentReader();
        var inventory = new FakeInventory();
        inventory.Items[ContentA] = new ContentInventoryItem
        {
            Key = ContentA,
            Name = "Home",
            DocumentTypeAlias = "home",
            SiteRootKey = SiteA,
            Culture = "en-US",
            PublicationStatus = PublicationStatuses.Published,
            UpdateDate = DateTimeOffset.UtcNow,
        };

        var service = new KnowledgeExtractionService(
            profiles,
            kxStore,
            access,
            roots,
            cultures,
            knowledge,
            inventory,
            reader,
            new FakeSchema(includeUnsupportedOnly),
            new FakeMappings(),
            new KnowledgePropertyExtractionRouter(
            [
                new ShortTextKnowledgePropertyExtractor(),
                new LongTextKnowledgePropertyExtractor(),
                new RichTextKnowledgePropertyExtractor(),
                new MultiUrlPickerKnowledgePropertyExtractor(),
                new BlockKnowledgePropertyExtractor(),
            ]),
            users,
            new OptionsMonitorStub(new ContentStudioKnowledgeExtractionOptions()),
            logger ?? NullLogger<KnowledgeExtractionService>.Instance);

        return new Fixture(service, kxStore, knowledge, reader, profiles, access, users, cultures, profile.Id, source.Id);
    }

    private sealed class FakeUserResolver : IKnowledgeExtractionUserResolver
    {
        public Dictionary<Guid, IUser> Users { get; } = new();

        public Task<IUser?> ResolveAsync(Guid userKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(Users.TryGetValue(userKey, out IUser? user) ? user : null);
    }

    private static IUser Manager() => new FakeUser
    {
        Key = Actor,
        AllowedSections = ["content", "settings"],
    };

    private sealed class FakeContentReader : IGenerationContentReader
    {
        public Dictionary<Guid, GenerationContentSnapshot> Snapshots { get; } = [];
        public Exception? ThrowOnGet { get; set; }

        public Task<GenerationContentSnapshot?> GetAsync(
            Guid contentKey,
            string? culture,
            CancellationToken cancellationToken = default)
        {
            if (ThrowOnGet is not null)
                throw ThrowOnGet;
            return Task.FromResult(Snapshots.TryGetValue(contentKey, out GenerationContentSnapshot? s) ? s : null);
        }
    }

    private sealed record CapturedLog(LogLevel Level, string Message, string? ExceptionText);

    private sealed class CapturingLogger : ILogger<KnowledgeExtractionService>
    {
        public List<CapturedLog> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true; // include Debug to prove sensitive text is still absent

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Entries.Add(new CapturedLog(
                logLevel,
                formatter(state, exception),
                exception is null ? null : exception.ToString()));
        }
    }

    private sealed class FakeInventory : IContentInventoryService
    {
        public Dictionary<Guid, ContentInventoryItem> Items { get; } = [];

        public Task<ContentInventoryPage> GetPageAsync(
            IUser user,
            ContentInventoryQuery query,
            CancellationToken cancellationToken = default)
        {
            ContentInventoryItem[] items = Items.Values
                .Where(i => query.SiteRootKey is null || i.SiteRootKey == query.SiteRootKey)
                .ToArray();
            return Task.FromResult(new ContentInventoryPage
            {
                Items = items,
                Total = items.Length,
                Skip = 0,
                Take = items.Length,
                Truncated = false,
                Scanned = items.Length,
            });
        }

        public Task<ContentInventoryItem?> GetItemAsync(
            IUser user,
            Guid contentKey,
            string? culture,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.TryGetValue(contentKey, out ContentInventoryItem? item) ? item : null);
    }

    private sealed class FakeSchema(bool unsupportedOnly) : ISchemaDiscoveryService
    {
        public Task<SchemaSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
        {
            List<PropertyCapability> properties = unsupportedOnly
                ?
                [
                    new PropertyCapability
                    {
                        Alias = "heroImage",
                        Name = "Hero",
                        DataTypeKey = Guid.NewGuid(),
                        PropertyEditorAlias = "Umbraco.MediaPicker3",
                        Kind = PropertyEditorKind.MediaPicker,
                        Supported = true,
                    },
                ]
                :
                [
                    new PropertyCapability
                    {
                        Alias = "pageTitle",
                        Name = "Title",
                        DataTypeKey = Guid.NewGuid(),
                        PropertyEditorAlias = "Umbraco.TextBox",
                        Kind = PropertyEditorKind.ShortText,
                        Supported = true,
                    },
                    new PropertyCapability
                    {
                        Alias = "mainBody",
                        Name = "Body",
                        DataTypeKey = Guid.NewGuid(),
                        PropertyEditorAlias = "Umbraco.RichText",
                        Kind = PropertyEditorKind.RichText,
                        Supported = true,
                    },
                    new PropertyCapability
                    {
                        Alias = "heroImage",
                        Name = "Hero",
                        DataTypeKey = Guid.NewGuid(),
                        PropertyEditorAlias = "Umbraco.MediaPicker3",
                        Kind = PropertyEditorKind.MediaPicker,
                        Supported = true,
                    },
                ];

            return Task.FromResult(new SchemaSnapshot
            {
                Fingerprint = "test",
                GeneratedUtc = DateTimeOffset.UtcNow,
                DocumentTypes =
                [
                    new ContentTypeProfile
                    {
                        Key = TypeA,
                        Alias = "home",
                        Name = "Home",
                        IsElement = false,
                        Properties = properties,
                    },
                ],
                Coverage = new CapabilityCoverage
                {
                    PropertyCount = properties.Count,
                    SupportedCount = properties.Count,
                    UnsupportedCount = 0,
                    UnknownCount = 0,
                },
            });
        }
    }

    private sealed class FakeMappings : ISemanticMappingService
    {
        public Task<SemanticEffectiveMappingsResponse> GetEffectiveAsync(
            Guid contentTypeKey,
            Guid siteRootKey,
            string? culture,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new SemanticEffectiveMappingsResponse
            {
                SiteRootKey = siteRootKey,
                ContentTypeKey = contentTypeKey,
                ContentTypeAlias = "home",
                Culture = culture,
                DriftCount = 0,
                Mappings =
                [
                    new SemanticMappingView
                    {
                        Id = Guid.NewGuid(),
                        SiteRootKey = siteRootKey,
                        ScopeKind = "ContentType",
                        ContentTypeKey = contentTypeKey,
                        ContentTypeAlias = "home",
                        Culture = culture ?? string.Empty,
                        Role = SemanticRole.PageHeading,
                        Disposition = SemanticMappingDisposition.Property,
                        PropertyAlias = "pageTitle",
                        Source = "test",
                        BindingFingerprint = "fp",
                        Status = SemanticMappingStatus.Valid,
                        Revision = 1,
                        Confidence = "high",
                        IsWriteEligible = true,
                    },
                    new SemanticMappingView
                    {
                        Id = Guid.NewGuid(),
                        SiteRootKey = siteRootKey,
                        ScopeKind = "ContentType",
                        ContentTypeKey = contentTypeKey,
                        ContentTypeAlias = "home",
                        Culture = culture ?? string.Empty,
                        Role = SemanticRole.MainContent,
                        Disposition = SemanticMappingDisposition.Property,
                        PropertyAlias = "mainBody",
                        Source = "test",
                        BindingFingerprint = "fp2",
                        Status = SemanticMappingStatus.Valid,
                        Revision = 1,
                        Confidence = "high",
                        IsWriteEligible = true,
                    },
                ],
            });

        public Task<IReadOnlyList<SemanticSuggestionView>> GetSuggestionsAsync(Guid contentTypeKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SemanticSuggestionView>>([]);
        public Task<IReadOnlyList<SemanticSuggestionView>> GetSuggestionsAsync(Guid contentTypeKey, Guid siteRootKey, string? culture, bool includeAlreadyDecided = false, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SemanticSuggestionView>>([]);
        public Task<SemanticMappingView> CreateAsync(SemanticMappingWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<SemanticMappingView> UpdateAsync(Guid id, SemanticMappingWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task DeleteAsync(Guid id, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<SemanticMappingView> PromoteSuggestionAsync(SemanticMappingWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<SemanticBulkPromoteResult> PromoteSuggestionsBulkAsync(SemanticBulkPromoteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<SemanticMappingView> ReconfirmAsync(Guid id, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<SemanticGuidanceView>> ListGuidanceAsync(Guid? siteRootKey, Guid? contentTypeKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SemanticGuidanceView>>([]);
        public Task<SemanticGuidanceView> CreateGuidanceAsync(SemanticGuidanceWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<SemanticGuidanceView> UpdateGuidanceAsync(Guid id, SemanticGuidanceWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task DeleteGuidanceAsync(Guid id, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<SemanticMappingExportDocument> ExportAsync(Guid? siteRootKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<SemanticImportPreviewResult> PreviewImportAsync(SemanticMappingExportDocument document, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<SemanticImportApplyResult> ApplyImportAsync(SemanticMappingExportDocument document, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<Guid?> GetMappingSiteRootKeyAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Guid?>(null);
        public Task<Guid?> GetGuidanceSiteRootKeyAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Guid?>(null);
        public ContentTypeProfile? FindType(SchemaSnapshot schema, Guid contentTypeKey) =>
            schema.DocumentTypes.FirstOrDefault(t => t.Key == contentTypeKey)
            ?? schema.ElementTypes.FirstOrDefault(t => t.Key == contentTypeKey);
    }

    private sealed class OptionsMonitorStub : IOptionsMonitor<ContentStudioKnowledgeExtractionOptions>
    {
        private readonly ContentStudioKnowledgeExtractionOptions _value;

        public OptionsMonitorStub(ContentStudioKnowledgeExtractionOptions value) => _value = value;

        public ContentStudioKnowledgeExtractionOptions CurrentValue => _value;
        public ContentStudioKnowledgeExtractionOptions Get(string? name) => _value;
        public IDisposable? OnChange(Action<ContentStudioKnowledgeExtractionOptions, string?> listener) => null;
    }
}
