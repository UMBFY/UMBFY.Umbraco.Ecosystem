using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Ai.Credentials;
using UMBFY.Umbraco.ContentStudio.Ai.Egress;
using UMBFY.Umbraco.ContentStudio.Ai.Routing;
using UMBFY.Umbraco.ContentStudio.Licensing;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Authorization;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

/// <summary>Wires the real AI connection services over in-memory fakes. No database, no network.</summary>
internal sealed class AiTestContext
{
    public const string ProviderHost = "api.provider.example";
    public const string Endpoint = "https://api.provider.example/v1";

    // Synthetic test value; not a real credential for any service.
    public const string TestSecret = "test-secret-value-0123456789abcdef";

    public static readonly Guid Actor = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid SiteA = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    public static readonly Guid SiteB = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002");

    public AiTestContext(
        Action<ContentStudioAiOptions>? configure = null,
        IDataProtectionProvider? dataProtection = null,
        IContentStudioAiProvider? provider = null,
        bool providerInstalled = true,
        IContentStudioPlan? plan = null)
    {
        var options = new ContentStudioAiOptions
        {
            DurableKeyRingAttested = true,
            ApplicationName = "umbfy-tests",
            AllowedOutboundHosts = [ProviderHost],
        };
        configure?.Invoke(options);
        Options = new StaticOptionsMonitor<ContentStudioAiOptions>(options);

        Provider = provider ?? new FakeAiProvider();
        FakeProvider = Provider as FakeAiProvider;
        Store = new InMemoryAiConnectionStore();
        DataProtection = dataProtection ?? new EphemeralDataProtectionProvider();
        Registry = new ContentStudioAiProviderRegistry(
            providerInstalled ? [Provider] : Array.Empty<IContentStudioAiProvider>(),
            NullLogger<ContentStudioAiProviderRegistry>.Instance);
        Protector = new DataProtectionAiCredentialProtector(
            DataProtection, Options, NullLogger<DataProtectionAiCredentialProtector>.Instance);
        KeyRing = new AiKeyRingHealthService(
            Store, DataProtection, Protector, Options, NullLogger<AiKeyRingHealthService>.Instance);
        Validator = new AiOutboundEndpointValidator(Options);
        Consent = new AiTransmissionConsentService(Store, Options);
        Access = new FakeAccessService();
        Connections = new AiConnectionService(
            Store,
            RoutingStore,
            Registry,
            Protector,
            KeyRing,
            Validator,
            Consent,
            Access,
            Options,
            NullLogger<AiConnectionService>.Instance,
            plan);
        Routing = new AiRoutingService(RoutingStore, Store, Connections, Consent, Registry, plan);
        Audit = new AiConnectionAuditService(Store, Options, NullLogger<AiConnectionAuditService>.Instance);
    }

    public StaticOptionsMonitor<ContentStudioAiOptions> Options { get; }

    public IContentStudioAiProvider Provider { get; }

    /// <summary>Typed fake when the context was constructed with <see cref="FakeAiProvider"/> (default).</summary>
    public FakeAiProvider? FakeProvider { get; }

    public InMemoryAiConnectionStore Store { get; }

    public IDataProtectionProvider DataProtection { get; }

    public ContentStudioAiProviderRegistry Registry { get; }

    public DataProtectionAiCredentialProtector Protector { get; }

    public AiKeyRingHealthService KeyRing { get; }

    public AiOutboundEndpointValidator Validator { get; }

    public AiTransmissionConsentService Consent { get; }

    public FakeAccessService Access { get; }

    public AiConnectionService Connections { get; }

    public InMemoryAiRoutingStore RoutingStore { get; } = new();

    public AiRoutingService Routing { get; }

    public AiConnectionAuditService Audit { get; }

    public static AiConnectionWriteRequest ApiKeyRequest(string name = "Primary", Guid? site = null, string? secret = TestSecret) =>
        new()
        {
            ProviderId = FakeAiProvider.Id,
            DisplayName = name,
            EndpointBaseUrl = Endpoint,
            ModelId = "model-a",
            AuthenticationMode = nameof(AiAuthenticationMode.ApiKeyHeader),
            Settings = new Dictionary<string, string> { [FakeAiProvider.RegionFieldId] = "eu" },
            SiteScopeKey = site ?? Guid.Empty,
            Secret = secret,
        };

    public Task<AiConnectionView> CreateApiKeyConnectionAsync(string name = "Primary", Guid? site = null) =>
        Connections.CreateAsync(ApiKeyRequest(name, site), Actor);

    public Task<AiConsentView> GrantConsentAsync(Guid connectionId, Guid site) =>
        Consent.GrantAsync(
            new AiConsentGrantRequest
            {
                ConnectionId = connectionId,
                SiteRootKey = site,
                DataCategories = [AiConsentDataCategory.MappedTextFields, AiConsentDataCategory.BriefText],
                PolicyVersion = ContentStudioAiConstants.ConsentPolicyVersion,
                Acknowledged = true,
            },
            Actor);
}

internal sealed class StaticOptionsMonitor<T>(T value) : IOptionsMonitor<T>
{
    public T CurrentValue { get; set; } = value;

    public T Get(string? name) => CurrentValue;

    public IDisposable? OnChange(Action<T, string?> listener) => null;
}

internal sealed class FakeAccessService : IContentStudioAccessService
{
    public HashSet<Guid> DeniedSites { get; } = [];
    public HashSet<Guid> DeniedUpdate { get; } = [];
    public HashSet<Guid> DeniedMedia { get; } = [];
    /// <summary>Per-user browse denials keyed by principal key → content/site keys.</summary>
    public Dictionary<Guid, HashSet<Guid>> UserDeniedSites { get; } = new();
    public bool SettingsSection { get; set; } = true;

    public ContentAccessScope GetScope(IUser user) => ContentAccessScope.All;

    public Task<bool> CanBrowseAsync(IUser user, Guid contentKey, CancellationToken cancellationToken = default)
    {
        if (DeniedSites.Contains(contentKey))
            return Task.FromResult(false);
        if (UserDeniedSites.TryGetValue(user.Key, out HashSet<Guid>? denied) && denied.Contains(contentKey))
            return Task.FromResult(false);
        return Task.FromResult(true);
    }

    public Task<bool> CanUpdateAsync(IUser user, Guid contentKey, CancellationToken cancellationToken = default)
    {
        if (DeniedSites.Contains(contentKey))
            return Task.FromResult(false);
        if (UserDeniedSites.TryGetValue(user.Key, out HashSet<Guid>? denied) && denied.Contains(contentKey))
            return Task.FromResult(false);
        return Task.FromResult(!DeniedUpdate.Contains(contentKey));
    }

    public HashSet<Guid> DeniedCreate { get; } = [];

    public Task<bool> CanCreateAsync(IUser user, Guid parentKey, CancellationToken cancellationToken = default) =>
        Task.FromResult(!DeniedCreate.Contains(parentKey) && !DeniedSites.Contains(parentKey));

    public Task<bool> CanBrowseMediaAsync(IUser user, Guid mediaKey, CancellationToken cancellationToken = default) =>
        Task.FromResult(mediaKey != Guid.Empty && !DeniedMedia.Contains(mediaKey));

    public bool HasSettingsSection(IUser user) => SettingsSection;
}
