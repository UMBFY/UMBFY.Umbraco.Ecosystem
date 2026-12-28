using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index.Persistence;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Hardening;

public sealed class MigrationAndPackageHardeningTests
{
    [Fact]
    public void MigrationPlan_StartsFromEmpty_AndEndsAtV1()
    {
        var plan = new ContentGuardPackageMigrationPlan();
        Assert.Equal(ContentGuardConstants.PackageId, plan.PackageId);
        Assert.Equal("content-guard-index-v1", plan.FinalState);
        Assert.Contains("content-guard-index-v1", plan.FinalState, StringComparison.Ordinal);
    }

    [Fact]
    public void MigrationStep_IsIdempotentTableCreatePattern()
    {
        var source = File.ReadAllText(Path.Combine(
            FindRepoRoot(),
            "src/Extensions/ContentGuard/UMBFY.Umbraco.ContentGuard/Dependencies/Index/Persistence/ContentGuardPackageMigrationPlan.cs"));
        Assert.Contains("TableExists(ContentGuardIndexConstants.DependencyTableName)", source, StringComparison.Ordinal);
        Assert.Contains("TableExists(ContentGuardIndexConstants.MetaTableName)", source, StringComparison.Ordinal);
        Assert.Contains("Create.Table<DependencyEdgeDto>()", source, StringComparison.Ordinal);
        Assert.Contains("Create.Table<DependencyIndexMetaDto>()", source, StringComparison.Ordinal);
    }

    [Fact]
    public void SchemaVersion_IsStableV1()
    {
        Assert.Equal("1", ContentGuardIndexConstants.SchemaVersion);
    }

    [Fact]
    public void PackageMetadata_IsReleaseReady()
    {
        var csproj = File.ReadAllText(Path.Combine(
            FindRepoRoot(),
            "src/Extensions/ContentGuard/UMBFY.Umbraco.ContentGuard/UMBFY.Umbraco.ContentGuard.csproj"));
        Assert.Contains("<PackageId>UMBFY.Umbraco.ContentGuard</PackageId>", csproj, StringComparison.Ordinal);
        Assert.Contains("<PackageTags>", csproj, StringComparison.Ordinal);
        Assert.Contains("umbraco-marketplace", csproj, StringComparison.Ordinal);
        Assert.Contains("<PackageReadmeFile>", csproj, StringComparison.Ordinal);
        // Commercial, not MIT: this package decides in its own code whether a paid capability runs, and MIT would
        // grant every recipient the right to delete that check and redistribute. LicenceDeclarationTests owns the
        // rule across every package; this keeps the package's own release check honest.
        Assert.Contains("<PackageLicenseFile>LICENSE-COMMERCIAL.txt</PackageLicenseFile>", csproj, StringComparison.Ordinal);
        Assert.DoesNotContain("<PackageLicenseExpression>", csproj, StringComparison.Ordinal);
        Assert.Contains("Umbraco.Cms", csproj, StringComparison.Ordinal);
    }

    [Fact]
    public void PackageDoesNotReferenceTestProjects()
    {
        var csproj = File.ReadAllText(Path.Combine(
            FindRepoRoot(),
            "src/Extensions/ContentGuard/UMBFY.Umbraco.ContentGuard/UMBFY.Umbraco.ContentGuard.csproj"));
        Assert.DoesNotContain("ContentGuard.Tests", csproj, StringComparison.Ordinal);
        Assert.DoesNotContain("UMBFY.Umbraco.MediaOrder", csproj, StringComparison.Ordinal);
        Assert.DoesNotContain("UMBFY.Umbraco.Collaboration", csproj, StringComparison.Ordinal);
        Assert.DoesNotContain("UMBFY.Umbraco.Web", csproj, StringComparison.Ordinal);
        Assert.DoesNotContain("UMBFY.Umbraco.Core", csproj, StringComparison.Ordinal);
        Assert.Contains("UMBFY.Umbraco.Shared", csproj, StringComparison.Ordinal);
        // The Hub installs with every UMBFY package (NuGet dependency); the code still uses Shared contracts only.
        Assert.Contains("UMBFY.Umbraco.Hub.csproj", csproj, StringComparison.Ordinal);
    }

    [Fact]
    public void Composer_RegistersSchemaBootstrap()
    {
        var source = File.ReadAllText(Path.Combine(
            FindRepoRoot(),
            "src/Extensions/ContentGuard/UMBFY.Umbraco.ContentGuard/Composers/ContentGuardComposer.cs"));
        Assert.Contains("IContentGuardIndexSchemaInitializer", source, StringComparison.Ordinal);
        Assert.Contains("IContentGuardIndexBootstrap", source, StringComparison.Ordinal);
        Assert.Contains("IContentGuardIndexBootstrapScheduler", source, StringComparison.Ordinal);
        Assert.Contains("IContentGuardIndexRebuildCoordinator", source, StringComparison.Ordinal);
        Assert.Contains("IContentGuardIndexAdminAccess", source, StringComparison.Ordinal);
        Assert.Contains("IContentGuardUmbracoHostReadiness", source, StringComparison.Ordinal);
        Assert.Contains("ContentGuardIndexBootstrapHandler", source, StringComparison.Ordinal);
        Assert.Contains("UmbracoApplicationStartedNotification", source, StringComparison.Ordinal);
        Assert.Contains("UnattendedInstallNotification", source, StringComparison.Ordinal);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "UMBFY.Umbraco.Ecosystem.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repo root not found.");
    }
}
