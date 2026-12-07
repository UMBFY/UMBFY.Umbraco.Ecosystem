using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentGuard.Api;
using UMBFY.Umbraco.ContentGuard.Api.Models;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Impact;
using UMBFY.Umbraco.ContentGuard.Tests.WhereUsed;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Xunit;
using UMBFY.Umbraco.ContentGuard.Licensing;
using UMBFY.Umbraco.Shared.Licensing;

namespace UMBFY.Umbraco.ContentGuard.Tests.Impact;

public sealed class DependencyImpactControllerTests
{
    private static readonly Guid Root = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    public async Task EmptyRootKey_ReturnsBadRequest()
    {
        var controller = CreateController(new RecordingImpact());
        var result = await controller.Get(Guid.Empty);
        Assert.IsType<BadRequestResult>(result);
    }

    [Fact]
    public async Task InvalidRootKind_ReturnsBadRequest()
    {
        var controller = CreateController(new RecordingImpact());
        var result = await controller.Get(Root, rootKind: "widget");
        Assert.IsType<BadRequestResult>(result);
    }

    [Fact]
    public async Task InvalidDepth_ReturnsBadRequest()
    {
        var controller = CreateController(new RecordingImpact());
        Assert.IsType<BadRequestResult>(await controller.Get(Root, depth: 0));
        Assert.IsType<BadRequestResult>(await controller.Get(Root, depth: 3));
    }

    [Fact]
    public async Task TakeAboveMax_ReturnsBadRequest()
    {
        var controller = CreateController(new RecordingImpact());
        var result = await controller.Get(Root, take: 101);
        Assert.IsType<BadRequestResult>(result);
    }

    [Fact]
    public async Task MissingUser_ReturnsUnauthorized()
    {
        var controller = CreateController(new RecordingImpact(), user: null, useDefaultUser: false);
        var result = await controller.Get(Root);
        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public async Task RootNotFound_ReturnsNotFound()
    {
        var service = new RecordingImpact
        {
            Result = new DependencyImpactResult
            {
                Status = ImpactQueryStatus.RootNotFound,
                IndexStatus = ImpactIndexStatus.Healthy,
                Risk = ImpactRiskLevel.Indeterminate,
                RiskReason = ImpactRiskReason.IndeterminateIndex,
                Summary = EmptySummary(),
                Items = [],
                VisibleTotal = 0,
                Skip = 0,
                Take = 25,
                RequestedDepth = 1,
                IsTruncated = false,
            },
        };
        var controller = CreateController(service);
        var result = await controller.Get(Root);
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Success_MapsDto_AndOmitsRestrictedIdentity()
    {
        var service = new RecordingImpact
        {
            Result = new DependencyImpactResult
            {
                Status = ImpactQueryStatus.Success,
                IndexStatus = ImpactIndexStatus.Healthy,
                Risk = ImpactRiskLevel.Medium,
                RiskReason = ImpactRiskReason.MediumReferencedByContent,
                RootKey = Root,
                RootKind = DependencyTargetKind.Content,
                RootName = "Home",
                RootState = WhereUsedSourceState.Published,
                Summary = new DependencyImpactSummary
                {
                    DirectInboundCount = 1,
                    DirectOutboundCount = 0,
                    UnhealthyRelationshipCount = 0,
                    ContentRelationshipCount = 1,
                    MediaRelationshipCount = 0,
                    CulturesAffected = ["en-US"],
                    HighestVisibleRisk = ImpactRiskLevel.Medium,
                    RiskReason = ImpactRiskReason.MediumReferencedByContent,
                    HasRestrictedImpact = true,
                    IsTruncated = false,
                },
                Items =
                [
                    new DependencyImpactRelationship
                    {
                        Direction = ImpactDirection.Outbound,
                        SourceKey = Root,
                        TargetKey = null,
                        SourceKind = WhereUsedSourceKind.Content,
                        TargetKind = WhereUsedSourceKind.Content,
                        SourceName = "Home",
                        TargetName = null,
                        SourceState = WhereUsedSourceState.Published,
                        TargetState = null,
                        DependencyType = DependencyType.ContentReference,
                        PropertyAlias = string.Empty,
                        PropertyName = null,
                        DependencyPath = string.Empty,
                        DependencyPathDisplay = string.Empty,
                        Culture = "en-US",
                        Segment = null,
                        EffectiveCulture = null,
                        FindingCodes = [],
                        Health = ImpactRelationshipHealth.Healthy,
                        CanNavigateSource = true,
                        CanNavigateTarget = false,
                        Depth = 1,
                        IsRestricted = true,
                        EdgeKey = "restricted-edge",
                    },
                ],
                VisibleTotal = 1,
                Skip = 0,
                Take = 25,
                RequestedDepth = 1,
                IsTruncated = false,
            },
        };

        var controller = CreateController(service);
        var result = await controller.Get(
            Root,
            rootKind: "content",
            direction: "outbound",
            depth: 1,
            culture: "en-US",
            dependencyType: "ContentReference",
            health: "Healthy");

        var ok = Assert.IsType<OkObjectResult>(result);
        var payload = Assert.IsType<DependencyImpactResponseModel>(ok.Value);
        Assert.Equal("success", payload.Status);
        Assert.Equal("medium", payload.Risk);
        Assert.True(payload.Summary.HasRestrictedImpact);
        var item = Assert.Single(payload.Items);
        Assert.Null(item.TargetKey);
        Assert.Null(item.TargetName);
        Assert.True(item.IsRestricted);
        Assert.False(item.CanNavigateTarget);

        Assert.NotNull(service.LastOptions);
        Assert.Equal(ImpactDirection.Outbound, service.LastOptions.Direction);
        Assert.Equal("en-US", service.LastOptions.Culture);
        Assert.Equal(DependencyType.ContentReference, service.LastOptions.DependencyType);
        Assert.Equal(ImpactRelationshipHealth.Healthy, service.LastOptions.Health);
    }

    [Fact]
    public void ResponseModel_HasNoHiddenTotalProperty()
    {
        var names = typeof(DependencyImpactResponseModel).GetProperties().Select(p => p.Name).ToHashSet();
        Assert.Contains(nameof(DependencyImpactResponseModel.VisibleTotal), names);
        Assert.DoesNotContain("HiddenTotal", names);
        Assert.DoesNotContain("AllSiteTotal", names);
        Assert.DoesNotContain("RestrictedCount", names);
    }

    [Fact]
    public async Task CancellationToken_IsForwarded()
    {
        var service = new RecordingImpact();
        var controller = CreateController(service);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            controller.Get(Root, cancellationToken: cts.Token));
    }

    private static DependencyImpactController CreateController(
        IDependencyImpactService service,
        IUser? user = default,
        bool useDefaultUser = true)
    {
        var effectiveUser = useDefaultUser ? user ?? FakeUser.Instance : user;
        return new DependencyImpactController(
            service,
            LicensedEntitlements(),
            new FakeBackOfficeSecurityAccessor(effectiveUser),
            NullLogger<DependencyImpactController>.Instance);
    }


    /// <summary>A Professional licence, so these tests exercise Impact, not licensing.</summary>
    private static ContentGuardEntitlements LicensedEntitlements() =>
        new(new ProfessionalGate(), NullLogger<ContentGuardEntitlements>.Instance);

    private sealed class ProfessionalGate : IContentGuardLicenseGate
    {
        public Task<UmbfyLicenseInfo> EvaluateAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new UmbfyLicenseInfo
            {
                PackageId = ContentGuardConstants.PackageId,
                State = UmbfyLicenseState.Active,
                IsUsable = true,
                Edition = ContentGuardEntitlementPolicy.EditionProfessional,
                PlanName = ContentGuardEntitlementPolicy.EditionProfessional,
            });
    }

    private static DependencyImpactSummary EmptySummary() =>
        new()
        {
            DirectInboundCount = 0,
            DirectOutboundCount = 0,
            UnhealthyRelationshipCount = 0,
            ContentRelationshipCount = 0,
            MediaRelationshipCount = 0,
            CulturesAffected = [],
            HighestVisibleRisk = ImpactRiskLevel.Indeterminate,
            RiskReason = ImpactRiskReason.IndeterminateIndex,
            HasRestrictedImpact = false,
            IsTruncated = false,
        };

    private sealed class RecordingImpact : IDependencyImpactService
    {
        public DependencyImpactResult Result { get; set; } = new()
        {
            Status = ImpactQueryStatus.Success,
            IndexStatus = ImpactIndexStatus.Healthy,
            Risk = ImpactRiskLevel.Low,
            RiskReason = ImpactRiskReason.LowNoSignificantInbound,
            Summary = new DependencyImpactSummary
            {
                DirectInboundCount = 0,
                DirectOutboundCount = 0,
                UnhealthyRelationshipCount = 0,
                ContentRelationshipCount = 0,
                MediaRelationshipCount = 0,
                CulturesAffected = [],
                HighestVisibleRisk = ImpactRiskLevel.Low,
                RiskReason = ImpactRiskReason.LowNoSignificantInbound,
                HasRestrictedImpact = false,
                IsTruncated = false,
            },
            Items = [],
            VisibleTotal = 0,
            Skip = 0,
            Take = 25,
            RequestedDepth = 1,
            IsTruncated = false,
        };

        public DependencyImpactQueryOptions? LastOptions { get; private set; }

        public Task<DependencyImpactResult> QueryAsync(
            DependencyImpactQueryOptions options,
            IUser user,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastOptions = options;
            return Task.FromResult(new DependencyImpactResult
            {
                Status = Result.Status,
                IndexStatus = Result.IndexStatus,
                Risk = Result.Risk,
                RiskReason = Result.RiskReason,
                RootKey = Result.RootKey,
                RootKind = Result.RootKind,
                RootName = Result.RootName,
                RootState = Result.RootState,
                Summary = Result.Summary,
                Items = Result.Items,
                VisibleTotal = Result.VisibleTotal,
                Skip = options.Skip,
                Take = options.Take,
                RequestedDepth = options.Depth,
                IsTruncated = Result.IsTruncated,
            });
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
