using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Api;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Inventory;
using UMBFY.Umbraco.ContentStudio.Inventory.Models;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Web.Common.Authorization;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>
/// Runs the real controllers through the ASP.NET Core routing and authorization pipeline. Umbraco's back-office and
/// Content section policies are stood in for by equivalents with the same names, so this proves the endpoints are
/// bound to them and deny by default; the live host check proves Umbraco's own policy definitions.
/// </summary>
public sealed class ContentStudioEndpointAuthorizationTests : IAsyncLifetime
{
    private static readonly Guid KnownComponentKey = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private static readonly string[] ReadUrls =
    [
        "/umbraco/management/api/v1/umbfy/content-studio/status",
        "/umbraco/management/api/v1/umbfy/content-studio/overview",
        "/umbraco/management/api/v1/umbfy/content-studio/schema",
        "/umbraco/management/api/v1/umbfy/content-studio/component-intelligence",
        "/umbraco/management/api/v1/umbfy/content-studio/component-intelligence/scoped?siteRootKey=aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa&culture=en-US",
        $"/umbraco/management/api/v1/umbfy/content-studio/component-intelligence/{KnownComponentKey:D}",
        "/umbraco/management/api/v1/umbfy/content-studio/inventory",
        "/umbraco/management/api/v1/umbfy/content-studio/health/summary",
        "/umbraco/management/api/v1/umbfy/content-studio/health",
    ];

    private IHost? _host;
    private HttpClient? _client;

    public async Task InitializeAsync()
    {
        _host = await new HostBuilder()
            .ConfigureWebHost(web =>
            {
                web.UseTestServer();
                web.ConfigureServices(services =>
                {
                    services.AddSingleton<IContentStudioModule, ContentStudioModule>();
                    services.AddSingleton<ISchemaDiscoveryService, FakeSchemaDiscoveryService>();
                    services.AddSingleton<IComponentIntelligenceService, FakeComponentIntelligenceService>();
                    services.AddSingleton<IContentInventoryService, FakeContentInventoryService>();
                    services.AddSingleton<IContentHealthAssessmentService, FakeContentHealthAssessmentService>();
                    services.AddSingleton<IBackOfficeSecurityAccessor, FakeBackOfficeSecurityAccessor>();
                    // Controllers from the package assembly are discovered; register job deps so the host can construct them.
                    services.AddSingleton<UMBFY.Umbraco.ContentStudio.Jobs.IGenerationJobService, UnavailableGenerationJobService>();
                    services.AddAuthentication(TestAuthHandler.SchemeName)
                        .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
                    services.AddAuthorization(options =>
                    {
                        options.AddPolicy(AuthorizationPolicies.UmbracoFeatureEnabled, p => p.RequireAssertion(_ => true));
                        options.AddPolicy(AuthorizationPolicies.BackOfficeAccess, p => p.RequireAuthenticatedUser());
                        options.AddPolicy(
                            AuthorizationPolicies.SectionAccessContent,
                            p => p.RequireAuthenticatedUser().RequireClaim(TestAuthHandler.SectionClaim, "content"));
                    });
                    services.AddControllers(mvc => mvc.Conventions.Add(new UmbracoHostConvention()))
                        .AddApplicationPart(typeof(ContentStudioStatusController).Assembly);
                    services.AddApiVersioning().AddMvc();
                });
                web.Configure(app =>
                {
                    app.UseRouting();
                    app.UseAuthentication();
                    app.UseAuthorization();
                    app.UseEndpoints(endpoints => endpoints.MapControllers());
                });
            })
            .StartAsync();
        _client = _host.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        if (_host is not null)
        {
            await _host.StopAsync();
            _host.Dispose();
        }
    }

    [Theory]
    [MemberData(nameof(AllReadUrls))]
    public async Task AnonymousCaller_IsChallenged(string url)
    {
        using HttpResponseMessage response = await _client!.GetAsync(url);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(AllReadUrls))]
    public async Task BackOfficeUserWithoutContentSection_IsForbidden(string url)
    {
        using HttpResponseMessage response = await SendAs(TestAuthHandler.UserWithoutContentSection, url);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task BackOfficeUserWithContentSection_ReadsPackageStatus()
    {
        using HttpResponseMessage response = await SendAs(TestAuthHandler.ContentEditor, ReadUrls[0]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(ContentStudioConstants.PackageId, body.RootElement.GetProperty("packageId").GetString());
        Assert.Equal(new ContentStudioModule().Version, body.RootElement.GetProperty("version").GetString());
    }

    [Theory]
    [InlineData("/umbraco/management/api/v1/umbfy/content-studio/schema")]
    [InlineData("/umbraco/management/api/v1/umbfy/content-studio/component-intelligence")]
    [InlineData("/umbraco/management/api/v1/umbfy/content-studio/component-intelligence/scoped?siteRootKey=aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa&culture=en-US")]
    [InlineData("/umbraco/management/api/v1/umbfy/content-studio/component-intelligence/aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")]
    [InlineData("/umbraco/management/api/v1/umbfy/content-studio/overview")]
    [InlineData("/umbraco/management/api/v1/umbfy/content-studio/inventory")]
    [InlineData("/umbraco/management/api/v1/umbfy/content-studio/health/summary")]
    [InlineData("/umbraco/management/api/v1/umbfy/content-studio/health")]
    public async Task BackOfficeUserWithContentSection_ReadsIntelligenceEndpoints(string url)
    {
        using HttpResponseMessage response = await SendAs(TestAuthHandler.ContentEditor, url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ComponentIntelligenceEntryEndpoint_IsProtected_AndReturnsNotFoundForUnknownType()
    {
        string url = $"/umbraco/management/api/v1/umbfy/content-studio/component-intelligence/{Guid.NewGuid():D}";

        using HttpResponseMessage anonymous = await _client!.GetAsync(url);
        using HttpResponseMessage noSection = await SendAs(TestAuthHandler.UserWithoutContentSection, url);
        using HttpResponseMessage editor = await SendAs(TestAuthHandler.ContentEditor, url);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, noSection.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, editor.StatusCode);
    }

    [Fact]
    public async Task HealthItemEndpoint_IsProtected_AndReturnsNotFoundForUnknownContent()
    {
        string url = $"/umbraco/management/api/v1/umbfy/content-studio/health/{Guid.NewGuid()}";

        using HttpResponseMessage anonymous = await _client!.GetAsync(url);
        using HttpResponseMessage noSection = await SendAs(TestAuthHandler.UserWithoutContentSection, url);
        using HttpResponseMessage editor = await SendAs(TestAuthHandler.ContentEditor, url);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, noSection.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, editor.StatusCode);
    }

    [Fact]
    public async Task HealthSummaryEndpoint_ReturnsProvisionalPolicyAndInsufficientEvidenceForEmptyScope()
    {
        using HttpResponseMessage response = await SendAs(
            TestAuthHandler.ContentEditor,
            "/umbraco/management/api/v1/umbfy/content-studio/health/summary");

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("content-health-v1-provisional", body.RootElement.GetProperty("scoringPolicyVersion").GetString());
        Assert.True(body.RootElement.GetProperty("insufficientEvidence").GetBoolean());
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("averageOverallScore").ValueKind);
    }

    [Fact]
    public async Task OverviewEndpoint_IncludesTheOptionalHealthSummary()
    {
        using HttpResponseMessage response = await SendAs(
            TestAuthHandler.ContentEditor,
            "/umbraco/management/api/v1/umbfy/content-studio/overview");

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(
            "content-health-v1-provisional",
            body.RootElement.GetProperty("health").GetProperty("scoringPolicyVersion").GetString());
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task MutatingVerbs_AreNotServed(string method)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), ReadUrls[0]);
        request.Headers.Add(TestAuthHandler.Header, TestAuthHandler.ContentEditor);

        using HttpResponseMessage response = await _client!.SendAsync(request);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    public static TheoryData<string> AllReadUrls()
    {
        var data = new TheoryData<string>();
        foreach (string url in ReadUrls)
        {
            data.Add(url);
        }

        return data;
    }

    private async Task<HttpResponseMessage> SendAs(string identity, string url)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add(TestAuthHandler.Header, identity);
        return await _client!.SendAsync(request);
    }

    private sealed class FakeSchemaDiscoveryService : ISchemaDiscoveryService
    {
        public Task<SchemaSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new SchemaSnapshot
            {
                Fingerprint = "test",
                GeneratedUtc = DateTimeOffset.UtcNow,
                Coverage = new CapabilityCoverage
                {
                    PropertyCount = 0,
                    SupportedCount = 0,
                    UnsupportedCount = 0,
                    UnknownCount = 0,
                },
            });
    }

    private sealed class FakeComponentIntelligenceService : IComponentIntelligenceService
    {
        public Task<ComponentIntelligenceCatalogue> GetCatalogueAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new ComponentIntelligenceCatalogue
            {
                SchemaFingerprint = "test",
                GeneratedUtc = DateTimeOffset.UtcNow,
                Coverage = new ComponentIntelligenceCoverage
                {
                    DocumentTypeCount = 0,
                    ElementTypeCount = 0,
                    BlockEditorCount = 0,
                    ReadyCount = 0,
                    PartialCount = 0,
                    NotReadyCount = 0,
                },
            });

        public Task<ComponentIntelligenceEntry?> GetEntryAsync(
            Guid contentTypeKey,
            CancellationToken cancellationToken = default)
        {
            if (contentTypeKey != KnownComponentKey)
                return Task.FromResult<ComponentIntelligenceEntry?>(null);

            return Task.FromResult<ComponentIntelligenceEntry?>(new ComponentIntelligenceEntry
            {
                Key = KnownComponentKey,
                Alias = "testComponent",
                Name = "Test component",
                IsElement = true,
                Properties = [],
                Purpose = new ComponentPurposeSuggestion
                {
                    PurposeId = "generic",
                    DisplayName = "Generic",
                    Explanation = "Test fixture.",
                    Confidence = 0.2,
                    MatchStrength = PurposeMatchStrength.Unclassified,
                },
                GenerationReadiness = "not-ready",
                Readiness = new ComponentGenerationReadiness
                {
                    Overall = GenerationReadiness.NotReady,
                    TextGeneration = GenerationReadiness.NotReady,
                    MandatoryProperties = GenerationReadiness.NotApplicable,
                    Settings = GenerationReadiness.NotApplicable,
                    References = GenerationReadiness.NotApplicable,
                    NestedComposition = GenerationReadiness.NotApplicable,
                    ValidationConstraints = GenerationReadiness.NotApplicable,
                    PlacementCompatibility = GenerationReadiness.NotApplicable,
                    BlocksAutomaticComposition = true,
                    Reasons = ["Test fixture."],
                },
            });
        }

        public Task<ScopedComponentIntelligenceCatalogue> GetScopedCatalogueAsync(
            IUser user,
            ScopedComponentIntelligenceRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new ScopedComponentIntelligenceCatalogue
            {
                SchemaFingerprint = "test",
                GeneratedUtc = DateTimeOffset.UtcNow,
                SiteRootKey = request.SiteRootKey,
                Culture = request.Culture,
                Coverage = new ComponentIntelligenceCoverage
                {
                    DocumentTypeCount = 0,
                    ElementTypeCount = 0,
                    BlockEditorCount = 0,
                    ReadyCount = 0,
                    PartialCount = 0,
                    NotReadyCount = 0,
                },
            });
    }

    private sealed class FakeContentInventoryService : IContentInventoryService
    {
        public Task<ContentInventoryPage> GetPageAsync(
            IUser user,
            ContentInventoryQuery query,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new ContentInventoryPage
            {
                Items = [],
                Total = 0,
                Skip = query.NormalizedSkip,
                Take = query.NormalizedTake,
                Truncated = false,
                Scanned = 0,
            });

        public Task<ContentInventoryItem?> GetItemAsync(
            IUser user,
            Guid contentKey,
            string? culture,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<ContentInventoryItem?>(null);
    }

    private sealed class FakeContentHealthAssessmentService : IContentHealthAssessmentService
    {
        private const string PolicyVersion = "content-health-v1-provisional";

        public Task<ContentHealthAssessment?> AssessAsync(
            IUser user,
            Guid contentKey,
            string assessmentScope,
            string? culture,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<ContentHealthAssessment?>(null);

        public Task<ContentHealthAssessmentPage> AssessPageAsync(
            IUser user,
            ContentHealthQuery query,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new ContentHealthAssessmentPage
            {
                Items = [],
                Total = 0,
                Skip = query.NormalizedSkip,
                Take = query.NormalizedTake,
                Truncated = false,
                Scanned = 0,
                ScoringPolicyVersion = PolicyVersion,
                AssessmentScope = query.AssessmentScope,
            });

        public Task<ContentHealthSummary> SummarizeAsync(
            IUser user,
            ContentHealthQuery query,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new ContentHealthSummary
            {
                ScoringPolicyVersion = PolicyVersion,
                AssessmentScope = query.AssessmentScope,
                SchemaFingerprint = "test",
                AssessedCount = 0,
                ScannedCount = 0,
                Truncated = false,
                PagesNeedingImprovement = 0,
                HighPriorityFindingCount = 0,
                AverageCoverageRatio = 0,
                InsufficientEvidence = true,
                TopFindings = [],
                RecommendedActions = [],
                ElapsedMilliseconds = 0,
            });
    }

    private sealed class UnavailableGenerationJobService : UMBFY.Umbraco.ContentStudio.Jobs.IGenerationJobService
    {
        public Task<UMBFY.Umbraco.ContentStudio.Jobs.GenerationJobEstimate> EstimateAsync(
            UMBFY.Umbraco.ContentStudio.Jobs.GenerationJobSubmitRequest request,
            IUser user,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<UMBFY.Umbraco.ContentStudio.Jobs.GenerationJobView> SubmitAsync(
            UMBFY.Umbraco.ContentStudio.Jobs.GenerationJobSubmitRequest request,
            IUser user,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<UMBFY.Umbraco.ContentStudio.Jobs.GenerationJobView?> GetAuthorizedAsync(
            Guid id,
            IUser user,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<UMBFY.Umbraco.ContentStudio.Jobs.GenerationJobView?>(null);

        public Task<UMBFY.Umbraco.ContentStudio.Jobs.GenerationJobListView> ListAuthorizedAsync(
            IUser user,
            Guid? siteRootKey,
            Guid? contentKey,
            string? state,
            int skip,
            int take,
            CancellationToken cancellationToken = default,
            string? culture = null,
            bool? cultureScoped = null) =>
            Task.FromResult(new UMBFY.Umbraco.ContentStudio.Jobs.GenerationJobListView
            {
                Items = [],
                Total = 0,
                Skip = skip,
                Take = take,
            });

        public Task<UMBFY.Umbraco.ContentStudio.Jobs.GenerationJobView> CancelAsync(
            Guid id,
            IUser user,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class FakeBackOfficeSecurityAccessor : IBackOfficeSecurityAccessor
    {
        public IBackOfficeSecurity? BackOfficeSecurity { get; } = new FakeBackOfficeSecurity();
    }

    private sealed class FakeBackOfficeSecurity : IBackOfficeSecurity
    {
        public IUser? CurrentUser { get; } = FakeUser.Instance;

        public bool IsAuthenticated() => true;

        public bool UserHasSectionAccess(string section, IUser user) => true;
    }

    private sealed class UmbracoHostConvention : IApplicationModelConvention
    {
        public void Apply(ApplicationModel application)
        {
            foreach (ControllerModel controller in application.Controllers)
            {
                RemoveUmbracoRuntimeFilters(controller.Filters);
                foreach (ActionModel action in controller.Actions)
                {
                    RemoveUmbracoRuntimeFilters(action.Filters);
                }

                foreach (SelectorModel selector in controller.Selectors)
                {
                    if (selector.AttributeRouteModel?.Template is { } template)
                    {
                        selector.AttributeRouteModel.Template =
                            template.Replace("[umbracoBackOffice]", "umbraco", StringComparison.Ordinal);
                    }
                }
            }
        }

        private static void RemoveUmbracoRuntimeFilters(IList<IFilterMetadata> filters)
        {
            for (int i = filters.Count - 1; i >= 0; i--)
            {
                IFilterMetadata filter = filters[i];
                if (filter is not IAuthorizationFilter
                    && filter.GetType().Namespace?.StartsWith("Umbraco.", StringComparison.Ordinal) == true)
                {
                    filters.RemoveAt(i);
                }
            }
        }
    }

    private sealed class TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "Test";
        public const string Header = "X-Test-Identity";
        public const string SectionClaim = "section";
        public const string ContentEditor = "content-editor";
        public const string UserWithoutContentSection = "media-only";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(Header, out var identity))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var claims = new List<Claim> { new(ClaimTypes.Name, identity.ToString()), new(SectionClaim, "media") };
            if (identity == ContentEditor)
            {
                claims.Add(new Claim(SectionClaim, "content"));
            }

            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
        }
    }
}
