using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentGuard.Api;
using UMBFY.Umbraco.ContentGuard.Api.Models;
using UMBFY.Umbraco.ContentGuard.ContentHealth;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Findings;
using UMBFY.Umbraco.ContentGuard.Licensing;
using UMBFY.Umbraco.ContentGuard.Tests.WhereUsed;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using UMBFY.Umbraco.Shared.Licensing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.ContentHealth;

public sealed class ContentHealthControllerTests
{
    [Fact]
    public async Task TakeAboveMax_ReturnsBadRequest()
    {
        var controller = CreateController(new RecordingHealth());
        var result = await controller.Get(take: 101);
        Assert.IsType<BadRequestResult>(result);
    }

    [Fact]
    public async Task NegativeSkip_ReturnsBadRequest()
    {
        var controller = CreateController(new RecordingHealth());
        var result = await controller.Get(skip: -1);
        Assert.IsType<BadRequestResult>(result);
    }

    [Fact]
    public async Task InvalidFindingCode_ReturnsBadRequest()
    {
        var controller = CreateController(new RecordingHealth());
        var result = await controller.Get(findingCode: "not-a-code");
        Assert.IsType<BadRequestResult>(result);
    }

    [Fact]
    public async Task MissingUser_ReturnsUnauthorized()
    {
        var controller = CreateController(new RecordingHealth(), user: null, useDefaultUser: false);
        var result = await controller.Get();
        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public async Task Success_MapsPagingFiltersAndHidesRestrictedTargetIdentity()
    {
        var source = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var service = new RecordingHealth
        {
            Result = new ContentHealthResult
            {
                Status = ContentHealthStatus.IssuesFound,
                IndexStatus = ContentHealthIndexStatus.Healthy,
                Summary = new ContentHealthSummary
                {
                    VisibleIssueCount = 1,
                    MissingTargetCount = 0,
                    TrashedTargetCount = 0,
                    UnpublishedTargetCount = 1,
                    UnavailableMediaCount = 0,
                    UnresolvableDependencyCount = 0,
                    TargetCultureMissingCount = 0,
                    TargetCultureUnpublishedCount = 0,
                    CultureFallbackUnavailableCount = 0,
                    HasRestrictedFindings = true,
                },
                Items =
                [
                    new ContentHealthItem
                    {
                        SourceKey = source,
                        SourceKind = WhereUsedSourceKind.Content,
                        SourceName = "Home",
                        SourceContentTypeAlias = "home",
                        SourceState = WhereUsedSourceState.Published,
                        PropertyAlias = "related",
                        PropertyName = "Related",
                        DependencyPath = "related",
                        DependencyPathDisplay = "Related",
                        Culture = "en",
                        Segment = null,
                        FindingCode = ContentGuardFindingCode.UnpublishedTarget,
                        Severity = ContentGuardFindingSeverity.Error,
                        TargetKind = DependencyTargetKind.Content,
                        TargetState = WhereUsedSourceState.Draft,
                        TargetName = null,
                        TargetKey = null,
                        CanNavigateSource = true,
                        CanNavigateTarget = false,
                        HasRestrictedFinding = true,
                    },
                ],
                VisibleTotal = 1,
                Skip = 5,
                Take = 10,
            },
        };

        var controller = CreateController(service);
        var result = await controller.Get(
            skip: 5,
            take: 10,
            findingCode: "UnpublishedTarget",
            severity: "Error",
            sourceKind: "content",
            culture: "en",
            sourceState: "Published",
            targetState: "Draft");

        var ok = Assert.IsType<OkObjectResult>(result);
        var payload = Assert.IsType<ContentHealthResponseModel>(ok.Value);
        Assert.Equal("issuesFound", payload.Status);
        Assert.Equal("healthy", payload.IndexStatus);
        Assert.Equal(1, payload.VisibleTotal);
        Assert.Equal(5, payload.Skip);
        Assert.Equal(10, payload.Take);
        Assert.True(payload.Summary.HasRestrictedFindings);
        Assert.Equal(1, payload.Summary.UnpublishedTargetCount);

        var item = Assert.Single(payload.Items);
        Assert.Equal(source, item.SourceKey);
        Assert.Null(item.TargetKey);
        Assert.Null(item.TargetName);
        Assert.True(item.HasRestrictedFinding);
        Assert.False(item.CanNavigateTarget);

        Assert.NotNull(service.LastOptions);
        Assert.Equal(5, service.LastOptions.Skip);
        Assert.Equal(10, service.LastOptions.Take);
        Assert.Equal(ContentGuardFindingCode.UnpublishedTarget, service.LastOptions.FindingCode);
        Assert.Equal(ContentGuardFindingSeverity.Error, service.LastOptions.Severity);
        Assert.Equal(WhereUsedSourceKind.Content, service.LastOptions.SourceKind);
        Assert.Equal("en", service.LastOptions.Culture);
        Assert.Equal(WhereUsedSourceState.Published, service.LastOptions.SourceState);
        Assert.Equal(WhereUsedSourceState.Draft, service.LastOptions.TargetState);
    }

    [Fact]
    public void ResponseModel_HasNoHiddenTotalProperty()
    {
        var names = typeof(ContentHealthResponseModel).GetProperties().Select(p => p.Name).ToHashSet();
        Assert.Contains(nameof(ContentHealthResponseModel.VisibleTotal), names);
        Assert.DoesNotContain("Total", names);
        Assert.DoesNotContain("HiddenTotal", names);
        Assert.DoesNotContain("AllSiteTotal", names);
    }

    [Fact]
    public async Task CancellationToken_IsForwarded()
    {
        var service = new RecordingHealth();
        var controller = CreateController(service);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            controller.Get(cancellationToken: cts.Token));
    }

    private static ContentHealthController CreateController(
        IContentHealthService service,
        IUser? user = default,
        bool useDefaultUser = true)
    {
        var effectiveUser = useDefaultUser ? user ?? FakeUser.Instance : user;
        var gate = new FakeLicenseGate();
        return new ContentHealthController(
            service,
            gate,
            new ContentGuardEntitlements(gate, NullLogger<ContentGuardEntitlements>.Instance),
            new FakeBackOfficeSecurityAccessor(effectiveUser),
            NullLogger<ContentHealthController>.Instance);
    }

    private sealed class FakeLicenseGate : IContentGuardLicenseGate
    {
        public Task<UmbfyLicenseInfo> EvaluateAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new UmbfyLicenseInfo
            {
                PackageId = ContentGuardConstants.PackageId,
                State = UmbfyLicenseState.Active,
                IsUsable = true,
                // Content Health is a Professional capability; these tests are about
                // paging, filters and authorization, not about licensing.
                Edition = ContentGuardEntitlementPolicy.EditionProfessional,
                Reason = "test",
            });
    }

    private sealed class RecordingHealth : IContentHealthService
    {
        public ContentHealthResult Result { get; set; } = HealthyEmpty();
        public ContentHealthQueryOptions? LastOptions { get; private set; }

        public Task<ContentHealthResult> QueryAsync(
            ContentHealthQueryOptions options,
            IUser user,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastOptions = options;
            return Task.FromResult(new ContentHealthResult
            {
                Status = Result.Status,
                IndexStatus = Result.IndexStatus,
                LastSuccessfulIndexUtc = Result.LastSuccessfulIndexUtc,
                LastRebuildCompletedUtc = Result.LastRebuildCompletedUtc,
                EdgeCount = Result.EdgeCount,
                SourceCount = Result.SourceCount,
                LastErrorSummary = Result.LastErrorSummary,
                CanRebuildIndex = Result.CanRebuildIndex,
                RebuildRequired = Result.RebuildRequired,
                Summary = Result.Summary,
                Items = Result.Items,
                VisibleTotal = Result.VisibleTotal,
                Skip = options.Skip,
                Take = options.Take,
            });
        }

        private static ContentHealthResult HealthyEmpty() =>
            new()
            {
                Status = ContentHealthStatus.Healthy,
                IndexStatus = ContentHealthIndexStatus.Healthy,
                Summary = new ContentHealthSummary
                {
                    VisibleIssueCount = 0,
                    MissingTargetCount = 0,
                    TrashedTargetCount = 0,
                    UnpublishedTargetCount = 0,
                    UnavailableMediaCount = 0,
                    UnresolvableDependencyCount = 0,
                    TargetCultureMissingCount = 0,
                    TargetCultureUnpublishedCount = 0,
                    CultureFallbackUnavailableCount = 0,
                    HasRestrictedFindings = false,
                },
                Items = [],
                VisibleTotal = 0,
                Skip = 0,
                Take = 25,
            };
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
