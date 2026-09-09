using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentGuard.Api;
using UMBFY.Umbraco.ContentGuard.Api.Models;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.PublishGuard;
using UMBFY.Umbraco.ContentGuard.SafeDelete;
using UMBFY.Umbraco.ContentGuard.Tests.WhereUsed;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Hardening;

public sealed class ApiLimitsAndAuthTests
{
    private static readonly Guid Key = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    public async Task SafeDelete_EmptyTargets_BadRequest()
    {
        var controller = CreateSafeDelete(new RecordingSafeDelete());
        var result = await controller.Evaluate(new SafeDeleteEvaluateRequest { Targets = [] });
        Assert.IsType<BadRequestResult>(result);
    }

    [Fact]
    public async Task SafeDelete_OversizeTargets_BadRequest()
    {
        var controller = CreateSafeDelete(new RecordingSafeDelete());
        var targets = Enumerable.Range(0, 101)
            .Select(_ => new SafeDeleteTargetRequest { TargetKey = Guid.NewGuid(), TargetKind = "content" })
            .ToList();
        var result = await controller.Evaluate(new SafeDeleteEvaluateRequest { Targets = targets });
        Assert.IsType<BadRequestResult>(result);
    }

    [Fact]
    public async Task SafeDelete_MissingUser_Unauthorized()
    {
        var controller = CreateSafeDelete(new RecordingSafeDelete(), user: null, useDefaultUser: false);
        var result = await controller.Evaluate(new SafeDeleteEvaluateRequest
        {
            Targets = [new SafeDeleteTargetRequest { TargetKey = Key, TargetKind = "content" }],
        });
        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public async Task PublishGuard_OversizeSources_BadRequest()
    {
        var controller = CreatePublishGuard(new RecordingPublishGuard());
        var sources = Enumerable.Range(0, 101)
            .Select(_ => new PublishGuardSourceRequest { SourceKey = Guid.NewGuid() })
            .ToList();
        var result = await controller.Evaluate(new PublishGuardEvaluateRequest { Sources = sources });
        Assert.IsType<BadRequestResult>(result);
    }

    [Fact]
    public async Task PublishGuard_OversizeCultures_BadRequest()
    {
        var controller = CreatePublishGuard(new RecordingPublishGuard());
        var cultures = Enumerable.Range(0, 51).Select(i => $"c{i}").ToList();
        var result = await controller.Evaluate(new PublishGuardEvaluateRequest
        {
            Sources = [new PublishGuardSourceRequest { SourceKey = Key, Cultures = cultures }],
        });
        Assert.IsType<BadRequestResult>(result);
    }

    [Fact]
    public async Task PublishGuard_LongCultureString_BadRequest()
    {
        var controller = CreatePublishGuard(new RecordingPublishGuard());
        var result = await controller.Evaluate(new PublishGuardEvaluateRequest
        {
            Sources =
            [
                new PublishGuardSourceRequest
                {
                    SourceKey = Key,
                    Cultures = [new string('x', 51)],
                },
            ],
        });
        Assert.IsType<BadRequestResult>(result);
    }

    [Fact]
    public async Task PublishGuard_MissingUser_Unauthorized()
    {
        var controller = CreatePublishGuard(new RecordingPublishGuard(), user: null, useDefaultUser: false);
        var result = await controller.Evaluate(new PublishGuardEvaluateRequest
        {
            Sources = [new PublishGuardSourceRequest { SourceKey = Key }],
        });
        Assert.IsType<UnauthorizedResult>(result);
    }

    private static SafeDeleteController CreateSafeDelete(
        ISafeDeleteService service,
        IUser? user = default,
        bool useDefaultUser = true)
    {
        var effective = useDefaultUser ? user ?? FakeUser.Instance : user;
        return new SafeDeleteController(
            service,
            new FakeBackOfficeSecurityAccessor(effective),
            NullLogger<SafeDeleteController>.Instance);
    }

    private static PublishGuardController CreatePublishGuard(
        IPublishGuardService service,
        IUser? user = default,
        bool useDefaultUser = true)
    {
        var effective = useDefaultUser ? user ?? FakeUser.Instance : user;
        return new PublishGuardController(
            service,
            new FakeBackOfficeSecurityAccessor(effective),
            NullLogger<PublishGuardController>.Instance);
    }

    private sealed class RecordingSafeDelete : ISafeDeleteService
    {
        public Task<SafeDeleteTargetResult> EvaluateAsync(
            Guid targetKey,
            DependencyTargetKind targetKind,
            IUser? user,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<SafeDeleteBulkResult> EvaluateManyAsync(
            IReadOnlyList<(Guid TargetKey, DependencyTargetKind TargetKind)> targets,
            IUser? user,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new SafeDeleteBulkResult { Targets = [] });

        public Task<bool> TryConfirmAsync(
            Guid targetKey,
            DependencyTargetKind targetKind,
            string fingerprint,
            IUser user,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<bool> CanProceedWithDestructionAsync(
            Guid targetKey,
            DependencyTargetKind targetKind,
            IUser? user,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class RecordingPublishGuard : IPublishGuardService
    {
        public Task<PublishGuardTargetResult> EvaluateAsync(
            Guid sourceKey,
            IReadOnlyCollection<string>? culturesInScope,
            IUser? user,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<PublishGuardBulkResult> EvaluateManyAsync(
            IReadOnlyList<(Guid SourceKey, IReadOnlyCollection<string>? Cultures)> sources,
            IUser? user,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new PublishGuardBulkResult { Targets = [] });

        public Task<bool> TryConfirmAsync(
            Guid sourceKey,
            string fingerprint,
            string context,
            IUser user,
            IReadOnlyCollection<string>? culturesInScope,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<bool> CanProceedWithPublishAsync(
            Guid sourceKey,
            IReadOnlyCollection<string>? culturesInScope,
            IUser? user,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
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
