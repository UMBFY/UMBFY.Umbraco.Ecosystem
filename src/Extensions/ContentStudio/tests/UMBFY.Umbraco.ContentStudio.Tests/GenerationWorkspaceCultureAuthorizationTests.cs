using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Credentials;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Semantics;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Umbraco.Cms.Core.Models.Membership;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>
/// M3.10.6: users who retain document Browse/Update but lose a language must not preview plans,
/// load readiness content or run context preflight for that culture (including omitted culture).
/// </summary>
public sealed class GenerationWorkspaceCultureAuthorizationTests
{
    private static readonly Guid ContentKey = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbb0001");
    private static readonly Guid SiteRoot = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0001");
    private static readonly Guid Actor = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccc0001");

    [Fact]
    public async Task PreviewPlan_LanguageRevoked_ThrowsBeforeContentRead()
    {
        (GenerationWorkspaceService service, TrackingContentReader reader, FakeCultureCatalog cultures) = Create();
        cultures.UserDeniedCultures[Actor] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "da-DK" };
        IUser user = new FakeUser { Key = Actor };

        await Assert.ThrowsAsync<GenerationJobValidationException>(() =>
            service.PreviewPlanAsync(
                new GenerationPlanPreviewRequest
                {
                    ContentKey = ContentKey,
                    SiteRootKey = SiteRoot,
                    Culture = "da-DK",
                    Operation = GenerationWorkspaceOperations.Seo,
                },
                user));

        Assert.Equal(0, reader.Reads);
    }

    [Fact]
    public async Task PreviewPlan_OmittedCulture_RequiresAllCulturesAccess()
    {
        (GenerationWorkspaceService service, TrackingContentReader reader, FakeCultureCatalog cultures) = Create();
        cultures.AllowAllCulturesSentinel = false;
        IUser user = new FakeUser { Key = Actor };

        await Assert.ThrowsAsync<GenerationJobValidationException>(() =>
            service.PreviewPlanAsync(
                new GenerationPlanPreviewRequest
                {
                    ContentKey = ContentKey,
                    SiteRootKey = SiteRoot,
                    Culture = null,
                    Operation = GenerationWorkspaceOperations.Seo,
                },
                user));

        Assert.Equal(0, reader.Reads);
    }

    [Fact]
    public async Task GetReadiness_LanguageRevoked_DoesNotLoadContent_AndReportsIssue()
    {
        (GenerationWorkspaceService service, TrackingContentReader reader, FakeCultureCatalog cultures) = Create();
        cultures.UserDeniedCultures[Actor] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "en-US" };
        IUser user = new FakeUser { Key = Actor };

        GenerationReadinessView view = await service.GetReadinessAsync(ContentKey, SiteRoot, "en-US", user);

        Assert.Equal(0, reader.Reads);
        Assert.False(view.Ready);
        Assert.Contains(view.Issues, i => i.Code == "permission-language");
    }

    [Fact]
    public async Task ContextPreflight_LanguageRevoked_ThrowsBeforeContentRead()
    {
        (GenerationWorkspaceService service, TrackingContentReader reader, FakeCultureCatalog cultures) = Create();
        cultures.UserDeniedCultures[Actor] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "da-DK" };
        IUser user = new FakeUser { Key = Actor };

        await Assert.ThrowsAsync<GenerationJobValidationException>(() =>
            service.ContextPreflightAsync(
                new ContextIntelligencePreflightRequest
                {
                    ContentKey = ContentKey,
                    SiteRootKey = SiteRoot,
                    Culture = "da-DK",
                },
                user));

        Assert.Equal(0, reader.Reads);
    }

    private static (GenerationWorkspaceService Service, TrackingContentReader Reader, FakeCultureCatalog Cultures) Create()
    {
        var reader = new TrackingContentReader();
        var cultures = new FakeCultureCatalog { AllowAllCulturesSentinel = true };
        var service = new GenerationWorkspaceService(
            new FakeAccessService(),
            reader,
            new StubPlanBuilder(),
            new EmptySchema(),
            new EmptyMappings(),
            new EmptyProviders(),
            new EmptyConnections(),
            new PermissiveConsent(),
            new EmptyKeyRing(),
            new NullContextIntelligenceAssembler(),
            new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions { Enabled = true }),
            cultures);

        return (service, reader, cultures);
    }

    private sealed class TrackingContentReader : IGenerationContentReader
    {
        public int Reads { get; private set; }

        public Task<GenerationContentSnapshot?> GetAsync(
            Guid contentKey,
            string? culture,
            CancellationToken cancellationToken = default)
        {
            Reads++;
            return Task.FromResult<GenerationContentSnapshot?>(new GenerationContentSnapshot
            {
                ContentKey = contentKey,
                ContentTypeKey = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddd0001"),
                ContentTypeAlias = "contentPage",
                ContentVersionId = "v1",
                UpdateUtc = DateTime.UtcNow,
                IsExcluded = false,
                PropertyValues = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase),
            });
        }
    }

    private sealed class StubPlanBuilder : IGenerationPlanBuilder
    {
        public Task<GenerationPlan> BuildAsync(
            GenerationContentSnapshot content,
            Guid siteRootKey,
            string? culture,
            IReadOnlyList<string> roles,
            string? schemaFingerprint,
            int mappingRevision,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new GenerationPlan
            {
                ContentKey = content.ContentKey,
                ContentTypeKey = content.ContentTypeKey,
                ContentTypeAlias = content.ContentTypeAlias,
                Culture = culture ?? string.Empty,
                ContentVersionId = content.ContentVersionId,
                ContentUpdateUtc = content.UpdateUtc,
                SchemaFingerprint = schemaFingerprint ?? string.Empty,
                MappingRevision = mappingRevision,
                Items = [],
                Unsupported = [],
            });
    }

    private sealed class EmptySchema : ISchemaDiscoveryService
    {
        public Task<SchemaSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new SchemaSnapshot
            {
                Fingerprint = "fp",
                GeneratedUtc = DateTimeOffset.UtcNow,
                DocumentTypes = [],
                ElementTypes = [],
                Coverage = new CapabilityCoverage
                {
                    PropertyCount = 0,
                    SupportedCount = 0,
                    UnsupportedCount = 0,
                    UnknownCount = 0,
                },
            });
    }

    private sealed class EmptyMappings : ISemanticMappingService
    {
        public Task<SemanticEffectiveMappingsResponse> GetEffectiveAsync(
            Guid contentTypeKey, Guid siteRootKey, string? culture, CancellationToken cancellationToken = default) =>
            Task.FromResult(new SemanticEffectiveMappingsResponse
            {
                SiteRootKey = siteRootKey,
                ContentTypeKey = contentTypeKey,
                ContentTypeAlias = "contentPage",
                Culture = culture,
                Mappings = [],
                DriftCount = 0,
            });

        public Task<IReadOnlyList<SemanticSuggestionView>> GetSuggestionsAsync(
            Guid contentTypeKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SemanticSuggestionView>>([]);

        public Task<IReadOnlyList<SemanticSuggestionView>> GetSuggestionsAsync(
            Guid contentTypeKey, Guid siteRootKey, string? culture, bool includeAlreadyDecided = false,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SemanticSuggestionView>>([]);

        public Task<SemanticMappingView> CreateAsync(SemanticMappingWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<SemanticMappingView> PromoteSuggestionAsync(SemanticMappingWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<SemanticBulkPromoteResult> PromoteSuggestionsBulkAsync(SemanticBulkPromoteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<SemanticMappingView> UpdateAsync(Guid id, SemanticMappingWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task DeleteAsync(Guid id, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<SemanticMappingView> ReconfirmAsync(Guid id, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Guid?> GetMappingSiteRootKeyAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Guid?>(null);

        public Task<Guid?> GetGuidanceSiteRootKeyAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Guid?>(null);

        public Task<IReadOnlyList<SemanticGuidanceView>> ListGuidanceAsync(
            Guid? siteRootKey, Guid? contentTypeKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SemanticGuidanceView>>([]);

        public Task<SemanticGuidanceView> CreateGuidanceAsync(
            SemanticGuidanceWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<SemanticGuidanceView> UpdateGuidanceAsync(
            Guid id, SemanticGuidanceWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task DeleteGuidanceAsync(Guid id, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<SemanticMappingExportDocument> ExportAsync(Guid? siteRootKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<SemanticImportPreviewResult> PreviewImportAsync(SemanticMappingExportDocument document, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<SemanticImportApplyResult> ApplyImportAsync(SemanticMappingExportDocument document, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public ContentTypeProfile? FindType(SchemaSnapshot schema, Guid contentTypeKey) => null;
    }

    private sealed class EmptyProviders : IContentStudioAiProviderRegistry
    {
        public IReadOnlyList<AiProviderDescriptor> GetAvailableProviders() => [];

        public IReadOnlyList<ContentStudioAiProviderRejection> GetRejectedProviders() => [];

        public IContentStudioAiProvider? FindProvider(string providerId) => null;
    }

    private sealed class EmptyConnections : IAiConnectionService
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
            throw new NotSupportedException();

        public Task<int> ReconcileProviderAvailabilityAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(0);

        public Task<AiResolvedConnection> ResolveForOutboundAsync(
            Guid id, AiOutboundPurpose purpose, Guid siteRootKey, Guid? actingUserKey = null, AiModelUse? model = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<AiConnectionTestResult> TestAsync(Guid id, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<AiModelDiscoveryResult> DiscoverModelsAsync(Guid id, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class EmptyKeyRing : IAiKeyRingHealthService
    {
        public Task<AiKeyRingHealth> CheckAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new AiKeyRingHealth(
                AiKeyRingState.Healthy,
                "ok",
                "fp",
                DateTimeOffset.UtcNow));

        public Task EnsureCredentialOperationsAllowedAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
