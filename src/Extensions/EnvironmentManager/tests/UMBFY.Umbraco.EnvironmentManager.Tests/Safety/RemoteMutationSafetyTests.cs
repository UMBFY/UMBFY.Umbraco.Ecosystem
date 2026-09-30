using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Safety;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Safety;

public sealed class RemoteMutationSafetyTests
{
    [Fact]
    public void DenyRemoteMutationGateway_IsAlwaysDisabled()
    {
        IRemoteMutationGateway gateway = new DenyRemoteMutationGateway();
        Assert.False(gateway.IsRemoteMutationEnabled);
        Assert.Contains("ENV-00", gateway.DenialReason, StringComparison.Ordinal);
        Assert.Contains("Compare", gateway.DenialReason, StringComparison.Ordinal);
    }

    [Fact]
    public void Package_ExposesNoRemoteMutationGatewayOtherThanDeny()
    {
        Type[] gateways = typeof(EnvironmentManagerConstants).Assembly.GetTypes()
            .Where(t => typeof(IRemoteMutationGateway).IsAssignableFrom(t) && t is { IsAbstract: false, IsInterface: false })
            .ToArray();

        Assert.Single(gateways);
        Assert.Equal(typeof(DenyRemoteMutationGateway), gateways[0]);
    }

    [Fact]
    public void Controllers_ExposeNoPromoteSyncDeployOrRollbackActions()
    {
        Type[] controllers = typeof(EnvironmentManagerConstants).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && t is { IsAbstract: false, IsInterface: false })
            .ToArray();

        string[] forbidden =
        [
            "Promote", "Promotion", "Sync", "Synchronize", "Deploy", "Rollback", "Mutate", "ExecuteRemote", "Push"
        ];

        foreach (Type controller in controllers)
        {
            foreach (MethodInfo method in controller.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            {
                Assert.DoesNotContain(forbidden, fragment =>
                    method.Name.Contains(fragment, StringComparison.OrdinalIgnoreCase));
            }
        }

        Assert.Contains(typeof(EnvironmentsController), controllers);
        Assert.Contains(typeof(EnvironmentSafetyController), controllers);
    }

    [Fact]
    public void EnvironmentDto_HasNoSecretColumns()
    {
        string path = Path.Combine(
            FindRepoRoot(),
            "src/Extensions/EnvironmentManager/UMBFY.Umbraco.EnvironmentManager/Persistence/EnvironmentDto.cs");
        string source = File.ReadAllText(path);
        Assert.DoesNotContain("[Column(\"password\")]", source, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("[Column(\"secret\")]", source, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("[Column(\"token\")]", source, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("[Column(\"apiKey\")]", source, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("[Column(\"connectionString\")]", source, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("[Column(\"id\")]", source, StringComparison.Ordinal);
        Assert.Contains("[Column(\"endpointUrl\")]", source, StringComparison.Ordinal);
    }

    [Fact]
    public void SafetyController_ReportsMutationDisabled()
    {
        var controller = new EnvironmentSafetyController(
            new DenyRemoteMutationGateway(),
            new FakeBackOfficeSecurityAccessor(Helpers.FakeUser.Instance));

        var result = controller.Get();
        var ok = Assert.IsType<OkObjectResult>(result);
        var model = Assert.IsType<EnvironmentManager.Api.Models.EnvironmentSafetyStatusResponseModel>(ok.Value);
        Assert.False(model.RemoteMutationEnabled);
        Assert.Contains("Compare", model.Pipeline, StringComparison.Ordinal);
    }

    private sealed class FakeBackOfficeSecurityAccessor(global::Umbraco.Cms.Core.Models.Membership.IUser? user)
        : global::Umbraco.Cms.Core.Security.IBackOfficeSecurityAccessor
    {
        public global::Umbraco.Cms.Core.Security.IBackOfficeSecurity? BackOfficeSecurity { get; } =
            new FakeBackOfficeSecurity(user);
    }

    private sealed class FakeBackOfficeSecurity(global::Umbraco.Cms.Core.Models.Membership.IUser? user)
        : global::Umbraco.Cms.Core.Security.IBackOfficeSecurity
    {
        public global::Umbraco.Cms.Core.Models.Membership.IUser? CurrentUser => user;
        public bool IsAuthenticated() => user is not null;
        public bool UserHasSectionAccess(string section, global::Umbraco.Cms.Core.Models.Membership.IUser userObject) => true;
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "UMBFY.Umbraco.Ecosystem.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate repository root.");
    }
}
