using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Persistence;
using UMBFY.Umbraco.EnvironmentManager.Services;
using UMBFY.Umbraco.EnvironmentManager.Tests.Helpers;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Api;

public sealed class EnvironmentsControllerTests
{
    [Fact]
    public async Task GetAll_Unauthorized_WhenNoUser()
    {
        var controller = CreateController(user: null, useDefaultUser: false);
        var result = await controller.GetAll();
        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public async Task GetById_ReturnsNotFound_WhenMissing()
    {
        var controller = CreateController();
        var result = await controller.GetById(Guid.NewGuid());
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Register_StoresLocalMetadataOnly()
    {
        var registry = new InMemoryEnvironmentRegistry();
        var controller = CreateController(registry);
        var result = await controller.Register(new RegisterEnvironmentRequestModel
        {
            Name = "Staging",
            Type = "Staging",
            Endpoint = "https://staging.example",
            IsEnabled = true,
        });

        var created = Assert.IsType<CreatedAtActionResult>(result);
        var model = Assert.IsType<EnvironmentResponseModel>(created.Value);
        Assert.Equal("Staging", model.Name);
        Assert.Equal("Staging", model.Type);
        Assert.False(model.IsProduction);

        var stored = await registry.GetByIdAsync(model.Id);
        Assert.NotNull(stored);
    }

    [Fact]
    public async Task Register_RejectsInvalidEndpoint()
    {
        var controller = CreateController();
        var result = await controller.Register(new RegisterEnvironmentRequestModel
        {
            Name = "Bad",
            Type = "Custom",
            Endpoint = "not-a-url",
        });
        Assert.IsType<BadRequestResult>(result);
    }

    [Fact]
    public async Task GetAll_ReturnsRegisteredEnvironments()
    {
        var registry = new InMemoryEnvironmentRegistry();
        await registry.RegisterAsync(new EnvironmentRegistrationRequest("Local", EnvironmentType.Local));
        var controller = CreateController(registry);
        var result = await controller.GetAll();
        var ok = Assert.IsType<OkObjectResult>(result);
        var payload = Assert.IsType<EnvironmentListResponseModel>(ok.Value);
        Assert.Equal(1, payload.Total);
        Assert.Equal("Local", payload.Items[0].Name);
    }

    private static EnvironmentsController CreateController(
        InMemoryEnvironmentRegistry? registry = null,
        IUser? user = null,
        bool useDefaultUser = true)
    {
        registry ??= new InMemoryEnvironmentRegistry();
        IUser? effective = useDefaultUser && user is null ? FakeUser.Instance : user;
        return new EnvironmentsController(
            new EnvironmentRegistryService(registry),
            new FakeBackOfficeSecurityAccessor(effective));
    }

    private sealed class FakeBackOfficeSecurityAccessor(IUser? user) : IBackOfficeSecurityAccessor
    {
        public IBackOfficeSecurity? BackOfficeSecurity { get; } = new FakeBackOfficeSecurity(user);
    }

    private sealed class FakeBackOfficeSecurity(IUser? user) : IBackOfficeSecurity
    {
        public IUser? CurrentUser => user;
        public bool IsAuthenticated() => user is not null;
        public bool UserHasSectionAccess(string section, IUser userObject) => true;
    }
}
