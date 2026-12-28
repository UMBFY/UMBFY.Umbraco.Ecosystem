using System.Reflection;
using UMBFY.Umbraco.SiteTransfer.Licensing;
using UMBFY.Umbraco.SiteTransfer.Persistence;
using Xunit;

namespace UMBFY.Umbraco.SiteTransfer.Tests.Packaging;

/// <summary>
/// The package was called Environment Manager. What is stored or issued under that name must keep it (ADR-0033): a
/// changed value would lose data, keys or licences without an error.
/// </summary>
public sealed class FormerNameTests
{
    [Fact]
    public void Tables_KeepTheFormerName()
    {
        string[] tables = typeof(SiteTransferConstants)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.Name.EndsWith("TableName", StringComparison.Ordinal))
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToArray();

        Assert.NotEmpty(tables);
        Assert.All(tables, t => Assert.StartsWith("umbfyEnvironmentManager", t, StringComparison.Ordinal));
    }

    [Fact]
    public void MigrationPlan_KeepsItsNameAndStates()
    {
        var plan = new SiteTransferPackageMigrationPlan();

        Assert.Equal("Environment Manager Registry", plan.Name);
        Assert.Equal("environment-manager-content-scope-v16", plan.FinalState);
    }

    [Fact]
    public void StoredKeys_CanStillBeDecrypted() =>
        Assert.Equal("UMBFY.EnvironmentManager.Credentials.v1", SiteTransferConstants.DataProtectionPurpose);

    [Fact]
    public void LicenceFeatureKeys_KeepTheFormerName() =>
        Assert.Contains("EnvironmentManager.Compare", SiteTransferCapabilities.All);
}
