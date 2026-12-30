using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration;
using UMBFY.Umbraco.Collaboration.HubRegistration;
using UMBFY.Umbraco.ContentGuard;
using UMBFY.Umbraco.ContentGuard.HubRegistration;
using UMBFY.Umbraco.SiteTransfer;
using UMBFY.Umbraco.SiteTransfer.HubRegistration;
using UMBFY.Umbraco.Hub.Api;
using UMBFY.Umbraco.Hub.Api.Models;
using UMBFY.Umbraco.Hub.Configuration;
using UMBFY.Umbraco.Hub.Ecosystem;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.MediaOrder;
using UMBFY.Umbraco.MediaOrder.HubRegistration;
using UMBFY.Umbraco.Shared.Configuration;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Xunit;

namespace UMBFY.Umbraco.Hub.Tests;

public sealed class HubControllerTests
{
    [Fact]
    public async Task An_unbought_package_links_to_the_product_that_sells_it()
    {
        HubController controller = CreateController(user: CreateUser());
        OkObjectResult result = Assert.IsType<OkObjectResult>(await controller.GetPackages(CancellationToken.None));
        HubPackagesResponseModel body = Assert.IsType<HubPackagesResponseModel>(result.Value);

        HubPackageResponseModel package = Assert.Single(
            body.Items,
            item => item.Id == SiteTransferConstants.PackageId);

        // With no subscription to manage, nobody has bought this. The link used to go to /licenses,
        // which is an empty page for exactly the person most likely to want to buy. The portal
        // resolves the package id because the product page is addressed by product id and a package
        // only knows its own id.
        Assert.Equal(
            "https://portal.umbfy.test/products/by-package/UMBFY.Umbraco.SiteTransfer",
            package.ManageSubscriptionUrl);
    }

    [Fact]
    public async Task Authenticated_List_Returns_Registered_Packages()
    {
        HubController controller = CreateController(user: CreateUser());
        OkObjectResult result = Assert.IsType<OkObjectResult>(await controller.GetPackages(CancellationToken.None));
        HubPackagesResponseModel body = Assert.IsType<HubPackagesResponseModel>(result.Value);

        Assert.Equal(5, body.Total);
        Assert.Contains(body.Items, item => item.Id == MediaOrderConstants.PackageId);
        Assert.Contains(body.Items, item => item.Id == CollaborationConstants.PackageId);
        Assert.Contains(body.Items, item => item.Id == ContentGuardConstants.PackageId);
        Assert.Contains(body.Items, item => item.Id == SiteTransferConstants.PackageId);
        Assert.Contains(body.Items, item => item.Id == HubConstants.PackageId);
        Assert.Equal(
            body.Items.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Id, StringComparer.OrdinalIgnoreCase)
                .Select(item => item.Id),
            body.Items.Select(item => item.Id));
    }

    [Fact]
    public async Task Unauthenticated_Requests_Are_Denied()
    {
        HubController controller = CreateController(user: null);
        Assert.IsType<UnauthorizedResult>(await controller.GetPackages(CancellationToken.None));
        Assert.IsType<UnauthorizedResult>(await controller.GetPackage(MediaOrderConstants.PackageId, CancellationToken.None));
        Assert.IsType<UnauthorizedResult>(await controller.GetSummary(CancellationToken.None));
        Assert.IsType<UnauthorizedResult>(controller.GetConfigurationPackages());
    }

    [Fact]
    public async Task Get_Package_Returns_Details_And_Missing_Is_NotFound()
    {
        HubController controller = CreateController(user: CreateUser());

        OkObjectResult ok = Assert.IsType<OkObjectResult>(
            await controller.GetPackage(ContentGuardConstants.PackageId, CancellationToken.None));
        HubPackageResponseModel package = Assert.IsType<HubPackageResponseModel>(ok.Value);
        Assert.Equal("Content Guard", package.Name);
        Assert.Contains("Documentation", package.Capabilities);
        Assert.Contains("Configuration", package.Capabilities);
        Assert.Equal("https://www.umbfy.com/", package.DocumentationUrl); // the Hub normalises a bare host with a slash

        Assert.IsType<NotFoundResult>(await controller.GetPackage("UMBFY.Umbraco.Missing", CancellationToken.None));
        Assert.IsType<NotFoundResult>(await controller.GetPackage("../secret", CancellationToken.None));
        Assert.IsType<NotFoundResult>(await controller.GetPackage("bad/id", CancellationToken.None));
    }


    [Fact]
    public async Task Summary_Includes_Portal_Deep_Links_When_Configured()
    {
        HubController controller = CreateController(user: CreateUser());
        OkObjectResult result = Assert.IsType<OkObjectResult>(await controller.GetSummary(CancellationToken.None));
        HubSummaryResponseModel summary = Assert.IsType<HubSummaryResponseModel>(result.Value);

        Assert.Equal("https://portal.umbfy.test", summary.PortalBaseUrl);
        Assert.Equal("https://portal.umbfy.test/licenses", summary.PortalLicensesUrl);
        Assert.Equal("https://portal.umbfy.test/support", summary.PortalSupportUrl);
        Assert.False(summary.IsConnected);
    }

    [Fact]
    public async Task Summary_Values_Match_Registry()
    {
        HubController controller = CreateController(user: CreateUser());
        OkObjectResult result = Assert.IsType<OkObjectResult>(await controller.GetSummary(CancellationToken.None));
        HubSummaryResponseModel summary = Assert.IsType<HubSummaryResponseModel>(result.Value);

        Assert.Equal(5, summary.InstalledPackageCount);
        Assert.Equal(5, summary.ActivePackageCount);
        Assert.Equal(0, summary.WarningPackageCount);
        Assert.Equal(0, summary.ErrorPackageCount);
        Assert.False(string.IsNullOrWhiteSpace(summary.HubVersion));
    }

    [Fact]
    public void Existing_Packages_Register_Correct_Identity_And_Capabilities()
    {
        IUmbfyPackage[] packages =
        [
            new MediaOrderUmbfyPackage(),
            new CollaborationUmbfyPackage(),
            new ContentGuardUmbfyPackage(),
            new SiteTransferUmbfyPackage(),
            new HubUmbfyPackage(),
        ];

        IUmbfyPackageRegistry registry = new UmbfyPackageRegistry(packages);
        Assert.Equal(MediaOrderConstants.PackageId, registry.GetById(MediaOrderConstants.PackageId)!.Id);
        Assert.Equal(CollaborationConstants.PackageId, registry.GetById(CollaborationConstants.PackageId)!.Id);
        Assert.Equal(ContentGuardConstants.PackageId, registry.GetById(ContentGuardConstants.PackageId)!.Id);
        Assert.Equal(SiteTransferConstants.PackageId, registry.GetById(SiteTransferConstants.PackageId)!.Id);
        Assert.True(registry.GetById(MediaOrderConstants.PackageId)!.HasCapability(UmbfyPackageCapabilities.Documentation));
        Assert.True(registry.GetById(MediaOrderConstants.PackageId)!.HasCapability(UmbfyPackageCapabilities.Configuration));
        Assert.True(registry.GetById(CollaborationConstants.PackageId)!.HasCapability(UmbfyPackageCapabilities.Configuration));
        Assert.True(registry.GetById(ContentGuardConstants.PackageId)!.HasCapability(UmbfyPackageCapabilities.Configuration));
        Assert.True(registry.GetById(SiteTransferConstants.PackageId)!.HasCapability(UmbfyPackageCapabilities.Configuration));
        Assert.False(string.IsNullOrWhiteSpace(registry.GetById(MediaOrderConstants.PackageId)!.Version));
    }

    [Fact]
    public void Configuration_List_Requires_View_Auth_And_Marks_CanConfigure()
    {
        HubController viewer = CreateController(user: CreateUser(withConfigure: false));
        OkObjectResult viewOk = Assert.IsType<OkObjectResult>(viewer.GetConfigurationPackages());
        HubConfigurationListResponseModel list = Assert.IsType<HubConfigurationListResponseModel>(viewOk.Value);
        Assert.Equal(4, list.Total);
        Assert.All(list.Items, item => Assert.False(item.CanConfigure));

        HubController admin = CreateController(user: CreateUser(withConfigure: true));
        OkObjectResult adminOk = Assert.IsType<OkObjectResult>(admin.GetConfigurationPackages());
        HubConfigurationListResponseModel adminList = Assert.IsType<HubConfigurationListResponseModel>(adminOk.Value);
        Assert.All(adminList.Items, item => Assert.True(item.CanConfigure));
    }

    [Fact]
    public async Task Configuration_Save_Requires_Configure_Section_Access()
    {
        HubController viewer = CreateController(user: CreateUser(withConfigure: false));
        IActionResult forbidden = await viewer.SaveConfiguration(
            MediaOrderConstants.PackageId,
            new HubConfigurationSaveRequestModel
            {
                Values = new Dictionary<string, object?>
                {
                    ["defaultSortField"] = MediaOrderSortField.Name,
                    ["defaultSortDirection"] = MediaOrderSortDirection.Ascending,
                    ["rememberUserChoice"] = true,
                    ["maxPageSize"] = 50,
                },
            },
            CancellationToken.None);

        Assert.IsType<ForbidResult>(forbidden);

        HubController unauthenticated = CreateController(user: null);
        Assert.IsType<UnauthorizedResult>(await unauthenticated.SaveConfiguration(
            MediaOrderConstants.PackageId,
            new HubConfigurationSaveRequestModel { Values = new Dictionary<string, object?>() },
            CancellationToken.None));
    }

    [Fact]
    public async Task StartActivation_SendsTheSiteAddress_SoThePortalShowsTheDomain()
    {
        StubEcosystemClient client = new();
        HubController controller = CreateController(FakeUser.Administrator(), client);
        controller.ControllerContext = new ControllerContext { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext() };
        controller.HttpContext.Request.Host = new Microsoft.AspNetCore.Http.HostString("www.client-site.com");

        await controller.StartActivation(null, CancellationToken.None);

        Assert.Equal("www.client-site.com", client.LastActivationRequest?.Domain);
        Assert.Equal("www.client-site.com", client.LastActivationRequest?.DisplayName);
    }

    [Fact]
    public async Task Connect_IsForAdministrators_AndSendsNothingForAnyoneElse()
    {
        StubEcosystemClient client = new();
        HubController controller = CreateController(CreateUser(), client);
        controller.ControllerContext = new ControllerContext { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext() };

        Assert.IsType<ForbidResult>(await controller.StartActivation(null, CancellationToken.None));
        Assert.Equal(0, client.Registrations);
        Assert.Null(client.LastActivationRequest);
    }

    [Fact]
    public async Task Connect_SaysSo_WhenTheSiteCannotBeRegistered()
    {
        StubEcosystemClient client = new() { RegistrationSucceeds = false };
        HubController controller = CreateController(FakeUser.Administrator(), client);
        controller.ControllerContext = new ControllerContext { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext() };

        BadRequestObjectResult result = Assert.IsType<BadRequestObjectResult>(await controller.StartActivation(null, CancellationToken.None));
        Assert.Contains("https://api.umbfy.test/", System.Text.Json.JsonSerializer.Serialize(result.Value));
        Assert.Null(client.LastActivationRequest);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public async Task Summary_OffersConnecting_ToAdministrators_UnlessTurnedOff(bool enabled, bool admin, bool canConnect)
    {
        StubEcosystemClient client = new();
        HubController controller = CreateController(admin ? FakeUser.Administrator() : CreateUser(), client, enabled);
        HubSummaryResponseModel summary = Assert.IsType<HubSummaryResponseModel>(
            Assert.IsType<OkObjectResult>(await controller.GetSummary(CancellationToken.None)).Value);

        Assert.Equal(canConnect, summary.CanConnect);
        Assert.Equal(enabled, summary.ConnectionAvailable);
        Assert.Equal(0, client.Registrations);
    }

    private static HubController CreateController(IUser? user, StubEcosystemClient? client = null, bool enabled = true)
    {
        client ??= new StubEcosystemClient();
        IOptions<UmbfyEcosystemOptions> options = Options.Create(new UmbfyEcosystemOptions
        {
            Enabled = enabled,
            BaseUrl = "https://api.umbfy.test/",
            PublicPortalBaseUrl = "https://portal.umbfy.test",
        });
        IUmbfyPackageRegistry registry = new UmbfyPackageRegistry(
        [
            new MediaOrderUmbfyPackage(),
            new CollaborationUmbfyPackage(),
            new ContentGuardUmbfyPackage(),
            new SiteTransferUmbfyPackage(),
            new HubUmbfyPackage(),
        ]);

        HubConfigurationCatalog catalog = new(
            [
                new StubConfigurationProvider(MediaOrderConstants.PackageId),
                new StubConfigurationProvider(CollaborationConstants.PackageId),
                new StubConfigurationProvider(ContentGuardConstants.PackageId),
                new StubConfigurationProvider(SiteTransferConstants.PackageId),
            ],
            registry);

        return new HubController(
            registry,
            catalog,
            new FakeBackOfficeSecurityAccessor(user),
            client,
            new StubPackageUpdateService(),
            options,
            UmbfyInstallationRegistrarTests.CreateRegistrar(client, options));
    }

    private static IUser CreateUser(bool withConfigure = true)
    {
        FakeUser user = new();
        user.AllowedSections = withConfigure
            ? [HubConstants.SectionAlias]
            : ["content"];
        return user;
    }

    private sealed class StubConfigurationProvider(string packageId) : IUmbfyPackageConfigurationProvider
    {
        public string PackageId => packageId;
        public bool HasConfiguration => true;

        public Task<UmbfyPackageConfigurationDefinition> GetDefinitionAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new UmbfyPackageConfigurationDefinition
            {
                PackageId = PackageId,
                Title = PackageId,
                Categories = [],
            });

        public Task<UmbfyPackageConfigurationValue> GetAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new UmbfyPackageConfigurationValue
            {
                PackageId = PackageId,
                Values = new Dictionary<string, object?>(),
            });

        public Task<UmbfyConfigurationValidationResult> ValidateAsync(
            UmbfyPackageConfigurationValue configuration,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(UmbfyConfigurationValidationResult.Success());

        public Task SaveAsync(
            UmbfyPackageConfigurationValue configuration,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FakeBackOfficeSecurityAccessor(IUser? user) : IBackOfficeSecurityAccessor
    {
        public IBackOfficeSecurity? BackOfficeSecurity { get; set; } = new FakeBackOfficeSecurity(user);
    }

    private sealed class FakeBackOfficeSecurity(IUser? user) : IBackOfficeSecurity
    {
        public IUser? CurrentUser => user;

        public bool IsAuthenticated() => user is not null;

        public bool UserHasSectionAccess(string section, IUser userObject) => true;
    }

    private sealed class StubPackageUpdateService : IUmbfyPackageUpdateService
    {
        public Task<UmbfyInstallationUpdatesDto> GetUpdatesAsync(
            bool forceRefresh = false,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(UmbfyInstallationUpdatesDto.Unavailable());
    }
}
