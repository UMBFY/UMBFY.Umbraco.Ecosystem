using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Licensing;
using Xunit;

namespace UMBFY.Umbraco.Hub.Tests;

public sealed class UmbfyLicenseMapperTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 18, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("Active", null, UmbfyLicenseState.Active, true)]
    [InlineData("Trial", null, UmbfyLicenseState.Trial, true)]
    [InlineData("Grace", null, UmbfyLicenseState.Grace, true)]
    [InlineData("Expired", null, UmbfyLicenseState.Expired, false)]
    [InlineData("Suspended", null, UmbfyLicenseState.Suspended, false)]
    [InlineData("Revoked", null, UmbfyLicenseState.Revoked, false)]
    [InlineData("Invalid", null, UmbfyLicenseState.Revoked, false)]
    [InlineData("ExpiringSoon", null, UmbfyLicenseState.Active, true)]
    [InlineData("Unavailable", null, UmbfyLicenseState.Unavailable, false)]
    [InlineData("Unlicensed", null, UmbfyLicenseState.Unlicensed, false)]
    [InlineData("", "Active", UmbfyLicenseState.Active, true)]
    [InlineData(null, "Trial", UmbfyLicenseState.Trial, true)]
    [InlineData("weird-token", null, UmbfyLicenseState.Unknown, false)]
    public void MapState_MapsKnownTokens(
        string? status,
        string? humanStatus,
        UmbfyLicenseState expected,
        bool usable)
    {
        UmbfyLicenseState state = UmbfyLicenseMapper.MapState(status, humanStatus, validToUtc: null, Now);
        Assert.Equal(expected, state);
        Assert.Equal(usable, UmbfyLicenseMapper.IsUsableState(state));
    }

    [Fact]
    public void MapState_ActivePastValidTo_BecomesExpired()
    {
        UmbfyLicenseState state = UmbfyLicenseMapper.MapState(
            "Active",
            "Active",
            Now.AddDays(-1),
            Now);
        Assert.Equal(UmbfyLicenseState.Expired, state);
        Assert.False(UmbfyLicenseMapper.IsUsableState(state));
    }

    [Fact]
    public void FromInstallationLicense_MapsDtoFields()
    {
        var dto = new UmbfyInstallationLicenseDto
        {
            LicenseId = Guid.NewGuid(),
            PackageId = "UMBFY.Umbraco.ContentGuard",
            ProductName = "Content Guard",
            PlanName = "Pro",
            Status = "Active",
            HumanStatus = "ExpiringSoon",
            ValidFromUtc = Now.AddDays(-30),
            ValidToUtc = Now.AddDays(10),
            ManageSubscriptionUrl = "https://portal.example/subscriptions",
        };

        UmbfyLicenseInfo info = UmbfyLicenseMapper.FromInstallationLicense(dto, Now);
        Assert.Equal(UmbfyLicenseState.Active, info.State);
        Assert.True(info.IsUsable);
        Assert.Equal("Pro", info.PlanName);
        Assert.Equal(dto.ManageSubscriptionUrl, info.ManageSubscriptionUrl);
        Assert.Contains("ends soon", info.Reason, StringComparison.OrdinalIgnoreCase);
        // This test set a LicenseId from the start and never checked it, which is how the mapper came
        // to drop it: the Licensing panel showed "License id —" for every portal-licensed site.
        Assert.Equal(dto.LicenseId.ToString("D"), info.LicenseId);
    }

    [Fact]
    public void FromInstallationLicense_LeavesTheIdUnsetWhenThePortalSentNone()
    {
        var dto = new UmbfyInstallationLicenseDto
        {
            LicenseId = Guid.Empty,
            PackageId = "UMBFY.Umbraco.EnvironmentManager",
            ProductName = "Environment Manager",
            Status = "Active",
            HumanStatus = "Active",
        };

        UmbfyLicenseInfo info = UmbfyLicenseMapper.FromInstallationLicense(dto, Now);

        // An all-zero Guid is not an identifier worth quoting in a support ticket, so the panel should
        // keep showing a dash rather than 00000000-0000-0000-0000-000000000000.
        Assert.Null(info.LicenseId);
    }

    [Fact]
    public void FromInstallationLicense_CarriesThePlansCapabilities()
    {
        UmbfyInstallationLicenseDto Dto(IReadOnlyList<string>? capabilities) => new()
        {
            PackageId = "UMBFY.Umbraco.StarterKit",
            ProductName = "Starter Kit",
            PlanName = "Business",
            Status = "Active",
            HumanStatus = "Active",
            ValidToUtc = Now.AddDays(30),
            Capabilities = capabilities,
        };

        Assert.Equal(["umbfy.component.team", "umbfy.module.blog"],
            UmbfyLicenseMapper.FromInstallationLicense(Dto([" umbfy.component.team ", "", "umbfy.module.blog"]), Now).Capabilities);
        Assert.Null(UmbfyLicenseMapper.FromInstallationLicense(Dto(null), Now).Capabilities);
    }
}
