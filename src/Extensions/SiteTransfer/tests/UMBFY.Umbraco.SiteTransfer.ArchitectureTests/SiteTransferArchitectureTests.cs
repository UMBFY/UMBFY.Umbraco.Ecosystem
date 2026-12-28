using NetArchTest.Rules;
using UMBFY.Umbraco.SiteTransfer.Domain.Environments;
using Xunit;

namespace UMBFY.Umbraco.SiteTransfer.ArchitectureTests;

public sealed class SiteTransferArchitectureTests
{
    [Fact]
    public void Domain_MustNotDependOnHttpApiOrFrontend()
    {
        TestResult result = Types.InAssembly(typeof(ManagedEnvironment).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Contracts")
            .ShouldNot()
            .HaveDependencyOnAny(
                "UMBFY.Umbraco.SiteTransfer.Api",
                "UMBFY.Umbraco.SiteTransfer.Persistence",
                "UMBFY.Umbraco.SiteTransfer.Remote",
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
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain")
            .ShouldNot()
            .HaveDependencyOn("System.Net.Http")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Package_MustNotDependOnEcosystemWebOrCore()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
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
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Contracts")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Safety")
            .ShouldNot()
            .HaveDependencyOnAny("NPoco", "Umbraco.Cms.Infrastructure.Persistence", "Umbraco.Cms.Infrastructure.Scoping")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Persistence_MustNotDependOnManagementApiControllers()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Persistence")
            .ShouldNot()
            .HaveDependencyOnAny("UMBFY.Umbraco.SiteTransfer.Api", "Microsoft.AspNetCore.Mvc")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotOwnHttpClientTransportTypes()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Api")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.SiteTransfer.Remote")
            .GetResult();

        // Controllers may reference Remote only for exception types if needed; prefer none.
        // RemoteProtocolController is in Api.Remote and must not use HttpRemoteEnvironmentClient.
        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotContainSnapshotCollectors()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Api")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.SiteTransfer.Snapshots")
            .GetResult();

        // SnapshotsController depends on Contracts/Services only; collectors live under Snapshots.
        // Allow SnapshotsController → Contracts; disallow Api → concrete collectors namespace usage via type refs.
        // NetArchTest: Api.Remote RemoteProtocolController uses ISnapshotCaptureService (Contracts), not Snapshots namespace.
        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Collectors_MustNotDependOnRemoteMutationGateway()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Snapshots")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.SiteTransfer.Safety")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ComparisonDomain_MustNotDependOnUmbracoHttpOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain.Comparison")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Umbraco.Cms.Core",
                "Umbraco.Cms.Infrastructure",
                "System.Net.Http",
                "NPoco",
                "UMBFY.Umbraco.SiteTransfer.Persistence",
                "UMBFY.Umbraco.SiteTransfer.Remote",
                "UMBFY.Umbraco.SiteTransfer.Api",
                "Microsoft.AspNetCore.Mvc")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ComparisonEngine_MustNotCallRemoteClient()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain.Comparison")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.SiteTransfer.Contracts.IRemoteEnvironmentClient")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void DriftDomain_MustNotDependOnUmbracoHttpOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain.Drift")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Umbraco.Cms.Core",
                "Umbraco.Cms.Infrastructure",
                "System.Net.Http",
                "NPoco",
                "UMBFY.Umbraco.SiteTransfer.Persistence",
                "UMBFY.Umbraco.SiteTransfer.Remote",
                "UMBFY.Umbraco.SiteTransfer.Api",
                "Microsoft.AspNetCore.Mvc")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void DriftEvaluator_ConsumesComparison_NotCollectors()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain.Drift")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.SiteTransfer.Snapshots")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void DependencyDomain_MustNotDependOnUmbracoHttpOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain.Dependencies")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Umbraco.Cms.Core",
                "Umbraco.Cms.Infrastructure",
                "System.Net.Http",
                "NPoco",
                "UMBFY.Umbraco.SiteTransfer.Persistence",
                "UMBFY.Umbraco.SiteTransfer.Remote",
                "UMBFY.Umbraco.SiteTransfer.Api",
                "Microsoft.AspNetCore.Mvc",
                "UMBFY.Umbraco.SiteTransfer.Snapshots")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotContainDependencyGraphAlgorithms()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Api")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.SiteTransfer.Domain.Dependencies.DependencyAnalysisEngine")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ImpactDomain_MustNotDependOnUmbracoHttpOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain.Impact")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Umbraco.Cms.Core",
                "Umbraco.Cms.Infrastructure",
                "System.Net.Http",
                "NPoco",
                "UMBFY.Umbraco.SiteTransfer.Persistence",
                "UMBFY.Umbraco.SiteTransfer.Remote",
                "UMBFY.Umbraco.SiteTransfer.Api",
                "Microsoft.AspNetCore.Mvc",
                "UMBFY.Umbraco.SiteTransfer.Snapshots")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotContainImpactScoringAlgorithms()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Api")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.SiteTransfer.Domain.Impact.ImpactAnalysisEngine")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ImpactDomain_MustNotDependOnMutationGateway()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain.Impact")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.SiteTransfer.Contracts.IRemoteMutationGateway")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void PlanningDomain_MustNotDependOnUmbracoHttpOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain.Planning")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Umbraco.Cms.Core",
                "Umbraco.Cms.Infrastructure",
                "System.Net.Http",
                "NPoco",
                "UMBFY.Umbraco.SiteTransfer.Persistence",
                "UMBFY.Umbraco.SiteTransfer.Remote",
                "UMBFY.Umbraco.SiteTransfer.Api",
                "Microsoft.AspNetCore.Mvc",
                "UMBFY.Umbraco.SiteTransfer.Snapshots")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotContainPlanningOrderingAlgorithms()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Api")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.SiteTransfer.Domain.Planning.PromotionPlanEngine")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void PlanningDomain_MustNotDependOnMutationGateway()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain.Planning")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.SiteTransfer.Contracts.IRemoteMutationGateway")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ApprovalDomain_MustNotDependOnUmbracoHttpOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain.Approval")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Umbraco.Cms.Core",
                "Umbraco.Cms.Infrastructure",
                "System.Net.Http",
                "NPoco",
                "UMBFY.Umbraco.SiteTransfer.Persistence",
                "UMBFY.Umbraco.SiteTransfer.Remote",
                "UMBFY.Umbraco.SiteTransfer.Api",
                "Microsoft.AspNetCore.Mvc",
                "UMBFY.Umbraco.SiteTransfer.Snapshots")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotContainApprovalPolicyEngine()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Api")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.SiteTransfer.Domain.Approval.ApprovalPolicyEvaluator")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ApprovalDomain_MustNotDependOnMutationGateway()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain.Approval")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.SiteTransfer.Contracts.IRemoteMutationGateway")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ApprovalDomain_MustNotDependOnImpactEngine()
    {
        // Governance consumes immutable ENV-07 plan risk; it must not recalculate ENV-06.
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain.Approval")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.SiteTransfer.Domain.Impact.ImpactAnalysisEngine")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotContainGovernanceEvaluatorAlgorithms()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Api")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.SiteTransfer.Domain.Approval.GovernanceEvaluator")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ExecutionDomain_MustNotDependOnUmbracoHttpOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain.Execution")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Umbraco.Cms.Core",
                "Umbraco.Cms.Infrastructure",
                "System.Net.Http",
                "NPoco",
                "UMBFY.Umbraco.SiteTransfer.Persistence",
                "UMBFY.Umbraco.SiteTransfer.Remote",
                "UMBFY.Umbraco.SiteTransfer.Api",
                "Microsoft.AspNetCore.Mvc",
                "UMBFY.Umbraco.SiteTransfer.Mutations")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotContainMutationAdapterLogic()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Api")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.SiteTransfer.Mutations.LocalUmbracoSchemaMutationAdapter")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotContainExecutionRevalidatorAlgorithms()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Api")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.SiteTransfer.Domain.Execution.ExecutionRevalidator")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void VerificationDomain_MustNotDependOnUmbracoHttpOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain.Verification")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Umbraco.Cms.Core",
                "Umbraco.Cms.Infrastructure",
                "System.Net.Http",
                "NPoco",
                "UMBFY.Umbraco.SiteTransfer.Persistence",
                "UMBFY.Umbraco.SiteTransfer.Remote",
                "UMBFY.Umbraco.SiteTransfer.Api",
                "Microsoft.AspNetCore.Mvc",
                "UMBFY.Umbraco.SiteTransfer.Mutations")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotContainVerificationEngineAlgorithms()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Api")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.SiteTransfer.Domain.Verification.DeploymentVerificationEngine")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void RecoveryDomain_MustNotDependOnUmbracoHttpOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain.Recovery")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Umbraco.Cms.Core",
                "Umbraco.Cms.Infrastructure",
                "System.Net.Http",
                "NPoco",
                "UMBFY.Umbraco.SiteTransfer.Persistence",
                "UMBFY.Umbraco.SiteTransfer.Remote",
                "UMBFY.Umbraco.SiteTransfer.Api",
                "Microsoft.AspNetCore.Mvc",
                "UMBFY.Umbraco.SiteTransfer.Mutations")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotContainRecoveryEngineAlgorithms()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Api")
            .ShouldNot()
            .HaveDependencyOnAny(
                "UMBFY.Umbraco.SiteTransfer.Domain.Recovery.RecoveryAssessmentEngine",
                "UMBFY.Umbraco.SiteTransfer.Domain.Recovery.RecoveryPlanEngine",
                "UMBFY.Umbraco.SiteTransfer.Domain.Recovery.RecoveryVerificationEngine")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void DashboardAndBootstrapDomain_MustNotDependOnUmbracoHttpOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain.Dashboard")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain.Bootstrap")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain.Setup")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain.Routes")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain.Credentials")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Domain.Diagnostics")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Umbraco.Cms.Core",
                "Umbraco.Cms.Infrastructure",
                "System.Net.Http",
                "NPoco",
                "UMBFY.Umbraco.SiteTransfer.Persistence",
                "UMBFY.Umbraco.SiteTransfer.Remote",
                "UMBFY.Umbraco.SiteTransfer.Api",
                "Microsoft.AspNetCore.Mvc")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Controllers_MustNotContainBootstrapCandidateEvaluator()
    {
        TestResult result = Types.InAssembly(typeof(SiteTransferConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.SiteTransfer.Api")
            .ShouldNot()
            .HaveDependencyOn("UMBFY.Umbraco.SiteTransfer.Domain.Bootstrap.BootstrapCandidateEvaluator")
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
