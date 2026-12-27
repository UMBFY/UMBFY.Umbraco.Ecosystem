using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Hub.Api;
using UMBFY.Umbraco.Hub.Api.Models;
using UMBFY.Umbraco.Hub.Ecosystem;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.MediaOrder;
using UMBFY.Umbraco.MediaOrder.HubRegistration;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Licensing;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Xunit;

namespace UMBFY.Umbraco.Hub.Tests;

/// <summary>
/// The endpoint behind the UMBFY header app. It loads with every backoffice session, so it must answer from the Hub's
/// caches and never call the portal itself.
/// </summary>
public sealed class HubNotificationsControllerTests
{
    private static readonly Guid InstallationKey = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task A_user_without_the_UMBFY_section_gets_401()
    {
        HubNotificationsController controller = Create(new FakeUser { AllowedSections = ["content"] });

        Assert.IsType<UnauthorizedResult>(await controller.GetNotifications(CancellationToken.None));
    }

    [Fact]
    public async Task A_breaking_update_reaches_the_header_with_its_release_notes()
    {
        var updates = new UmbfyInstallationUpdatesDto
        {
            UpdateStatusAvailable = true,
            EvaluatedUtc = DateTimeOffset.UtcNow,
            Packages =
            [
                new UmbfyPackageUpdateEvaluationDto
                {
                    PackageId = MediaOrderConstants.PackageId,
                    Status = "UpdateAvailable",
                    LatestCompatibleVersion = "3.0.0",
                    BreakingChange = true,
                    ReleaseNotesSummary = "Re-run the media index after upgrading.",
                },
            ],
        };

        HubNotificationsModel model = await GetAsync(Create(User(), updates: updates));

        HubPackageResponseModel mediaOrder = Assert.Single(model.Packages, p => p.Id == MediaOrderConstants.PackageId);
        Assert.True(mediaOrder.BreakingChange);
        Assert.Equal("3.0.0", mediaOrder.LatestCompatibleVersion);
        Assert.Equal("Re-run the media index after upgrading.", mediaOrder.ReleaseNotesSummary);
    }

    [Fact]
    public async Task Without_credentials_it_reads_no_licence_and_says_not_connected()
    {
        CountingLicenseContext licences = new(UmbfyLicenseState.Expired);

        HubNotificationsModel model = await GetAsync(Create(User(), licences: licences));

        Assert.False(model.Response.IsConnected);
        Assert.Equal(0, licences.Calls);
        Assert.All(model.Packages, p => Assert.Null(p.LicenseStatus));
    }

    [Fact]
    public async Task With_credentials_an_expired_licence_comes_from_the_cached_licence_context()
    {
        CountingLicenseContext licences = new(UmbfyLicenseState.Expired);

        HubNotificationsModel model = await GetAsync(Create(User(), licences: licences, connected: true));

        Assert.True(model.Response.IsConnected);
        Assert.True(licences.Calls > 0);
        Assert.Equal("Expired", Assert.Single(model.Packages, p => p.Id == MediaOrderConstants.PackageId).LicenseStatus);
    }

    [Fact]
    public async Task A_free_package_shows_no_licence_line()
    {
        HubNotificationsModel model = await GetAsync(
            Create(User(), licences: new CountingLicenseContext(UmbfyLicenseState.Unlicensed), connected: true));

        Assert.All(model.Packages, p => Assert.Null(p.LicenseStatus));
    }

    [Fact]
    public async Task A_failing_update_check_still_answers()
    {
        HubNotificationsModel model = await GetAsync(Create(User(), throwOnUpdates: true));

        Assert.NotEmpty(model.Packages);
        Assert.All(model.Packages, p => Assert.Equal("Unavailable", p.UpdateStatus));
    }

    [Theory]
    [InlineData(UmbfyLicenseState.Grace, "Grace period")]
    [InlineData(UmbfyLicenseState.Suspended, "Suspended")]
    [InlineData(UmbfyLicenseState.Revoked, "Revoked")]
    [InlineData(UmbfyLicenseState.Unavailable, null)]
    [InlineData(UmbfyLicenseState.Unknown, null)]
    public void Licence_states_read_as_the_dashboard_words(UmbfyLicenseState state, string? expected) =>
        Assert.Equal(expected, HubPackageResponseModel.DescribeLicence(state));

    private sealed record HubNotificationsModel(HubNotificationsResponseModel Response)
    {
        public IReadOnlyList<HubPackageResponseModel> Packages => Response.Packages;
    }

    private static async Task<HubNotificationsModel> GetAsync(HubNotificationsController controller)
    {
        IActionResult result = await controller.GetNotifications(CancellationToken.None);
        OkObjectResult ok = Assert.IsType<OkObjectResult>(result);
        return new HubNotificationsModel(Assert.IsType<HubNotificationsResponseModel>(ok.Value));
    }

    private static IUser User() => new FakeUser { AllowedSections = [HubConstants.SectionAlias] };

    private static HubNotificationsController Create(
        IUser? user,
        UmbfyInstallationUpdatesDto? updates = null,
        IUmbfyLicenseContext? licences = null,
        bool connected = false,
        bool throwOnUpdates = false)
    {
        IUmbfyPackageRegistry registry = new UmbfyPackageRegistry([new MediaOrderUmbfyPackage(), new HubUmbfyPackage()]);
        var controller = new HubNotificationsController(
            registry,
            new Accessor(user),
            new Updates(updates ?? UmbfyInstallationUpdatesDto.Unavailable(), throwOnUpdates),
            licences ?? new CountingLicenseContext(UmbfyLicenseState.Active),
            Options.Create(new UmbfyEcosystemOptions
            {
                PublicPortalBaseUrl = "https://portal.umbfy.test",
                InstallationKey = connected ? InstallationKey : null,
                Credential = connected ? "credential-for-tests" : null,
            }));
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        controller.HttpContext.Request.Host = new HostString("www.client-site.com");
        return controller;
    }

    private sealed class CountingLicenseContext(UmbfyLicenseState state) : IUmbfyLicenseContext
    {
        public int Calls { get; private set; }

        public Task<UmbfyLicenseInfo> GetAsync(string packageId, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(new UmbfyLicenseInfo { PackageId = packageId, State = state, PlanName = "Pro" });
        }
    }

    private sealed class Updates(UmbfyInstallationUpdatesDto updates, bool fail) : IUmbfyPackageUpdateService
    {
        public Task<UmbfyInstallationUpdatesDto> GetUpdatesAsync(
            bool forceRefresh = false,
            CancellationToken cancellationToken = default) =>
            fail ? throw new InvalidOperationException("portal down") : Task.FromResult(updates);
    }

    private sealed class Accessor(IUser? user) : IBackOfficeSecurityAccessor
    {
        public IBackOfficeSecurity? BackOfficeSecurity { get; set; } = new Security(user);
    }

    private sealed class Security(IUser? user) : IBackOfficeSecurity
    {
        public IUser? CurrentUser => user;

        public bool IsAuthenticated() => user is not null;

        public bool UserHasSectionAccess(string section, IUser userObject) => true;
    }
}
