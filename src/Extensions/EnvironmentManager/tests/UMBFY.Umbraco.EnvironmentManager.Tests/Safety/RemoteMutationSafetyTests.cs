using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api;
using UMBFY.Umbraco.EnvironmentManager.Api.Remote;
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
        Assert.Contains("read-only", gateway.DenialReason, StringComparison.OrdinalIgnoreCase);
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
    public void Controllers_ExposeNoGenericRemoteMutationActions()
    {
        Type[] controllers = typeof(EnvironmentManagerConstants).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && t is { IsAbstract: false, IsInterface: false })
            .ToArray();

        // Generic / unrestricted mutation names remain forbidden.
        // ENV-09 allows only the narrow ExecuteMutationStep remote contract (+ management Execute on DeploymentsController).
        string[] forbidden =
        [
            "Sync", "Synchronize", "Rollback", "ExecuteRemote", "Push",
            "CreateContent", "DeleteRemote", "Upload", "ExecuteJson", "RunScript"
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
        Assert.Contains(typeof(RemoteProtocolController), controllers);
        Assert.Contains(typeof(DeploymentsController), controllers);
        Assert.Contains(typeof(VerificationsController), controllers);

        // ENV-10 verify endpoints are read-only; Verify must remain allowed.
        MethodInfo[] verificationMethods = typeof(VerificationsController)
            .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
        Assert.Contains(verificationMethods, m => m.Name == "Verify");
        Assert.DoesNotContain(verificationMethods, m =>
            m.Name.Contains("Repair", StringComparison.OrdinalIgnoreCase)
            || m.Name.Contains("Rollback", StringComparison.OrdinalIgnoreCase));

        Type remote = typeof(RemoteProtocolController);
        MethodInfo[] remoteMethods = remote.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
        Assert.Contains(remoteMethods, m => m.Name is "GetIdentity" or "GetHealth" or "GetCapabilities" or "GetSnapshot");

        MethodInfo[] remotePosts = remoteMethods
            .Where(m => m.GetCustomAttributes(typeof(HttpPostAttribute), false).Length > 0)
            .ToArray();

        // One endpoint changes items. GetContentSnapshot reads; it is a POST because a scope does not fit in an address.
        Assert.Equal(["ExecuteMutationStep", "GetContentSnapshot"], remotePosts.Select(m => m.Name).Order(StringComparer.Ordinal));

        // One endpoint takes files, which stay unused until a mutation step refers to them.
        Assert.Equal(
            "PutContentFile",
            Assert.Single(remoteMethods, m => m.GetCustomAttributes(typeof(HttpPutAttribute), false).Length > 0).Name);
        Assert.DoesNotContain(remoteMethods, m => m.GetCustomAttributes(typeof(HttpDeleteAttribute), false).Length > 0);

        // Management execute accepts PlanId only — no client step payload type on the service contract.
        Assert.Contains(
            typeof(DeploymentsController).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly),
            m => m.Name == "Execute");
        Assert.DoesNotContain(
            typeof(IEnvironmentPromotionExecutionService).GetMethods(),
            m => m.GetParameters().Any(p =>
                p.Name is not null && p.Name.Contains("step", StringComparison.OrdinalIgnoreCase)
                && p.ParameterType != typeof(CancellationToken)));
    }

    [Fact]
    public void EnvironmentDto_HasNoSecretColumns()
    {
        string root = FindRepoRoot();
        string environmentDto = File.ReadAllText(Path.Combine(
            root,
            "src/Extensions/EnvironmentManager/UMBFY.Umbraco.EnvironmentManager/Persistence/EnvironmentDto.cs"));
        string credentialDto = File.ReadAllText(Path.Combine(
            root,
            "src/Extensions/EnvironmentManager/UMBFY.Umbraco.EnvironmentManager/Persistence/CredentialDto.cs"));

        Assert.DoesNotContain("[Column(\"password\")]", environmentDto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("[Column(\"apiKey\")]", environmentDto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("[Column(\"token\")]", environmentDto, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("[Column(\"credentialReference\")]", environmentDto, StringComparison.Ordinal);
        Assert.Contains("[Column(\"protectedSecret\")]", credentialDto, StringComparison.Ordinal);
        Assert.Contains("DataProtection", credentialDto, StringComparison.OrdinalIgnoreCase);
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

    [Fact]
    public void HttpClientHandler_DoesNotBypassTlsValidation()
    {
        string composer = File.ReadAllText(Path.Combine(
            FindRepoRoot(),
            "src/Extensions/EnvironmentManager/UMBFY.Umbraco.EnvironmentManager/Composers/EnvironmentManagerComposer.cs"));

        Assert.DoesNotContain("ServerCertificateCustomValidationCallback", composer, StringComparison.Ordinal);
        Assert.Contains("AllowAutoRedirect = false", composer, StringComparison.Ordinal);
    }

    [Fact]
    public void VerificationsController_HasNoRepairOrRollbackAndVerificationDomainAvoidsMutations()
    {
        MethodInfo[] methods = typeof(VerificationsController)
            .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
        Assert.DoesNotContain(methods, m =>
            m.Name.Contains("Repair", StringComparison.OrdinalIgnoreCase)
            || m.Name.Contains("Rollback", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(methods, m => m.Name == "Verify");

        string verificationRoot = Path.Combine(
            FindRepoRoot(),
            "src/Extensions/EnvironmentManager/UMBFY.Umbraco.EnvironmentManager/Domain/Verification");
        Assert.True(Directory.Exists(verificationRoot));
        foreach (string file in Directory.EnumerateFiles(verificationRoot, "*.cs"))
        {
            string text = File.ReadAllText(file);
            Assert.DoesNotContain("UMBFY.Umbraco.EnvironmentManager.Mutations", text, StringComparison.Ordinal);
            Assert.DoesNotContain("using UMBFY.Umbraco.EnvironmentManager.Mutations", text, StringComparison.Ordinal);
        }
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
