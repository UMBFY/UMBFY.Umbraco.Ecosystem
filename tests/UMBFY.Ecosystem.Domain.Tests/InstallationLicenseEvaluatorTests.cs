using UMBFY.Ecosystem.Application.Services;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using Xunit;

namespace UMBFY.Ecosystem.Domain.Tests;

/// <summary>Which licences cover an installation in Admin, and what state it is in.</summary>
public sealed class InstallationLicenseEvaluatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Org = Guid.NewGuid();
    private static readonly Guid OtherOrg = Guid.NewGuid();

    private static Installation Site(Guid? org = null) => new()
    {
        Id = Guid.NewGuid(),
        OrganizationId = org ?? Org,
        InstallationKey = Guid.NewGuid(),
        CredentialHash = "h",
        CredentialSalt = "s",
    };

    private static License Lic(
        LicenseStatus status,
        Guid? installation = null,
        Guid? org = null,
        string? package = "UMBFY.Umbraco.StarterKit",
        DateTimeOffset? validTo = null,
        DateTimeOffset? graceUntil = null,
        DateTimeOffset? validFrom = null) => new()
    {
        Id = Guid.NewGuid(),
        OrganizationId = org ?? Org,
        ProductId = Guid.NewGuid(),
        InstallationId = installation,
        PackageId = package,
        Status = status,
        ValidFromUtc = validFrom,
        ValidToUtc = validTo,
        GraceUntilUtc = graceUntil,
    };

    [Fact]
    public void NoLicence_IsNone()
    {
        InstallationLicenseSummary s = InstallationLicenseEvaluator.Evaluate(Site(), [], Now);
        Assert.Equal(InstallationLicenseState.None, s.State);
        Assert.Empty(s.LicensedPackageIds);
    }

    [Fact]
    public void AssignedLicence_CoversOnlyItsInstallation()
    {
        Installation a = Site();
        Installation b = Site();
        License assigned = Lic(LicenseStatus.Active, installation: a.Id);

        Assert.Equal(InstallationLicenseState.Licensed, InstallationLicenseEvaluator.Evaluate(a, [assigned], Now).State);
        Assert.Equal(InstallationLicenseState.None, InstallationLicenseEvaluator.Evaluate(b, [assigned], Now).State);
    }

    [Fact]
    public void OrganisationWideLicence_CoversEveryInstallationOfThatOrganisationOnly()
    {
        License orgWide = Lic(LicenseStatus.Active);
        Assert.Equal(InstallationLicenseState.Licensed, InstallationLicenseEvaluator.Evaluate(Site(), [orgWide], Now).State);
        Assert.Equal(InstallationLicenseState.None, InstallationLicenseEvaluator.Evaluate(Site(OtherOrg), [orgWide], Now).State);
    }

    [Theory]
    [InlineData(LicenseStatus.Active, InstallationLicenseState.Licensed)]
    [InlineData(LicenseStatus.Trial, InstallationLicenseState.Trial)]
    [InlineData(LicenseStatus.Grace, InstallationLicenseState.Grace)]
    [InlineData(LicenseStatus.Expired, InstallationLicenseState.Expired)]
    [InlineData(LicenseStatus.Revoked, InstallationLicenseState.Expired)]
    [InlineData(LicenseStatus.Suspended, InstallationLicenseState.Expired)]
    public void Status_MapsToState(LicenseStatus status, InstallationLicenseState expected) =>
        Assert.Equal(expected, InstallationLicenseEvaluator.StateOf(Lic(status), Now));

    [Fact]
    public void Dates_WinOverStoredStatus()
    {
        Assert.Equal(InstallationLicenseState.Expired, InstallationLicenseEvaluator.StateOf(Lic(LicenseStatus.Active, validTo: Now.AddDays(-1)), Now));
        Assert.Equal(InstallationLicenseState.Grace, InstallationLicenseEvaluator.StateOf(Lic(LicenseStatus.Active, validTo: Now.AddDays(-1), graceUntil: Now.AddDays(5)), Now));
        Assert.Equal(InstallationLicenseState.None, InstallationLicenseEvaluator.StateOf(Lic(LicenseStatus.Active, validFrom: Now.AddDays(3)), Now));
        Assert.Equal(InstallationLicenseState.Licensed, InstallationLicenseEvaluator.StateOf(Lic(LicenseStatus.Active, validTo: Now.AddDays(30)), Now));
    }

    [Fact]
    public void BestState_Wins_AndOnlyUsableLicencesListTheirPackages()
    {
        Installation site = Site();
        InstallationLicenseSummary s = InstallationLicenseEvaluator.Evaluate(
            site,
            [
                Lic(LicenseStatus.Expired, package: "UMBFY.Umbraco.ContentGuard"),
                Lic(LicenseStatus.Trial, installation: site.Id, package: "UMBFY.Umbraco.MediaOrder"),
                Lic(LicenseStatus.Active, package: "UMBFY.Umbraco.StarterKit"),
                Lic(LicenseStatus.Active, org: OtherOrg, package: "UMBFY.Umbraco.Collaboration"),
            ],
            Now);

        Assert.Equal(InstallationLicenseState.Licensed, s.State);
        Assert.Equal(["UMBFY.Umbraco.MediaOrder", "UMBFY.Umbraco.StarterKit"], s.LicensedPackageIds);
    }
}
