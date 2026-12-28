using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Umbraco.Cms.Core.Models.Membership;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class BusinessDiscoveryJobExecutorTests
{
    [Fact]
    public async Task Execute_PersistsDiscoveryProposal_AndCompletesJob()
    {
        var harness = await Harness.CreateAsync(ValidOutput());
        GenerationJobExecutionResult result = await harness.Executor.ExecuteAsync(harness.Job);

        Assert.True(result.Succeeded);
        Assert.True(result.AlreadyCompleted);
        BusinessDiscoveryProposalDto? proposal = await harness.Discovery.GetAsync(result.ProposalId);
        Assert.NotNull(proposal);
        Assert.Equal(BusinessDiscoveryProposalStates.ReadyForReview, proposal!.State);

        IReadOnlyList<BusinessDiscoveryItemDto> items = await harness.Discovery.ListItemsAsync(result.ProposalId);
        Assert.Single(items);

        GenerationJobDto? job = await harness.Jobs.GetAsync(harness.Job.Id);
        Assert.Equal(GenerationJobStates.Completed, job!.State);
        Assert.Equal(result.ProposalId, job.ProposalId);
    }

    [Fact]
    public async Task Execute_RejectsInvalidOutput_WithoutProposal()
    {
        var harness = await Harness.CreateAsync(
            """{"suggestions":[{"fieldPath":"business.unknown.field","operationType":"set","proposedValue":"X","evidenceClass":"Inferred","reason":"x","knowledgeSourceIds":[],"knowledgeItemIds":[]}]}""");
        GenerationJobExecutionResult result = await harness.Executor.ExecuteAsync(harness.Job);
        Assert.False(result.Succeeded);
        Assert.Equal(GenerationJobFailureKinds.ValidationFailed, result.FailureKind);
        Assert.Null(await harness.Discovery.GetByJobIdAsync(harness.Job.Id));
    }

    [Fact]
    public async Task Execute_SaysSo_WhenThereIsNothingNew()
    {
        var harness = await Harness.CreateAsync("""{"suggestions":[]}""");
        GenerationJobExecutionResult result = await harness.Executor.ExecuteAsync(harness.Job);

        Assert.False(result.Succeeded);
        Assert.Equal(BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.NothingNew), result.FailureMessageScrubbed);
        Assert.Null(await harness.Discovery.GetByJobIdAsync(harness.Job.Id));
    }

    private static string ValidOutput() =>
        JsonSerializer.Serialize(new
        {
            suggestions = new[]
            {
                new
                {
                    fieldPath = "business.company.companyName",
                    operationType = "set",
                    proposedValue = "Acme Corp",
                    evidenceClass = BusinessDiscoveryEvidenceClass.SourceSupported,
                    reason = "About page title",
                    knowledgeSourceIds = new[] { Harness.SourceId.ToString("D") },
                    knowledgeItemIds = new[] { Harness.ItemId.ToString("D") },
                },
            },
        });

    private sealed class Harness
    {
        public static readonly Guid SourceId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0101");
        public static readonly Guid ItemId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbb0101");
        public static readonly Guid ProfileId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccc0101");
        public static readonly Guid SiteRootKey = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddd0101");

        private Harness(
            InMemoryGenerationJobStore jobs,
            InMemoryBusinessDiscoveryProposalStore discovery,
            BusinessDiscoveryJobExecutor executor,
            GenerationJobDto job)
        {
            Jobs = jobs;
            Discovery = discovery;
            Executor = executor;
            Job = job;
        }

        public InMemoryGenerationJobStore Jobs { get; }
        public InMemoryBusinessDiscoveryProposalStore Discovery { get; }
        public BusinessDiscoveryJobExecutor Executor { get; }
        public GenerationJobDto Job { get; }

        public static async Task<Harness> CreateAsync(string outputJson)
        {
            var jobs = new InMemoryGenerationJobStore();
            var discovery = new InMemoryBusinessDiscoveryProposalStore(jobs);
            var profiles = new InMemoryBusinessProfileStore();
            var knowledge = new InMemoryKnowledgeExtractionStore(profiles);
            var provider = new FakeStructuredProvider(outputJson);
            var registry = new ContentStudioAiProviderRegistry(
                [provider],
                NullLogger<ContentStudioAiProviderRegistry>.Instance);

            DateTime now = DateTime.UtcNow;
            await profiles.InsertProfileAsync(
                new BusinessProfileDto
                {
                    Id = ProfileId,
                    DisplayName = "Test",
                    Status = BusinessProfileStatus.Active,
                    BusinessDocumentJson = BusinessProfileDocumentSerializer.SerializeBusiness(new BusinessDocument()),
                    BrandDocumentJson = BusinessProfileDocumentSerializer.SerializeBrand(new BrandDocument()),
                    Revision = 1,
                    CreatedUtc = now,
                    CreatedBy = Guid.NewGuid(),
                    UpdatedUtc = now,
                    UpdatedBy = Guid.NewGuid(),
                },
                new BusinessAuditDto
                {
                    Id = Guid.NewGuid(),
                    OccurredUtc = now,
                    ActorKey = Guid.NewGuid(),
                    Action = BusinessAuditAction.ProfileCreate,
                    EntityKind = BusinessAuditEntityKind.Profile,
                    EntityId = ProfileId,
                    ProfileId = ProfileId,
                    Detail = "test",
                });

            await profiles.UpsertAssignmentAsync(
                new BusinessSiteAssignmentDto
                {
                    Id = Guid.NewGuid(),
                    ProfileId = ProfileId,
                    SiteRootKey = SiteRootKey,
                    Revision = 1,
                    CreatedUtc = now,
                    CreatedBy = Guid.NewGuid(),
                    UpdatedUtc = now,
                    UpdatedBy = Guid.NewGuid(),
                },
                previousForSite: null,
                expectedPreviousRevision: null,
                new BusinessAuditDto
                {
                    Id = Guid.NewGuid(),
                    OccurredUtc = now,
                    ActorKey = Guid.NewGuid(),
                    Action = BusinessAuditAction.AssignmentSet,
                    EntityKind = BusinessAuditEntityKind.Assignment,
                    EntityId = ProfileId,
                    ProfileId = ProfileId,
                    SiteRootKey = SiteRootKey,
                    Detail = "test",
                });

            var source = new KnowledgeSourceDto
            {
                Id = SourceId,
                ProfileId = ProfileId,
                SourceKind = KnowledgeSourceKind.ContentNode,
                ContentKey = Guid.NewGuid(),
                SiteRootKey = SiteRootKey,
                Culture = string.Empty,
                Status = KnowledgeSourceStatus.Extracted,
                ContentFingerprint = "fp-1",
                Revision = 1,
                CreatedUtc = now,
                CreatedBy = Guid.NewGuid(),
                UpdatedUtc = now,
                UpdatedBy = Guid.NewGuid(),
            };
            var knowledgeValidator = new FakeKnowledgeContentValidator();
            knowledgeValidator.Existing.Add(source.ContentKey);
            knowledgeValidator.ContentToSiteRoot[source.ContentKey] = SiteRootKey;

            await profiles.InsertKnowledgeSourceAsync(
                source,
                new BusinessAuditDto
                {
                    Id = Guid.NewGuid(),
                    OccurredUtc = now,
                    ActorKey = Guid.NewGuid(),
                    Action = BusinessAuditAction.KnowledgeRegister,
                    EntityKind = BusinessAuditEntityKind.KnowledgeSource,
                    EntityId = source.Id,
                    ProfileId = ProfileId,
                    SiteRootKey = SiteRootKey,
                    Detail = "test",
                });

            knowledge.SeedItem(new KnowledgeItemDto
            {
                Id = ItemId,
                ProfileId = ProfileId,
                SourceId = SourceId,
                SiteRootKey = SiteRootKey,
                ContentKey = source.ContentKey,
                PropertyAlias = "body",
                ExtractedText = "Acme Corp builds bridges.",
                ExtractionStatus = "Extracted",
                ContentFingerprint = "item-fp",
                Revision = 1,
                CreatedUtc = now,
                CreatedBy = Guid.NewGuid(),
                UpdatedUtc = now,
                UpdatedBy = Guid.NewGuid(),
                ExtractedUtc = now,
            });

            var context = new BusinessDiscoveryJobContext
            {
                ProfileId = ProfileId,
                ProfileRevision = 1,
                SourceIds = [SourceId],
                Scopes = [BusinessDiscoveryScopes.Company],
                IncludeCurrentDocuments = false,
                SourceFingerprints = new Dictionary<Guid, string> { [SourceId] = "fp-1" },
                AuthorizedSourceIds = [SourceId],
                AuthorizedItemIds = [ItemId],
                ItemFingerprints = new Dictionary<Guid, string> { [ItemId] = "item-fp" },
            };

            var job = new GenerationJobDto
            {
                Id = Guid.NewGuid(),
                State = GenerationJobStates.Running,
                Revision = 1,
                SiteRootKey = SiteRootKey,
                ContentKey = Guid.Empty,
                Culture = string.Empty,
                JobType = BusinessDiscoveryJobTypes.BusinessDiscovery,
                RequestedRolesJson = JsonSerializer.Serialize(context.Scopes),
                JobContextJson = BusinessDiscoveryJobContextJson.Serialize(context),
                RequestedByPrincipalKey = Guid.NewGuid(),
                ProviderConnectionId = Guid.NewGuid(),
                ProviderId = FakeStructuredProvider.Id,
                ModelId = "fake-model",
                PromptTemplateVersion = BusinessDiscoveryPromptTemplates.Version,
                IdempotencyKey = Guid.NewGuid().ToString("N"),
                AttemptCount = 1,
                MaxAttempts = 3,
                LeaseOwner = "worker",
                LeaseExpiresUtc = DateTime.UtcNow.AddMinutes(5),
                CorrelationId = Guid.NewGuid(),
                CreatedUtc = now,
                UpdatedUtc = now,
                ExpiresUtc = now.AddDays(30),
            };
            jobs.SeedRunning(job);

            var connections = new InMemoryAiConnectionStore();
            await BusinessDiscoveryGuardFactory.SeedConsentAsync(
                connections,
                job.ProviderConnectionId,
                SiteRootKey,
                CancellationToken.None);

            var users = new FakeKnowledgeExtractionUserResolver { User = new FakeUser { Key = job.RequestedByPrincipalKey } };
            BusinessDiscoveryAuthorizationGuard guard = BusinessDiscoveryGuardFactory.Create(
                profiles,
                connections: connections,
                knowledgeContent: knowledgeValidator);

            var executor = new BusinessDiscoveryJobExecutor(
                profiles,
                knowledge,
                registry,
                new StubConnections(),
                discovery,
                users,
                guard,
                new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions()),
                NullLogger<BusinessDiscoveryJobExecutor>.Instance);

            return new Harness(jobs, discovery, executor, job);
        }
    }

    private sealed class StubConnections : IAiConnectionService
    {
        public Task<IReadOnlyList<AiConnectionView>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AiConnectionView>>([]);
        public Task<IReadOnlyList<AiConnectionView>> ListAuthorizedAsync(IUser user, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AiConnectionView>>([]);
        public Task<AiConnectionView?> GetAsync(Guid id, Guid? actingUserKey = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<AiConnectionView?>(null);
        public Task<AiConnectionView> CreateAsync(AiConnectionWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<AiConnectionView> UpdateAsync(Guid id, AiConnectionWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<AiConnectionView> SetEnabledAsync(Guid id, bool enabled, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<AiConnectionView> ReplaceCredentialAsync(Guid id, AiCredentialWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<AiConnectionView> DeleteCredentialAsync(Guid id, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task DeleteAsync(Guid id, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
        public Task<int> ReconcileProviderAvailabilityAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(0);
        public Task<AiResolvedConnection> ResolveForOutboundAsync(
            Guid id,
            AiOutboundPurpose purpose,
            Guid siteRootKey,
            Guid? actingUserKey = null,
            AiModelUse? model = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new AiResolvedConnection(
                id.ToString("N"),
                FakeStructuredProvider.Id,
                "https://api.provider.example",
                "fake-model",
                new Dictionary<string, string>(StringComparer.Ordinal),
                "sk-test",
                null));
        public Task<AiConnectionTestResult> TestAsync(Guid id, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<AiModelDiscoveryResult> DiscoverModelsAsync(Guid id, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}