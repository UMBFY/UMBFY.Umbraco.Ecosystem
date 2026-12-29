using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.Inqivo.Api;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Web.Common.Authorization;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.Tests;

public sealed class InqivoStatusControllerTests
{
    [Fact]
    public void Get_RequiresBackofficeAuthorization_AndIsReadOnly()
    {
        var type = typeof(InqivoStatusController);
        Assert.Contains(type.GetCustomAttributes<AuthorizeAttribute>(inherit: true),
            attribute => attribute.Policy == AuthorizationPolicies.BackOfficeAccess);
        Assert.Empty(type.GetCustomAttributes<AllowAnonymousAttribute>(inherit: true));
        var method = type.GetMethod(nameof(InqivoStatusController.Get))!;
        Assert.NotNull(method.GetCustomAttribute<HttpGetAttribute>());
        Assert.Empty(method.GetCustomAttributes<AllowAnonymousAttribute>(inherit: true));
        Assert.True(type.GetCustomAttribute<ResponseCacheAttribute>()!.NoStore);
    }

    [Fact]
    public void Get_WithoutCurrentUser_ReturnsUnauthorized()
    {
        Assert.IsType<UnauthorizedResult>(Create(null).Get());
    }

    [Theory]
    [InlineData("")]
    [InlineData("content")]
    [InlineData("umbfyInqivo-other")]
    [InlineData("UMBFY.Hub.Section")]
    public void Get_WithoutInqivoSection_ReturnsForbidden(string section)
    {
        Assert.IsType<ForbidResult>(Create(new FakeUser { AllowedSections = [section] }).Get());
    }

    [Theory]
    [InlineData("umbfyInqivo")]
    [InlineData("UMBFYINQIVO")]
    public void Get_WithSection_ReturnsOnlyFoundationMetadata(string section)
    {
        var result = Assert.IsType<OkObjectResult>(Create(new FakeUser { AllowedSections = [section] }).Get());
        var model = Assert.IsType<InqivoStatusResponse>(result.Value);
        Assert.Equal(InqivoConstants.PackageId, model.PackageId);
        Assert.Equal(InqivoConstants.PackageName, model.Name);
        Assert.Equal(UmbfyPackageVersion.FromType(typeof(InqivoModule)), model.Version);
        Assert.Equal("foundation", model.State);
    }

    private static InqivoStatusController Create(IUser? user) => new(new FakeAccessor(user));

    private sealed class FakeAccessor(IUser? user) : IBackOfficeSecurityAccessor
    {
        public IBackOfficeSecurity? BackOfficeSecurity { get; set; } = new FakeSecurity(user);
    }

    private sealed class FakeSecurity(IUser? user) : IBackOfficeSecurity
    {
        public IUser? CurrentUser => user;
        public bool IsAuthenticated() => user is not null;
        public bool UserHasSectionAccess(string section, IUser userObject) =>
            userObject.AllowedSections.Contains(section, StringComparer.OrdinalIgnoreCase);
    }
}
