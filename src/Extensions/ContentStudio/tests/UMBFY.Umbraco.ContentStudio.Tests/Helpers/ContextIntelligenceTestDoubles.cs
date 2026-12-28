using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

internal static class ContextIntelligenceAssemblerFactory
{
    public static ContextIntelligenceAssembler Create(
        InMemoryBusinessProfileStore profiles,
        InMemoryKnowledgeExtractionStore knowledge,
        IContentStudioAccessService? access = null,
        FakeWebsiteRootValidator? websiteRoots = null,
        InMemoryAiConnectionStore? connections = null,
        IAiTransmissionConsentService? consent = null,
        IGenerationContentReader? contentReader = null)
    {
        access ??= (IContentStudioAccessService)new FakeAccessService { SettingsSection = true };
        websiteRoots ??= new FakeWebsiteRootValidator();
        var cultures = new FakeCultureCatalog { AllowAllCulturesSentinel = true };
        var profileService = new BusinessProfileService(
            profiles,
            access,
            websiteRoots,
            cultures,
            new FakeBrandMediaValidator(),
            new FakeKnowledgeContentValidator());
        connections ??= new InMemoryAiConnectionStore();
        consent ??= new PermissiveConsent();
        contentReader ??= new StubGenerationContentReaderForJobs(null);
        return new ContextIntelligenceAssembler(
            profiles,
            knowledge,
            profileService,
            cultures,
            websiteRoots,
            access,
            consent,
            connections,
            contentReader);
    }
}

/// <summary>Always returns an included bundle for executor paths that only exercise authorization/retry.</summary>
internal sealed class FixedContextIntelligenceAssembler : IContextIntelligenceAssembler
{
    public Task<ContextIntelligenceBundle> AssembleAsync(
        ContextIntelligenceRequest request,
        bool includeBusinessContext,
        IUser user,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(MinimalBundle());

    public Task<ContextIntelligenceBundle?> AssembleFromJobContextAsync(
        ContextIntelligenceJobContext jobContext,
        GenerationPlan plan,
        IUser user,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<ContextIntelligenceBundle?>(MinimalBundle());

    public Task<ContextIntelligencePreflightView> PreflightAsync(
        ContextIntelligencePreflightRequest request,
        GenerationPlan? plan,
        IUser user,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new ContextIntelligencePreflightView
        {
            BusinessContextAvailable = true,
            BusinessContextRequested = request.IncludeBusinessContext,
            SiteRootKey = request.SiteRootKey,
            Culture = request.Culture ?? string.Empty,
            BrandGuidelinesIncluded = false,
            SelectedKnowledge = [],
            ExcludedSources = [],
            GenerationObjective = GenerationObjectives.ImproveExisting,
            DataTransmissionCategories = [],
            ConsentRecorded = true,
            ConsentIncludesBusinessKnowledge = true,
            RequiresConsentAcknowledgement = false,
            EstimatedContextChars = 10,
            EstimatedTokens = 3,
        });

    private static ContextIntelligenceBundle MinimalBundle() =>
        new()
        {
            Included = true,
            Segments =
            [
                new ContextIntelligenceBusinessSegment { Label = "business-facts", Text = "Acme" },
            ],
            Manifest = new ContextIntelligenceManifest
            {
                KnowledgeItemFingerprints = new Dictionary<Guid, string>(),
                SourceFingerprints = new Dictionary<Guid, string>(),
                ManualSourceRevisions = new Dictionary<Guid, int>(),
                ContentVersionIds = new Dictionary<Guid, string>(),
            },
            Selection = new ContextIntelligenceSelection(),
            TotalChars = 4,
        };
}

internal sealed class RevokingConsentOnRetry : IAiTransmissionConsentService
{
    private int _consentChecks;

    public AiConsentPolicyView GetPolicy() => new PermissiveConsent().GetPolicy();

    public Task<IReadOnlyList<AiConsentView>> ListAsync(
        Guid? connectionId,
        Guid? siteRootKey,
        CancellationToken cancellationToken = default) =>
        new PermissiveConsent().ListAsync(connectionId, siteRootKey, cancellationToken);

    public Task<AiConsentView?> GetAsync(Guid consentId, CancellationToken cancellationToken = default) =>
        new PermissiveConsent().GetAsync(consentId, cancellationToken);

    public Task<AiConsentView> GrantAsync(AiConsentGrantRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<AiConsentView> RevokeAsync(Guid consentId, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<int> InvalidateAsync(
        Guid connectionId,
        Guid? siteRootKey,
        string reason,
        Guid actorKey,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(0);

    public Task<bool> HasValidConsentAsync(Guid connectionId, Guid siteRootKey, CancellationToken cancellationToken = default) =>
        Task.FromResult(Interlocked.Increment(ref _consentChecks) == 1);
}

internal sealed class CallCountAccessService : IContentStudioAccessService
{
    private readonly FakeAccessService _inner = new() { SettingsSection = true };
    private int _browseChecks;
    public int DenyBrowseAfterCall { get; set; }

    public HashSet<Guid> DeniedSites => _inner.DeniedSites;
    public HashSet<Guid> DeniedUpdate => _inner.DeniedUpdate;

    public ContentAccessScope GetScope(IUser user) => _inner.GetScope(user);

    public Task<bool> CanBrowseAsync(IUser user, Guid contentKey, CancellationToken cancellationToken = default)
    {
        int n = Interlocked.Increment(ref _browseChecks);
        if (DenyBrowseAfterCall > 0 && n > DenyBrowseAfterCall)
            return Task.FromResult(false);
        return _inner.CanBrowseAsync(user, contentKey, cancellationToken);
    }

    public Task<bool> CanUpdateAsync(IUser user, Guid contentKey, CancellationToken cancellationToken = default) =>
        _inner.CanUpdateAsync(user, contentKey, cancellationToken);

    public Task<bool> CanCreateAsync(IUser user, Guid parentKey, CancellationToken cancellationToken = default) =>
        Task.FromResult(true);

    public Task<bool> CanBrowseMediaAsync(IUser user, Guid mediaKey, CancellationToken cancellationToken = default) =>
        _inner.CanBrowseMediaAsync(user, mediaKey, cancellationToken);

    public bool HasSettingsSection(IUser user) => _inner.HasSettingsSection(user);
}

internal sealed class NullContextIntelligenceAssembler : IContextIntelligenceAssembler
{
    public Task<ContextIntelligenceBundle> AssembleAsync(
        ContextIntelligenceRequest request,
        bool includeBusinessContext,
        IUser user,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new ContextIntelligenceBundle
        {
            Included = false,
            Segments = [],
            Manifest = new ContextIntelligenceManifest
            {
                KnowledgeItemFingerprints = new Dictionary<Guid, string>(),
                SourceFingerprints = new Dictionary<Guid, string>(),
                ManualSourceRevisions = new Dictionary<Guid, int>(),
                ContentVersionIds = new Dictionary<Guid, string>(),
            },
            Selection = new ContextIntelligenceSelection(),
            TotalChars = 0,
        });

    public Task<ContextIntelligenceBundle?> AssembleFromJobContextAsync(
        ContextIntelligenceJobContext jobContext,
        GenerationPlan plan,
        IUser user,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<ContextIntelligenceBundle?>(null);

    public Task<ContextIntelligencePreflightView> PreflightAsync(
        ContextIntelligencePreflightRequest request,
        GenerationPlan? plan,
        IUser user,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new ContextIntelligencePreflightView
        {
            BusinessContextAvailable = false,
            BusinessContextRequested = request.IncludeBusinessContext,
            SiteRootKey = request.SiteRootKey,
            Culture = request.Culture ?? string.Empty,
            BrandGuidelinesIncluded = false,
            SelectedKnowledge = [],
            ExcludedSources = [],
            GenerationObjective = GenerationObjectives.ImproveExisting,
            DataTransmissionCategories = [],
            ConsentRecorded = false,
            ConsentIncludesBusinessKnowledge = false,
            RequiresConsentAcknowledgement = false,
            EstimatedContextChars = 0,
            EstimatedTokens = 0,
        });
}

internal sealed class StubGenerationContentReaderForJobs(GenerationContentSnapshot? snapshot) : IGenerationContentReader
{
    public Task<GenerationContentSnapshot?> GetAsync(Guid contentKey, string? culture, CancellationToken cancellationToken = default) =>
        Task.FromResult(snapshot);
}