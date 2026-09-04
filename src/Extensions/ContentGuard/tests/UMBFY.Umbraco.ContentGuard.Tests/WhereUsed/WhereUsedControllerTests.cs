using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentGuard.Api;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.WhereUsed;

public sealed class WhereUsedControllerTests
{
    [Fact]
    public async Task InvalidTargetKey_ReturnsBadRequest()
    {
        var controller = CreateController(new RecordingWhereUsed());
        var result = await controller.Get(Guid.Empty, "content");
        Assert.IsType<BadRequestResult>(result);
    }

    [Fact]
    public async Task InvalidTargetKind_ReturnsBadRequest()
    {
        var controller = CreateController(new RecordingWhereUsed());
        var result = await controller.Get(Guid.NewGuid(), "widget");
        Assert.IsType<BadRequestResult>(result);
    }

    [Fact]
    public async Task TakeAboveMax_ReturnsBadRequest()
    {
        var controller = CreateController(new RecordingWhereUsed());
        var result = await controller.Get(Guid.NewGuid(), "content", take: 101);
        Assert.IsType<BadRequestResult>(result);
    }

    [Fact]
    public async Task MissingUser_ReturnsUnauthorized()
    {
        var controller = CreateController(new RecordingWhereUsed(), user: null, useDefaultUser: false);
        var result = await controller.Get(Guid.NewGuid(), "content");
        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public async Task Success_ReturnsOkPayload()
    {
        var target = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var service = new RecordingWhereUsed
        {
            Result = new WhereUsedResult
            {
                Status = WhereUsedStatus.Success,
                TargetKey = target,
                TargetKind = DependencyTargetKind.Content,
                Items = [],
                Total = 0,
                Skip = 0,
                Take = 25,
                IndexHealthy = true,
                IndexMayBeStale = false,
            },
        };
        var controller = CreateController(service);
        var result = await controller.Get(target, "content");
        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(ok.Value);
    }

    [Fact]
    public async Task TargetNotFound_ReturnsNotFound()
    {
        var service = new RecordingWhereUsed
        {
            Result = new WhereUsedResult
            {
                Status = WhereUsedStatus.TargetNotFound,
                TargetKey = Guid.NewGuid(),
                TargetKind = DependencyTargetKind.Media,
            },
        };
        var controller = CreateController(service);
        var result = await controller.Get(Guid.NewGuid(), "media");
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task CancellationToken_IsForwarded()
    {
        var service = new RecordingWhereUsed();
        var controller = CreateController(service);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            controller.Get(Guid.NewGuid(), "content", cancellationToken: cts.Token));
    }

    private static WhereUsedController CreateController(IWhereUsedService service, IUser? user = default, bool useDefaultUser = true)
    {
        var effectiveUser = useDefaultUser ? user ?? FakeUser.Instance : user;
        return new WhereUsedController(
            service,
            new FakeBackOfficeSecurityAccessor(effectiveUser),
            NullLogger<WhereUsedController>.Instance);
    }

    private sealed class RecordingWhereUsed : IWhereUsedService
    {
        public WhereUsedResult Result { get; set; } = new()
        {
            Status = WhereUsedStatus.Success,
            TargetKind = DependencyTargetKind.Content,
        };

        public Task<WhereUsedResult> GetWhereUsedAsync(
            Guid targetKey,
            DependencyTargetKind targetKind,
            WhereUsedQueryOptions options,
            IUser user,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Result);
        }
    }

    private sealed class FakeBackOfficeSecurityAccessor(IUser? user) : IBackOfficeSecurityAccessor
    {
        public IBackOfficeSecurity? BackOfficeSecurity { get; set; } = new FakeBackOfficeSecurity(user);
    }

    private sealed class FakeBackOfficeSecurity(IUser? user) : IBackOfficeSecurity
    {
        public IUser? CurrentUser => user;
        public bool IsAuthenticated() => user is not null;
        public bool UserHasSectionAccess(string section, IUser userObject) => true;
    }
}
