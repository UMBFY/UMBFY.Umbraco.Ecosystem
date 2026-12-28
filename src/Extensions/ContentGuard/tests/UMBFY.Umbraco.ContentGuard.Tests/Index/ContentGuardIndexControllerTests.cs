using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentGuard.Api;
using UMBFY.Umbraco.ContentGuard.Api.Models;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Licensing;
using UMBFY.Umbraco.ContentGuard.Tests.WhereUsed;
using UMBFY.Umbraco.Shared.Licensing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Index;

public sealed class ContentGuardIndexControllerTests
{
    [Fact]
    public async Task GetStatus_MissingUser_Unauthorized()
    {
        var controller = Create(user: null, admin: false);
        Assert.IsType<UnauthorizedResult>(await controller.GetStatus());
    }

    [Fact]
    public async Task Rebuild_NonAdmin_Forbidden()
    {
        var controller = Create(user: FakeUser.Instance, admin: false);
        Assert.IsType<ForbidResult>(await controller.Rebuild());
    }

    [Fact]
    public async Task Rebuild_Admin_Accepted()
    {
        var rebuild = new FakeRebuild
        {
            Status = new ContentGuardIndexRebuildStatus
            {
                Acceptance = ContentGuardIndexRebuildAcceptance.Accepted,
                IsRebuilding = true,
                IsHealthy = false,
                EdgeCount = 0,
                SourceCount = 0,
                SchemaVersion = ContentGuardIndexConstants.SchemaVersion,
            },
        };
        var controller = Create(user: FakeUser.Instance, admin: true, rebuild: rebuild);
        var result = await controller.Rebuild();
        var accepted = Assert.IsType<AcceptedResult>(result);
        var payload = Assert.IsType<ContentGuardIndexRebuildResponseModel>(accepted.Value);
        Assert.Equal("accepted", payload.Acceptance);
        Assert.True(payload.Index.IsRebuilding);
        Assert.True(payload.Index.CanRebuild);
        Assert.Equal(1, rebuild.RequestCount);
    }

    [Fact]
    public async Task Rebuild_WithoutLicence_IsAllowed_BecauseTheIndexPowersFreeWhereUsed()
    {
        var rebuild = new FakeRebuild
        {
            Status = new ContentGuardIndexRebuildStatus
            {
                Acceptance = ContentGuardIndexRebuildAcceptance.Accepted,
                IsRebuilding = false,
                IsHealthy = true,
                EdgeCount = 0,
                SourceCount = 0,
                SchemaVersion = ContentGuardIndexConstants.SchemaVersion,
            },
        };
        var controller = Create(
            user: FakeUser.Instance,
            admin: true,
            rebuild: rebuild,
            license: UmbfyLicenseInfo.Unlicensed(ContentGuardConstants.PackageId));
        var result = await controller.Rebuild();

        // Where Used is a free capability and it cannot work without the dependency
        // index, so rebuilding is never gated on a licence. It stays restricted to
        // administrators, which is asserted separately.
        Assert.IsNotType<ObjectResult>(result);
        Assert.Equal(1, rebuild.RequestCount);
    }

    [Fact]
    public async Task Rebuild_AlreadyRunning_ReturnsAcceptedPayload()
    {
        var rebuild = new FakeRebuild
        {
            Status = new ContentGuardIndexRebuildStatus
            {
                Acceptance = ContentGuardIndexRebuildAcceptance.AlreadyRunning,
                IsRebuilding = true,
                IsHealthy = false,
                EdgeCount = 2,
                SourceCount = 1,
                SchemaVersion = ContentGuardIndexConstants.SchemaVersion,
            },
        };
        var controller = Create(user: FakeUser.Instance, admin: true, rebuild: rebuild);
        var result = await controller.Rebuild();
        var accepted = Assert.IsType<AcceptedResult>(result);
        var payload = Assert.IsType<ContentGuardIndexRebuildResponseModel>(accepted.Value);
        Assert.Equal("alreadyRunning", payload.Acceptance);
    }

    [Fact]
    public async Task GetStatus_MapsSafeFields()
    {
        var rebuild = new FakeRebuild
        {
            Status = new ContentGuardIndexRebuildStatus
            {
                Acceptance = ContentGuardIndexRebuildAcceptance.AlreadyRunning,
                IsRebuilding = false,
                IsHealthy = false,
                EdgeCount = 4,
                SourceCount = 2,
                LastErrorSummary = "Rebuild was interrupted. Retry to recover.",
                SchemaVersion = ContentGuardIndexConstants.SchemaVersion,
            },
        };
        var controller = Create(user: FakeUser.Instance, admin: true, rebuild: rebuild);
        var result = await controller.GetStatus();
        var ok = Assert.IsType<OkObjectResult>(result);
        var payload = Assert.IsType<ContentGuardIndexStatusResponseModel>(ok.Value);
        Assert.Equal("failed", payload.Status);
        Assert.True(payload.RebuildRequired);
        Assert.Equal(4, payload.EdgeCount);
        Assert.Equal("Rebuild was interrupted. Retry to recover.", payload.LastErrorSummary);
        Assert.DoesNotContain("Exception", payload.LastErrorSummary);
        Assert.NotNull(payload.License);
        Assert.True(payload.License!.IsUsable);
    }

    [Fact]
    public async Task GetStatus_UnusableLicense_DisablesRebuildFlag()
    {
        var controller = Create(
            user: FakeUser.Instance,
            admin: true,
            license: UmbfyLicenseInfo.Unlicensed(ContentGuardConstants.PackageId));
        var result = await controller.GetStatus();
        var ok = Assert.IsType<OkObjectResult>(result);
        var payload = Assert.IsType<ContentGuardIndexStatusResponseModel>(ok.Value);
        Assert.False(payload.CanRebuild);
        Assert.False(payload.License!.IsUsable);
    }

    private static ContentGuardIndexController Create(
        IUser? user,
        bool admin,
        FakeRebuild? rebuild = null,
        UmbfyLicenseInfo? license = null)
    {
        rebuild ??= new FakeRebuild
        {
            Status = new ContentGuardIndexRebuildStatus
            {
                Acceptance = ContentGuardIndexRebuildAcceptance.AlreadyRunning,
                IsRebuilding = false,
                IsHealthy = true,
                EdgeCount = 0,
                SourceCount = 0,
                SchemaVersion = ContentGuardIndexConstants.SchemaVersion,
            },
        };
        return new ContentGuardIndexController(
            rebuild,
            new FakeAdminAccess(admin),
            new FakeLicenseGate(license ?? new UmbfyLicenseInfo
            {
                PackageId = ContentGuardConstants.PackageId,
                State = UmbfyLicenseState.Active,
                IsUsable = true,
                Reason = "test",
            }),
            new FakeBackOfficeSecurityAccessor(user),
            NullLogger<ContentGuardIndexController>.Instance);
    }

    private sealed class FakeLicenseGate(UmbfyLicenseInfo info) : IContentGuardLicenseGate
    {
        public Task<UmbfyLicenseInfo> EvaluateAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(info);
    }

    private sealed class FakeRebuild : IContentGuardIndexRebuildCoordinator
    {
        public required ContentGuardIndexRebuildStatus Status { get; set; }
        public int RequestCount { get; private set; }

        public Task<ContentGuardIndexRebuildStatus> GetStatusAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Status);

        public Task<ContentGuardIndexRebuildStatus> RequestRebuildAsync(CancellationToken cancellationToken = default)
        {
            RequestCount++;
            return Task.FromResult(Status);
        }
    }

    private sealed class FakeAdminAccess(bool allow) : IContentGuardIndexAdminAccess
    {
        public bool CanRebuildIndex(IUser user) => allow;
    }

    private sealed class FakeBackOfficeSecurityAccessor : IBackOfficeSecurityAccessor
    {
        public FakeBackOfficeSecurityAccessor(IUser? user) =>
            BackOfficeSecurity = new FakeBackOfficeSecurity(user);

        public IBackOfficeSecurity? BackOfficeSecurity { get; }
    }

    private sealed class FakeBackOfficeSecurity : IBackOfficeSecurity
    {
        private readonly IUser? _user;

        public FakeBackOfficeSecurity(IUser? user) => _user = user;

        public IUser? CurrentUser => _user;
        public bool IsAuthenticated() => _user is not null;
        public bool UserHasSectionAccess(string section, IUser userObject) => true;
    }
}
