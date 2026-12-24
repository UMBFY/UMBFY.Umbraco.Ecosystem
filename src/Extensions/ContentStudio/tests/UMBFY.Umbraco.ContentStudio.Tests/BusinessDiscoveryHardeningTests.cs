using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Umbraco.Cms.Core.Models.Membership;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class BusinessDiscoveryHardeningTests
{
  [Fact]
    public void JobContextJson_RoundTrips_CamelCase()
    {
        var context = new BusinessDiscoveryJobContext
        {
            ProfileId = Guid.NewGuid(),
            ProfileRevision = 3,
            SourceIds = [Guid.NewGuid()],
            ManualSourceIds = [Guid.NewGuid()],
            Scopes = [BusinessDiscoveryScopes.Company],
            IncludeCurrentDocuments = true,
            SourceFingerprints = new Dictionary<Guid, string> { [Guid.NewGuid()] = "fp" },
            ItemFingerprints = new Dictionary<Guid, string> { [Guid.NewGuid()] = "ifp" },
            ManualSourceRevisions = new Dictionary<Guid, int> { [Guid.NewGuid()] = 2 },
            ContentVersionIds = new Dictionary<Guid, string> { [Guid.NewGuid()] = "rev-1" },
            AuthorizedSourceIds = [Guid.NewGuid()],
            AuthorizedItemIds = [Guid.NewGuid()],
        };

        string json = BusinessDiscoveryJobContextJson.Serialize(context);
        Assert.Contains("\"profileId\"", json, StringComparison.Ordinal);
        Assert.Contains("\"sourceFingerprints\"", json, StringComparison.Ordinal);
        BusinessDiscoveryJobContext? roundTrip = BusinessDiscoveryJobContextJson.Deserialize(json);
        Assert.NotNull(roundTrip);
        Assert.Equal(context.ProfileId, roundTrip!.ProfileId);
        Assert.Equal(context.ManualSourceRevisions.First().Value, roundTrip.ManualSourceRevisions.First().Value);
    }

    [Fact]
    public async Task Execute_FailsClosed_WhenRequesterMissingOrBrowseRevoked_BeforeAi()
    {
        var harness = await DiscoveryHarness.CreateAsync(new FakeStructuredProvider(ValidOutput()));
        harness.Users.User = null;
        GenerationJobExecutionResult result = await harness.Executor.ExecuteAsync(harness.Job);
        Assert.False(result.Succeeded);
        Assert.Equal(GenerationJobFailureKinds.BlockedByPolicy, result.FailureKind);

        harness = await DiscoveryHarness.CreateAsync(new FakeStructuredProvider(ValidOutput()));
        harness.Access.DeniedSites.Add(DiscoveryHarness.SiteRootKey);
        result = await harness.Executor.ExecuteAsync(harness.Job);
        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task Execute_RevalidatesAuth_BeforeRetry()
    {
        var flaky = new FlakyStructuredProvider(ValidOutput(), failFirst: true);
        var harness = await DiscoveryHarness.CreateAsync(flaky);
        harness.KnowledgeValidator.DenyBrowseAfterCalls = 2;
        GenerationJobExecutionResult result = await harness.Executor.ExecuteAsync(harness.Job);
        Assert.False(result.Succeeded);
        Assert.Equal(GenerationJobFailureKinds.BlockedByPolicy, result.FailureKind);
    }

    [Fact]
    public void Validator_RejectsOmittedEvidence_NotInTransmittedBundle()
    {
        Guid source = Guid.NewGuid();
        Guid item = Guid.NewGuid();
        string json = JsonSerializer.Serialize(new
        {
            suggestions = new[]
            {
                new
                {
                    fieldPath = "business.company.companyName",
                    operationType = "set",
                    proposedValue = "X",
                    evidenceClass = BusinessDiscoveryEvidenceClass.SourceSupported,
                    reason = "cited",
                    knowledgeSourceIds = new[] { source.ToString("D") },
                    knowledgeItemIds = Array.Empty<string>(),
                },
            },
        });
        var result = BusinessDiscoveryOutputValidator.Validate(
            json,
            BusinessDiscoveryFieldCatalog.FieldPathsForScopes([BusinessDiscoveryScopes.Company]),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new Dictionary<Guid, Guid>(),
            false);
        Assert.False(result.Accepted);
    }

    [Fact]
    public void Validator_RejectsMismatchedItemSourceRelationship()
    {
        Guid sourceA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0001");
        Guid sourceB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbb0001");
        Guid item = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccc0001");
        string json = JsonSerializer.Serialize(new
        {
            suggestions = new[]
            {
                new
                {
                    fieldPath = "business.company.companyName",
                    operationType = "set",
                    proposedValue = "X",
                    evidenceClass = BusinessDiscoveryEvidenceClass.SourceSupported,
                    reason = "mismatch",
                    knowledgeSourceIds = new[] { sourceA.ToString("D") },
                    knowledgeItemIds = new[] { item.ToString("D") },
                },
            },
        });
        var result = BusinessDiscoveryOutputValidator.Validate(
            json,
            BusinessDiscoveryFieldCatalog.FieldPathsForScopes([BusinessDiscoveryScopes.Company]),
            new HashSet<Guid> { sourceA, sourceB },
            new HashSet<Guid> { item },
            new Dictionary<Guid, Guid> { [item] = sourceB },
            false);
        Assert.False(result.Accepted);
    }

    [Fact]
    public void ContextAssembler_ScopeSnippet_ExcludesOutOfScopeFields()
    {
        var business = new BusinessDocument
        {
            Company = { CompanyName = "SecretName", Contact = { Email = "in@scope.test" } },
        };
        BusinessDiscoveryContextBundle bundle = BusinessDiscoveryContextAssembler.Assemble(
            [],
            [],
            new Dictionary<Guid, string>(),
            business,
            new BrandDocument { Identity = { BrandName = "SecretBrand" } },
            [BusinessDiscoveryScopes.Contact],
            includeCurrentDocuments: true);
        string text = bundle.EvidenceBlocks.Single(b => b.Kind == "current-profile").Text;
        Assert.Contains("contact.email", text, StringComparison.Ordinal);
        Assert.DoesNotContain("SecretName", text, StringComparison.Ordinal);
        Assert.DoesNotContain("SecretBrand", text, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(CatalogPaths))]
    public void FieldPathApplier_Supports_AllCatalogPaths(string path)
    {
        var business = new BusinessDocument();
        var brand = new BrandDocument();
        Assert.True(BusinessDiscoveryFieldPathApplier.TryGetCurrentValue(business, brand, path, out _));
        Assert.True(BusinessDiscoveryFieldPathApplier.TryApply(business, brand, path, BusinessDiscoveryOperationTypes.Set, "test", out _));
    }

    public static IEnumerable<object[]> CatalogPaths() =>
        BusinessDiscoveryFieldCatalog.FieldPathsForScopes(BusinessDiscoveryScopes.All).Select(p => new object[] { p });

    [Fact]
    public async Task Execute_DoesNotExposeSensitiveExceptionText()
    {
        const string sensitive = "SENSITIVE_DISCOVERY_VALUE_9f3a";
        var throwing = new ThrowingStructuredProvider(sensitive);
        var harness = await DiscoveryHarness.CreateAsync(throwing);
        GenerationJobExecutionResult result = await harness.Executor.ExecuteAsync(harness.Job);
        Assert.False(result.Succeeded);
        Assert.DoesNotContain(sensitive, result.FailureMessageScrubbed ?? string.Empty, StringComparison.Ordinal);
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
                    knowledgeSourceIds = new[] { DiscoveryHarness.SourceId.ToString("D") },
                    knowledgeItemIds = new[] { DiscoveryHarness.ItemId.ToString("D") },
                },
            },
        });

    private sealed class DiscoveryHarness
    {
        public static readonly Guid SourceId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0101");
        public static readonly Guid ItemId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbb0101");
        public static readonly Guid ProfileId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccc0101");
        public static readonly Guid SiteRootKey = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddd0101");

        public FakeKnowledgeExtractionUserResolver Users { get; }
        public FakeAccessService Access { get; }
        public FakeKnowledgeContentValidator KnowledgeValidator { get; }
        public BusinessDiscoveryJobExecutor Executor { get; }
        public GenerationJobDto Job { get; }

        private DiscoveryHarness(
            FakeKnowledgeExtractionUserResolver users,
            FakeAccessService access,
            FakeKnowledgeContentValidator knowledgeValidator,
            BusinessDiscoveryJobExecutor executor,
            GenerationJobDto job)
        {
            Users = users;
            Access = access;
            KnowledgeValidator = knowledgeValidator;
            Executor = executor;
            Job = job;
        }

        public static async Task<DiscoveryHarness> CreateAsync(IContentStudioAiProvider provider)
        {
            var jobs = new InMemoryGenerationJobStore();
            var discovery = new InMemoryBusinessDiscoveryProposalStore(jobs);
            var profiles = new InMemoryBusinessProfileStore();
            var knowledge = new InMemoryKnowledgeExtractionStore(profiles);
            var registry = new ContentStudioAiProviderRegistry(
                [provider],
                NullLogger<ContentStudioAiProviderRegistry>.Instance);
            var access = new FakeAccessService { SettingsSection = true };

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
                Audit(now));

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
                null,
                null,
                Audit(now));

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
            await profiles.InsertKnowledgeSourceAsync(source, Audit(now));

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
                ProviderId = provider.ProviderId,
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
            await BusinessDiscoveryGuardFactory.SeedConsentAsync(connections, job.ProviderConnectionId, SiteRootKey);
            var users = new FakeKnowledgeExtractionUserResolver { User = new FakeUser { Key = job.RequestedByPrincipalKey } };
            var executor = new BusinessDiscoveryJobExecutor(
                profiles,
                knowledge,
                registry,
                new StubConnections(),
                discovery,
                users,
                BusinessDiscoveryGuardFactory.Create(profiles, access, connections, knowledgeValidator),
                new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions()),
                NullLogger<BusinessDiscoveryJobExecutor>.Instance);

            return new DiscoveryHarness(users, access, knowledgeValidator, executor, job);
        }

        private static BusinessAuditDto Audit(DateTime now) =>
            new()
            {
                Id = Guid.NewGuid(),
                OccurredUtc = now,
                ActorKey = Guid.NewGuid(),
                Action = BusinessAuditAction.ProfileCreate,
                EntityKind = BusinessAuditEntityKind.Profile,
                EntityId = ProfileId,
                ProfileId = ProfileId,
                Detail = "test",
            };
    }

    private sealed class FlakyStructuredProvider : IContentStudioAiProvider, IAiStructuredGenerator
    {
        private readonly string _output;
        private readonly bool _failFirst;
        private int _calls;

        public FlakyStructuredProvider(string output, bool failFirst) { _output = output; _failFirst = failFirst; }
        public string ProviderId => FakeStructuredProvider.Id;
        public string ContractVersion => ContentStudioAiContractVersions.Current;
        public AiProviderDescriptor GetDescriptor() => new FakeStructuredProvider(_output).GetDescriptor();
        public Task<AiStructuredGenerationResult> GenerateStructuredAsync(
            AiResolvedConnection connection,
            AiStructuredGenerationRequest request,
            CancellationToken cancellationToken = default)
        {
            if (_failFirst && Interlocked.Increment(ref _calls) == 1)
                throw new InvalidOperationException("transient");
            return new FakeStructuredProvider(_output).GenerateStructuredAsync(connection, request, cancellationToken);
        }
    }

    private sealed class ThrowingStructuredProvider : IContentStudioAiProvider, IAiStructuredGenerator
    {
        private readonly string _sensitive;
        public ThrowingStructuredProvider(string sensitive) => _sensitive = sensitive;
        public string ProviderId => FakeStructuredProvider.Id;
        public string ContractVersion => ContentStudioAiContractVersions.Current;
        public AiProviderDescriptor GetDescriptor() => new FakeStructuredProvider("{}").GetDescriptor();
        public Task<AiStructuredGenerationResult> GenerateStructuredAsync(
            AiResolvedConnection connection,
            AiStructuredGenerationRequest request,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException(_sensitive);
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