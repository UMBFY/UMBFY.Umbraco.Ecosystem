using System.Reflection;
using UMBFY.Umbraco.ContentStudio.Api;
using UMBFY.Umbraco.ContentStudio.Authorization;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Web.Common.Authorization;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Umbraco17.Tests;

/// <summary>
/// Compatibility checks for the Umbraco 17.x dependency range: the package only uses management API and
/// authorization types that exist in Umbraco 17. Runtime dashboard checks need the validation host.
/// </summary>
public sealed class Umbraco17CompatibilityTests
{
    [Fact]
    public void Package_UsesStableIdentity()
    {
        Assert.Equal("UMBFY.Umbraco.ContentStudio", ContentStudioConstants.PackageId);
        Assert.Contains(typeof(IContentStudioModule), typeof(ContentStudioModule).GetInterfaces());
    }

    [Fact]
    public void StatusEndpoint_UsesTheManagementApiBaseAndContentSectionPolicy()
    {
        Assert.True(typeof(ManagementApiControllerBase).IsAssignableFrom(typeof(ContentStudioStatusController)));
        Assert.Equal(AuthorizationPolicies.SectionAccessContent, ContentStudioAuthorizationPolicies.Read);
    }

    [Fact]
    public void Package_CompilesAgainstUmbraco17OrLater()
    {
        AssemblyName? umbracoCore = typeof(ContentStudioConstants).Assembly
            .GetReferencedAssemblies()
            .SingleOrDefault(a => a.Name == "Umbraco.Core");

        Assert.NotNull(umbracoCore);
        Assert.InRange(umbracoCore.Version!.Major, 17, 18);
    }
}
