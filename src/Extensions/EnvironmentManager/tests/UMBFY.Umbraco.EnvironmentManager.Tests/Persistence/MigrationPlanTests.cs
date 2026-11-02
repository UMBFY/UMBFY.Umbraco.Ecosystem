using UMBFY.Umbraco.EnvironmentManager.Persistence;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Persistence;

public sealed class MigrationPlanTests
{
    [Fact]
    public void MigrationPlan_IncludesEnv00AndEnv01Steps()
    {
        string path = Path.Combine(
            FindRepoRoot(),
            "src/Extensions/EnvironmentManager/UMBFY.Umbraco.EnvironmentManager/Persistence/EnvironmentManagerPackageMigrationPlan.cs");
        string source = File.ReadAllText(path);

        Assert.Contains("environment-manager-registry-v1", source, StringComparison.Ordinal);
        Assert.Contains("environment-manager-connectivity-v2", source, StringComparison.Ordinal);
        Assert.Contains("environment-manager-snapshots-v3", source, StringComparison.Ordinal);
        Assert.Contains("environment-manager-comparisons-v4", source, StringComparison.Ordinal);
        Assert.Contains("environment-manager-drift-v5", source, StringComparison.Ordinal);
        Assert.Contains("environment-manager-dependencies-v6", source, StringComparison.Ordinal);
        Assert.Contains("environment-manager-impact-v7", source, StringComparison.Ordinal);
        Assert.Contains("environment-manager-promotion-planning-v8", source, StringComparison.Ordinal);
        Assert.Contains("environment-manager-approval-governance-v9", source, StringComparison.Ordinal);
        Assert.Contains("environment-manager-controlled-promotion-v10", source, StringComparison.Ordinal);
        Assert.Contains("environment-manager-verification-v11", source, StringComparison.Ordinal);
        Assert.Contains("environment-manager-recovery-v12", source, StringComparison.Ordinal);
        Assert.Contains("environment-manager-dashboard-v13", source, StringComparison.Ordinal);
        Assert.Contains("CreateEnvironmentManagerApprovalTables", source, StringComparison.Ordinal);
        Assert.Contains("CreateEnvironmentManagerDeploymentTables", source, StringComparison.Ordinal);
        Assert.Contains("CreateEnvironmentManagerVerificationTables", source, StringComparison.Ordinal);
        Assert.Contains("CreateEnvironmentManagerRecoveryTables", source, StringComparison.Ordinal);
        Assert.Contains("CreateEnvironmentManagerDashboardTables", source, StringComparison.Ordinal);
        Assert.Contains("VerificationsTableName", source, StringComparison.Ordinal);
        Assert.Contains("RecoveryAssessmentsTableName", source, StringComparison.Ordinal);
        Assert.Contains("RecoveryPlansTableName", source, StringComparison.Ordinal);
        Assert.Contains("RecoveryExecutionsTableName", source, StringComparison.Ordinal);
        Assert.Contains("RecoveryApprovalsTableName", source, StringComparison.Ordinal);
        Assert.Contains("PromotionRoutesTableName", source, StringComparison.Ordinal);
        Assert.Contains("CredentialAuditsTableName", source, StringComparison.Ordinal);
        Assert.Contains("SetupStateTableName", source, StringComparison.Ordinal);
        Assert.Contains("AddEnvironmentConnectionState", source, StringComparison.Ordinal);
        Assert.Contains("CreateEnvironmentManagerSnapshotTables", source, StringComparison.Ordinal);
        Assert.Contains("CreateEnvironmentManagerComparisonTables", source, StringComparison.Ordinal);
        Assert.Contains("CreateEnvironmentManagerDriftTables", source, StringComparison.Ordinal);
        Assert.Contains("CreateEnvironmentManagerDependencyTables", source, StringComparison.Ordinal);
        // SQL Server: ALTER TABLE ... ADD [col]; SQLite: ADD COLUMN. Never hard-code ADD COLUMN alone.
        Assert.Contains("sqlite ? \"ADD COLUMN\" : \"ADD\"", source, StringComparison.Ordinal);
        Assert.Contains("EnvironmentDtoV1", source, StringComparison.Ordinal);
        Assert.Contains("CredentialsTableName", source, StringComparison.Ordinal);
        Assert.Contains("SnapshotsTableName", source, StringComparison.Ordinal);
    }

    [Fact]
    public void PackageMigrationPlan_IsConstructable()
    {
        var plan = new EnvironmentManagerPackageMigrationPlan();
        Assert.False(string.IsNullOrWhiteSpace(plan.PackageName));
        Assert.Contains("Environment Manager", plan.PackageName, StringComparison.OrdinalIgnoreCase);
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
