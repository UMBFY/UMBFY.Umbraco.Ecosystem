using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.Collaboration;
using UMBFY.Umbraco.Collaboration.HubRegistration;
using UMBFY.Umbraco.ContentGuard;
using UMBFY.Umbraco.ContentGuard.HubRegistration;
using UMBFY.Umbraco.Hub.Api;
using UMBFY.Umbraco.Hub.Api.Models;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.MediaOrder;
using UMBFY.Umbraco.MediaOrder.HubRegistration;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Xunit;

namespace UMBFY.Umbraco.Hub.Tests;

public sealed class HubControllerTests
{
    [Fact]
    public void Authenticated_List_Returns_Registered_Packages()
    {
        HubController controller = CreateController(user: CreateUser());
        OkObjectResult result = Assert.IsType<OkObjectResult>(controller.GetPackages());
        HubPackagesResponseModel body = Assert.IsType<HubPackagesResponseModel>(result.Value);

        Assert.Equal(4, body.Total);
        Assert.Contains(body.Items, item => item.Id == MediaOrderConstants.PackageId);
        Assert.Contains(body.Items, item => item.Id == CollaborationConstants.PackageId);
        Assert.Contains(body.Items, item => item.Id == ContentGuardConstants.PackageId);
        Assert.Contains(body.Items, item => item.Id == HubConstants.PackageId);
        Assert.Equal(
            body.Items.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Id, StringComparer.OrdinalIgnoreCase)
                .Select(item => item.Id),
            body.Items.Select(item => item.Id));
    }

    [Fact]
    public void Unauthenticated_Requests_Are_Denied()
    {
        HubController controller = CreateController(user: null);
        Assert.IsType<UnauthorizedResult>(controller.GetPackages());
        Assert.IsType<UnauthorizedResult>(controller.GetPackage(MediaOrderConstants.PackageId));
        Assert.IsType<UnauthorizedResult>(controller.GetSummary());
    }

    [Fact]
    public void Get_Package_Returns_Details_And_Missing_Is_NotFound()
    {
        HubController controller = CreateController(user: CreateUser());

        OkObjectResult ok = Assert.IsType<OkObjectResult>(controller.GetPackage(ContentGuardConstants.PackageId));
        HubPackageResponseModel package = Assert.IsType<HubPackageResponseModel>(ok.Value);
        Assert.Equal("Content Guard", package.Name);
        Assert.Contains("Documentation", package.Capabilities);
        Assert.Equal("https://docs.umbfy.com/content-guard/", package.DocumentationUrl);

        Assert.IsType<NotFoundResult>(controller.GetPackage("UMBFY.Umbraco.Missing"));
        Assert.IsType<NotFoundResult>(controller.GetPackage("../secret"));
        Assert.IsType<NotFoundResult>(controller.GetPackage("bad/id"));
    }

    [Fact]
    public void Summary_Values_Match_Registry()
    {
        HubController controller = CreateController(user: CreateUser());
        OkObjectResult result = Assert.IsType<OkObjectResult>(controller.GetSummary());
        HubSummaryResponseModel summary = Assert.IsType<HubSummaryResponseModel>(result.Value);

        Assert.Equal(4, summary.InstalledPackageCount);
        Assert.Equal(4, summary.ActivePackageCount);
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
            new HubUmbfyPackage(),
        ];

        IUmbfyPackageRegistry registry = new UmbfyPackageRegistry(packages);
        Assert.Equal(MediaOrderConstants.PackageId, registry.GetById(MediaOrderConstants.PackageId)!.Id);
        Assert.Equal(CollaborationConstants.PackageId, registry.GetById(CollaborationConstants.PackageId)!.Id);
        Assert.Equal(ContentGuardConstants.PackageId, registry.GetById(ContentGuardConstants.PackageId)!.Id);
        Assert.True(registry.GetById(MediaOrderConstants.PackageId)!.HasCapability(UmbfyPackageCapabilities.Documentation));
        Assert.False(string.IsNullOrWhiteSpace(registry.GetById(MediaOrderConstants.PackageId)!.Version));
    }

    private static HubController CreateController(IUser? user)
    {
        IUmbfyPackageRegistry registry = new UmbfyPackageRegistry(
        [
            new MediaOrderUmbfyPackage(),
            new CollaborationUmbfyPackage(),
            new ContentGuardUmbfyPackage(),
            new HubUmbfyPackage(),
        ]);

        return new HubController(registry, new FakeBackOfficeSecurityAccessor(user));
    }

    private static IUser CreateUser() => FakeUser.Instance;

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
}
