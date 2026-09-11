using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using Xunit;

namespace UMBFY.Ecosystem.Domain.Tests;

public sealed class PortalMembershipAndLicenseTests
{
    [Theory]
    [InlineData(OrganizationMembershipRole.Member, OrganizationMembershipRole.Member, true)]
    [InlineData(OrganizationMembershipRole.Member, OrganizationMembershipRole.Admin, false)]
    [InlineData(OrganizationMembershipRole.Admin, OrganizationMembershipRole.Member, true)]
    [InlineData(OrganizationMembershipRole.Owner, OrganizationMembershipRole.Admin, true)]
    [InlineData(OrganizationMembershipRole.Admin, OrganizationMembershipRole.Owner, false)]
    public void Membership_MeetsMinimumRole(OrganizationMembershipRole actual, OrganizationMembershipRole required, bool expected)
    {
        var membership = new OrganizationMembership
        {
            Id = Guid.NewGuid(),
            OrganizationId = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            Role = actual,
            CreatedUtc = DateTimeOffset.UtcNow,
        };

        Assert.Equal(expected, membership.MeetsMinimumRole(required));
    }

    [Fact]
    public void License_HumanStatus_Maps_Dates_And_Revoked()
    {
        DateTimeOffset now = DateTimeOffset.Parse("2026-09-11T12:00:00Z");

        Assert.Equal(
            PortalLicenseHumanStatus.ExpiringSoon,
            PortalLicenseHumanStatus.FromLicense(LicenseStatus.Active, now.AddDays(10), now));
        Assert.Equal(
            PortalLicenseHumanStatus.Expired,
            PortalLicenseHumanStatus.FromLicense(LicenseStatus.Active, now.AddDays(-1), now));
        Assert.Equal(
            PortalLicenseHumanStatus.Suspended,
            PortalLicenseHumanStatus.FromLicense(LicenseStatus.Revoked, now.AddDays(100), now));
        Assert.Equal(
            PortalLicenseHumanStatus.Trial,
            PortalLicenseHumanStatus.FromLicense(LicenseStatus.Trial, now.AddDays(60), now));
        Assert.Equal(
            PortalLicenseHumanStatus.Active,
            PortalLicenseHumanStatus.FromLicense(LicenseStatus.Active, null, now));
        Assert.Equal(
            PortalLicenseHumanStatus.Suspended,
            PortalLicenseHumanStatus.FromLicense(LicenseStatus.Grace, now.AddDays(30), now));
        Assert.Equal(
            PortalLicenseHumanStatus.Suspended,
            PortalLicenseHumanStatus.FromLicense(LicenseStatus.Suspended, now.AddDays(30), now));
    }
}
