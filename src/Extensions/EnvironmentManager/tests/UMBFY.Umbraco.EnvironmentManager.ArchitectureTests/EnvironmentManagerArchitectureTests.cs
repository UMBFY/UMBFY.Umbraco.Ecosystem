using NetArchTest.Rules;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.ArchitectureTests;

public sealed class EnvironmentManagerArchitectureTests
{
    [Fact]
    public void Domain_MustNotDependOnHttpApiOrFrontend()
    {
        TestResult result = Types.InAssembly(typeof(ManagedEnvironment).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Contracts")
            .ShouldNot()
            .HaveDependencyOnAny(
                "UMBFY.Umbraco.EnvironmentManager.Api",
                "UMBFY.Umbraco.EnvironmentManager.Persistence",
                "UMBFY.Umbraco.EnvironmentManager.Remote",
                "Microsoft.AspNetCore.Mvc",
                "Umbraco.Cms.Api.Management",
                "UMBFY.Umbraco.Web",
                "UMBFY.Umbraco.Core")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Domain_MustNotDependOnSystemNetHttp()
    {
        TestResult result = Types.InAssembly(typeof(ManagedEnvironment).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain")
            .ShouldNot()
            .HaveDependencyOn("System.Net.Http")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Package_MustNotDependOnEcosystemWebOrCore()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("UMBFY.Umbraco.Web", "UMBFY.Umbraco.Core")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Domain_MustNotDependOnConcreteDatabase()
    {
        TestResult result = Types.InAssembly(typeof(ManagedEnvironment).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Contracts")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Safety")
            .ShouldNot()
            .HaveDependencyOnAny("NPoco", "Umbraco.Cms.Infrastructure.Persistence", "Umbraco.Cms.Infrastructure.Scoping")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Persistence_MustNotDependOnManagementApiControllers()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Persistence")
            .ShouldNot()
            .HaveDependencyOnAny("UMBFY.Umbraco.EnvironmentManager.Api", "Microsoft.AspNetCore.Mvc")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotOwnHttpClientTransportTypes()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Api")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.EnvironmentManager.Remote")
            .GetResult();

        // Controllers may reference Remote only for exception types if needed; prefer none.
        // RemoteProtocolController is in Api.Remote and must not use HttpRemoteEnvironmentClient.
        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotContainSnapshotCollectors()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Api")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.EnvironmentManager.Snapshots")
            .GetResult();

        // SnapshotsController depends on Contracts/Services only; collectors live under Snapshots.
        // Allow SnapshotsController → Contracts; disallow Api → concrete collectors namespace usage via type refs.
        // NetArchTest: Api.Remote RemoteProtocolController uses ISnapshotCaptureService (Contracts), not Snapshots namespace.
        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Collectors_MustNotDependOnRemoteMutationGateway()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Snapshots")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.EnvironmentManager.Safety")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ComparisonDomain_MustNotDependOnUmbracoHttpOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain.Comparison")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Umbraco.Cms.Core",
                "Umbraco.Cms.Infrastructure",
                "System.Net.Http",
                "NPoco",
                "UMBFY.Umbraco.EnvironmentManager.Persistence",
                "UMBFY.Umbraco.EnvironmentManager.Remote",
                "UMBFY.Umbraco.EnvironmentManager.Api",
                "Microsoft.AspNetCore.Mvc")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ComparisonEngine_MustNotCallRemoteClient()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain.Comparison")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.EnvironmentManager.Contracts.IRemoteEnvironmentClient")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void DriftDomain_MustNotDependOnUmbracoHttpOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain.Drift")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Umbraco.Cms.Core",
                "Umbraco.Cms.Infrastructure",
                "System.Net.Http",
                "NPoco",
                "UMBFY.Umbraco.EnvironmentManager.Persistence",
                "UMBFY.Umbraco.EnvironmentManager.Remote",
                "UMBFY.Umbraco.EnvironmentManager.Api",
                "Microsoft.AspNetCore.Mvc")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void DriftEvaluator_ConsumesComparison_NotCollectors()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain.Drift")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.EnvironmentManager.Snapshots")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void DependencyDomain_MustNotDependOnUmbracoHttpOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Umbraco.Cms.Core",
                "Umbraco.Cms.Infrastructure",
                "System.Net.Http",
                "NPoco",
                "UMBFY.Umbraco.EnvironmentManager.Persistence",
                "UMBFY.Umbraco.EnvironmentManager.Remote",
                "UMBFY.Umbraco.EnvironmentManager.Api",
                "Microsoft.AspNetCore.Mvc",
                "UMBFY.Umbraco.EnvironmentManager.Snapshots")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotContainDependencyGraphAlgorithms()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Api")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies.DependencyAnalysisEngine")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ImpactDomain_MustNotDependOnUmbracoHttpOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain.Impact")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Umbraco.Cms.Core",
                "Umbraco.Cms.Infrastructure",
                "System.Net.Http",
                "NPoco",
                "UMBFY.Umbraco.EnvironmentManager.Persistence",
                "UMBFY.Umbraco.EnvironmentManager.Remote",
                "UMBFY.Umbraco.EnvironmentManager.Api",
                "Microsoft.AspNetCore.Mvc",
                "UMBFY.Umbraco.EnvironmentManager.Snapshots")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotContainImpactScoringAlgorithms()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Api")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.EnvironmentManager.Domain.Impact.ImpactAnalysisEngine")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ImpactDomain_MustNotDependOnMutationGateway()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain.Impact")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.EnvironmentManager.Contracts.IRemoteMutationGateway")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void PlanningDomain_MustNotDependOnUmbracoHttpOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain.Planning")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Umbraco.Cms.Core",
                "Umbraco.Cms.Infrastructure",
                "System.Net.Http",
                "NPoco",
                "UMBFY.Umbraco.EnvironmentManager.Persistence",
                "UMBFY.Umbraco.EnvironmentManager.Remote",
                "UMBFY.Umbraco.EnvironmentManager.Api",
                "Microsoft.AspNetCore.Mvc",
                "UMBFY.Umbraco.EnvironmentManager.Snapshots")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotContainPlanningOrderingAlgorithms()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Api")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.EnvironmentManager.Domain.Planning.PromotionPlanEngine")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void PlanningDomain_MustNotDependOnMutationGateway()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain.Planning")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.EnvironmentManager.Contracts.IRemoteMutationGateway")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ApprovalDomain_MustNotDependOnUmbracoHttpOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain.Approval")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Umbraco.Cms.Core",
                "Umbraco.Cms.Infrastructure",
                "System.Net.Http",
                "NPoco",
                "UMBFY.Umbraco.EnvironmentManager.Persistence",
                "UMBFY.Umbraco.EnvironmentManager.Remote",
                "UMBFY.Umbraco.EnvironmentManager.Api",
                "Microsoft.AspNetCore.Mvc",
                "UMBFY.Umbraco.EnvironmentManager.Snapshots")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotContainApprovalPolicyEngine()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Api")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.EnvironmentManager.Domain.Approval.ApprovalPolicyEvaluator")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ApprovalDomain_MustNotDependOnMutationGateway()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain.Approval")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.EnvironmentManager.Contracts.IRemoteMutationGateway")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ApprovalDomain_MustNotDependOnImpactEngine()
    {
        // Governance consumes immutable ENV-07 plan risk; it must not recalculate ENV-06.
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain.Approval")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.EnvironmentManager.Domain.Impact.ImpactAnalysisEngine")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotContainGovernanceEvaluatorAlgorithms()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Api")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.EnvironmentManager.Domain.Approval.GovernanceEvaluator")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ExecutionDomain_MustNotDependOnUmbracoHttpOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain.Execution")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Umbraco.Cms.Core",
                "Umbraco.Cms.Infrastructure",
                "System.Net.Http",
                "NPoco",
                "UMBFY.Umbraco.EnvironmentManager.Persistence",
                "UMBFY.Umbraco.EnvironmentManager.Remote",
                "UMBFY.Umbraco.EnvironmentManager.Api",
                "Microsoft.AspNetCore.Mvc",
                "UMBFY.Umbraco.EnvironmentManager.Mutations")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotContainMutationAdapterLogic()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Api")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.EnvironmentManager.Mutations.LocalUmbracoSchemaMutationAdapter")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotContainExecutionRevalidatorAlgorithms()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Api")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.EnvironmentManager.Domain.Execution.ExecutionRevalidator")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void VerificationDomain_MustNotDependOnUmbracoHttpOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain.Verification")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Umbraco.Cms.Core",
                "Umbraco.Cms.Infrastructure",
                "System.Net.Http",
                "NPoco",
                "UMBFY.Umbraco.EnvironmentManager.Persistence",
                "UMBFY.Umbraco.EnvironmentManager.Remote",
                "UMBFY.Umbraco.EnvironmentManager.Api",
                "Microsoft.AspNetCore.Mvc",
                "UMBFY.Umbraco.EnvironmentManager.Mutations")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotContainVerificationEngineAlgorithms()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Api")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.EnvironmentManager.Domain.Verification.DeploymentVerificationEngine")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void RecoveryDomain_MustNotDependOnUmbracoHttpOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain.Recovery")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Umbraco.Cms.Core",
                "Umbraco.Cms.Infrastructure",
                "System.Net.Http",
                "NPoco",
                "UMBFY.Umbraco.EnvironmentManager.Persistence",
                "UMBFY.Umbraco.EnvironmentManager.Remote",
                "UMBFY.Umbraco.EnvironmentManager.Api",
                "Microsoft.AspNetCore.Mvc",
                "UMBFY.Umbraco.EnvironmentManager.Mutations")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotContainRecoveryEngineAlgorithms()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Api")
            .ShouldNot()
            .HaveDependencyOnAny(
                "UMBFY.Umbraco.EnvironmentManager.Domain.Recovery.RecoveryAssessmentEngine",
                "UMBFY.Umbraco.EnvironmentManager.Domain.Recovery.RecoveryPlanEngine",
                "UMBFY.Umbraco.EnvironmentManager.Domain.Recovery.RecoveryVerificationEngine")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void DashboardAndBootstrapDomain_MustNotDependOnUmbracoHttpOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain.Dashboard")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain.Bootstrap")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain.Setup")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain.Routes")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain.Credentials")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain.Diagnostics")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Umbraco.Cms.Core",
                "Umbraco.Cms.Infrastructure",
                "System.Net.Http",
                "NPoco",
                "UMBFY.Umbraco.EnvironmentManager.Persistence",
                "UMBFY.Umbraco.EnvironmentManager.Remote",
                "UMBFY.Umbraco.EnvironmentManager.Api",
                "Microsoft.AspNetCore.Mvc")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotContainBootstrapCandidateEvaluator()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Api")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.EnvironmentManager.Domain.Bootstrap.BootstrapCandidateEvaluator")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    private static string Format(TestResult result)
    {
        if (result.FailingTypeNames is null || result.FailingTypeNames.Count == 0)
        {
            return "Architecture rule failed.";
        }

        return "Architecture rule failed: " + string.Join(", ", result.FailingTypeNames);
    }
}
