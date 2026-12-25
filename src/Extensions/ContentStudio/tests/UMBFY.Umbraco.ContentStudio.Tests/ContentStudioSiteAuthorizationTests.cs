using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Api;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Health.Semantics;
using UMBFY.Umbraco.ContentStudio.Semantics;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>
/// Settings-section access is not enough for site-scoped rows: the caller also needs native Browse permission on the
/// site root. Installation-wide rows (<see cref="Guid.Empty"/>) need only the section policy.
/// </summary>
public sealed class ContentStudioSiteAuthorizationTests
{
    private static readonly Guid DeniedSite = Guid.Parse("dddddddd-0000-0000-0000-000000000001");

    [Fact]
    public async Task MappingWrites_ForADeniedSite_AreForbidden_WithoutTouchingTheStore()
    {
        (ContentStudioSemanticMappingsController controller, InMemorySemanticMappingStore store) = MappingsController();

        IActionResult create = await controller.Create(MappingRequest(DeniedSite));
        IActionResult promote = await controller.Promote(MappingRequest(DeniedSite));
        IActionResult export = await controller.Export(DeniedSite);
        IActionResult effective = await controller.Effective(Guid.NewGuid(), DeniedSite);

        Assert.IsType<ForbidResult>(create);
        Assert.IsType<ForbidResult>(promote);
        Assert.IsType<ForbidResult>(export);
        Assert.IsType<ForbidResult>(effective);
        Assert.Empty(await store.ListMappingsAsync());
    }

    [Fact]
    public async Task ImportsTouchingADeniedSite_AreForbidden_AsAWhole()
    {
        (ContentStudioSemanticMappingsController controller, InMemorySemanticMappingStore store) = MappingsController();
        var document = new SemanticMappingExportDocument
        {
            SchemaVersion = SemanticMappingService.ExportSchemaVersion,
            ExportedUtc = DateTimeOffset.UtcNow,
            Mappings = [ExportRow(Guid.Empty), ExportRow(DeniedSite)],
            Guidance = [],
        };

        Assert.IsType<ForbidResult>(await controller.ImportPreview(document));
        Assert.IsType<ForbidResult>(await controller.ImportApply(document));
        Assert.Empty(await store.ListMappingsAsync());
    }

    [Fact]
    public async Task GuidanceWrites_ForADeniedSite_AreForbidden()
    {
        var store = new InMemorySemanticMappingStore();
        var controller = new ContentStudioSemanticGuidanceController(Service(store), new SecurityAccessor(), Denying());

        IActionResult create = await controller.Create(new SemanticGuidanceWriteRequest
        {
            SiteRootKey = DeniedSite,
            ScopeKind = SemanticScopeKind.DocumentType,
            ContentTypeKey = Guid.NewGuid(),
            GuidanceText = "x",
        });
        IActionResult list = await controller.List(DeniedSite);

        Assert.IsType<ForbidResult>(create);
        Assert.IsType<ForbidResult>(list);
        Assert.Empty(await store.ListGuidanceAsync());
    }

    [Fact]
    public async Task AiConnections_ForADeniedSite_AreHiddenAndCannotBeCreated()
    {
        var context = new AiTestContext();
        AiConnectionView hidden = await context.CreateApiKeyConnectionAsync("Hidden", DeniedSite);
        context.Access.DeniedSites.Add(DeniedSite);
        var controller = new ContentStudioAiConnectionsController(context.Connections, context.KeyRing, context.Access, new SecurityAccessor());

        IActionResult get = await controller.Get(hidden.Id);
        IActionResult create = await controller.Create(AiTestContext.ApiKeyRequest("New", DeniedSite));
        IActionResult test = await controller.Test(hidden.Id);

        Assert.IsType<NotFoundResult>(get);
        Assert.IsType<ForbidResult>(create);
        Assert.IsType<NotFoundResult>(test);
        Assert.Equal(0, context.FakeProvider!.Calls);
    }

    [Fact]
    public async Task AiConsent_ForADeniedSite_CannotBeGranted()
    {
        var context = new AiTestContext();
        AiConnectionView connection = await context.CreateApiKeyConnectionAsync();
        context.Access.DeniedSites.Add(DeniedSite);
        var controller = new ContentStudioAiConsentController(context.Consent, context.Access, new SecurityAccessor());

        IActionResult grant = await controller.Grant(new AiConsentGrantRequest
        {
            ConnectionId = connection.Id,
            SiteRootKey = DeniedSite,
            DataCategories = [AiConsentDataCategory.MappedTextFields],
            PolicyVersion = context.Consent.GetPolicy().PolicyVersion,
            Acknowledged = true,
        });

        Assert.IsType<ForbidResult>(grant);
        Assert.Empty(await context.Consent.ListAsync(connection.Id, null));
    }

    [Fact]
    public async Task AiPolicyRefusals_MapToUnprocessableEntity_WithAReasonCode()
    {
        var context = new AiTestContext(o => o.DurableKeyRingAttested = false);
        var controller = new ContentStudioAiConnectionsController(context.Connections, context.KeyRing, context.Access, new SecurityAccessor());

        ObjectResult result = Assert.IsType<ObjectResult>(await controller.Create(AiTestContext.ApiKeyRequest()));

        Assert.Equal(422, result.StatusCode);
        ProblemDetails problem = Assert.IsType<ProblemDetails>(result.Value);
        Assert.Equal(AiConnectionService.PolicyReason.KeyRingUnavailable, problem.Extensions["reason"]);
    }

    private static (ContentStudioSemanticMappingsController, InMemorySemanticMappingStore) MappingsController()
    {
        var store = new InMemorySemanticMappingStore();
        return (new ContentStudioSemanticMappingsController(Service(store), new SecurityAccessor(), Denying()), store);
    }

    private static SemanticMappingService Service(InMemorySemanticMappingStore store) =>
        new(store, new EmptySchema(), new SemanticPropertyResolver(store));

    private static FakeAccessService Denying()
    {
        var access = new FakeAccessService();
        access.DeniedSites.Add(DeniedSite);
        return access;
    }

    private static SemanticMappingWriteRequest MappingRequest(Guid site) =>
        new()
        {
            SiteRootKey = site,
            ScopeKind = SemanticScopeKind.DocumentType,
            ContentTypeKey = Guid.NewGuid(),
            Role = SemanticRole.SeoTitle,
            Disposition = SemanticMappingDisposition.None,
        };

    private static SemanticMappingExportRow ExportRow(Guid site) =>
        new()
        {
            SiteRootKey = site,
            ScopeKind = SemanticScopeKind.DocumentType,
            ContentTypeKey = Guid.NewGuid(),
            ContentTypeAlias = "article",
            Culture = string.Empty,
            Role = SemanticRole.SeoTitle,
            Disposition = SemanticMappingDisposition.None,
            Source = SemanticMappingSource.Explicit,
        };

    private sealed class EmptySchema : ISchemaDiscoveryService
    {
        public Task<SchemaSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new SchemaSnapshot
            {
                Fingerprint = "empty",
                GeneratedUtc = DateTimeOffset.UtcNow,
                Coverage = new CapabilityCoverage { PropertyCount = 0, SupportedCount = 0, UnsupportedCount = 0, UnknownCount = 0 },
            });
    }

    private sealed class SecurityAccessor : IBackOfficeSecurityAccessor
    {
        public IBackOfficeSecurity? BackOfficeSecurity { get; } = new Security();
    }

    private sealed class Security : IBackOfficeSecurity
    {
        public IUser? CurrentUser { get; } = FakeUser.Instance;

        public bool IsAuthenticated() => true;

        public bool UserHasSectionAccess(string section, IUser user) => true;
    }
}
