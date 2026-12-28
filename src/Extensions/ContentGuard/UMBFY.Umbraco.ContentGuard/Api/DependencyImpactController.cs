using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.ContentGuard.Api.Models;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Findings;
using UMBFY.Umbraco.ContentGuard.Impact;
using UMBFY.Umbraco.ContentGuard.Licensing;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentGuard.Api;

[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-guard/impact")]
[ApiExplorerSettings(GroupName = "UMBFY Content Guard")]
public sealed class DependencyImpactController : ManagementApiControllerBase
{
    private readonly IDependencyImpactService _impact;
    private readonly IContentGuardEntitlements _entitlements;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly ILogger<DependencyImpactController> _logger;

    public DependencyImpactController(
        IDependencyImpactService impact,
        IContentGuardEntitlements entitlements,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        ILogger<DependencyImpactController> logger)
    {
        _impact = impact;
        _entitlements = entitlements;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _logger = logger;
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DependencyImpactResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(
        [FromQuery] Guid rootKey,
        [FromQuery] string rootKind = "content",
        [FromQuery] string direction = "both",
        [FromQuery] int depth = DependencyImpactLimits.DefaultDepth,
        [FromQuery] int skip = 0,
        [FromQuery] int take = DependencyImpactLimits.DefaultTake,
        [FromQuery] string? culture = null,
        [FromQuery] string? dependencyType = null,
        [FromQuery] string? health = null,
        [FromQuery] string? findingCode = null,
        CancellationToken cancellationToken = default)
    {
        if (rootKey == Guid.Empty)
            return BadRequest();
        if (skip < 0 || take < 1 || take > DependencyImpactLimits.MaxTake)
            return BadRequest();
        if (depth < 1 || depth > DependencyImpactLimits.MaxDepth)
            return BadRequest();

        if (!TryParseKind(rootKind, out var kind))
            return BadRequest();
        if (!TryParseDirection(direction, out var dir))
            return BadRequest();
        if (!TryParseOptionalEnum(dependencyType, out DependencyType? depType))
            return BadRequest();
        if (!TryParseOptionalEnum(health, out ImpactRelationshipHealth? healthFilter))
            return BadRequest();
        if (!TryParseOptionalEnum(findingCode, out ContentGuardFindingCode? code))
            return BadRequest();

        var user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        if (user is null)
            return Unauthorized();

        try
        {
            // Impact analysis is a paid capability.
            ContentGuardEntitlement entitlement = await _entitlements
                .EvaluateAsync(ContentGuardCapabilities.Impact, cancellationToken)
                .ConfigureAwait(false);
            IActionResult? denied = ContentGuardLicenseResponses.DeniedIfNotEntitled(entitlement);
            if (denied is not null)
                return denied;

            var options = DependencyImpactQueryOptions.Create(
                rootKey,
                kind,
                dir,
                depth,
                skip,
                take,
                culture,
                depType,
                healthFilter,
                code);
            var result = await _impact.QueryAsync(options, user, cancellationToken).ConfigureAwait(false);
            if (result.Status == ImpactQueryStatus.RootNotFound)
                return NotFound();

            return Ok(Map(result));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Content Guard Dependency Impact query failed");
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    private static DependencyImpactResponseModel Map(DependencyImpactResult result) =>
        new()
        {
            Status = FormatStatus(result.Status),
            IndexStatus = FormatIndex(result.IndexStatus),
            Risk = FormatRisk(result.Risk),
            RiskReason = FormatRiskReason(result.RiskReason),
            RootKey = result.RootKey,
            RootKind = result.RootKind == DependencyTargetKind.Media ? "media" : "content",
            RootName = result.RootName,
            RootState = result.RootState?.ToString(),
            Summary = new DependencyImpactSummaryResponseModel
            {
                DirectInboundCount = result.Summary.DirectInboundCount,
                DirectOutboundCount = result.Summary.DirectOutboundCount,
                UnhealthyRelationshipCount = result.Summary.UnhealthyRelationshipCount,
                ContentRelationshipCount = result.Summary.ContentRelationshipCount,
                MediaRelationshipCount = result.Summary.MediaRelationshipCount,
                CulturesAffected = result.Summary.CulturesAffected.ToList(),
                HighestVisibleRisk = FormatRisk(result.Summary.HighestVisibleRisk),
                RiskReason = FormatRiskReason(result.Summary.RiskReason),
                HasRestrictedImpact = result.Summary.HasRestrictedImpact,
                IsTruncated = result.Summary.IsTruncated,
            },
            Items = result.Items.Select(MapItem).ToList(),
            VisibleTotal = result.VisibleTotal,
            Skip = result.Skip,
            Take = result.Take,
            RequestedDepth = result.RequestedDepth,
            IsTruncated = result.IsTruncated,
        };

    private static DependencyImpactItemResponseModel MapItem(DependencyImpactRelationship item) =>
        new()
        {
            Direction = item.Direction == ImpactDirection.Inbound ? "inbound" : "outbound",
            SourceKey = item.SourceKey,
            TargetKey = item.TargetKey,
            SourceKind = item.SourceKind == WhereUsedSourceKind.Media ? "media" : "content",
            TargetKind = item.TargetKind == WhereUsedSourceKind.Media ? "media" : "content",
            SourceName = item.SourceName,
            TargetName = item.TargetName,
            SourceState = item.SourceState?.ToString(),
            TargetState = item.TargetState?.ToString(),
            DependencyType = item.DependencyType.ToString(),
            PropertyAlias = item.PropertyAlias,
            PropertyName = item.PropertyName,
            DependencyPath = item.DependencyPath,
            DependencyPathDisplay = item.DependencyPathDisplay,
            Culture = item.Culture,
            Segment = item.Segment,
            EffectiveCulture = item.EffectiveCulture,
            FindingCodes = item.FindingCodes.Select(c => c.ToString()).ToList(),
            Health = FormatHealth(item.Health),
            CanNavigateSource = item.CanNavigateSource,
            CanNavigateTarget = item.CanNavigateTarget,
            Depth = item.Depth,
            IsRestricted = item.IsRestricted,
            EdgeKey = item.EdgeKey,
        };

    private static string FormatStatus(ImpactQueryStatus status) =>
        status switch
        {
            ImpactQueryStatus.Success => "success",
            ImpactQueryStatus.RootNotFound => "rootNotFound",
            ImpactQueryStatus.Indeterminate => "indeterminate",
            _ => "indeterminate",
        };

    private static string FormatIndex(ImpactIndexStatus status) =>
        status switch
        {
            ImpactIndexStatus.Healthy => "healthy",
            ImpactIndexStatus.Rebuilding => "rebuilding",
            ImpactIndexStatus.Unhealthy => "unhealthy",
            ImpactIndexStatus.Unavailable => "unavailable",
            _ => "unavailable",
        };

    private static string FormatRisk(ImpactRiskLevel risk) =>
        risk switch
        {
            ImpactRiskLevel.Low => "low",
            ImpactRiskLevel.Medium => "medium",
            ImpactRiskLevel.High => "high",
            ImpactRiskLevel.Indeterminate => "indeterminate",
            _ => "indeterminate",
        };

    private static string FormatRiskReason(ImpactRiskReason reason) =>
        reason switch
        {
            ImpactRiskReason.LowNoSignificantInbound => "lowNoSignificantInbound",
            ImpactRiskReason.MediumReferencedByContent => "mediumReferencedByContent",
            ImpactRiskReason.MediumRestrictedImpact => "mediumRestrictedImpact",
            ImpactRiskReason.MediumMultipleCultures => "mediumMultipleCultures",
            ImpactRiskReason.HighReferencedByPublishedContent => "highReferencedByPublishedContent",
            ImpactRiskReason.HighUnhealthyRelationships => "highUnhealthyRelationships",
            ImpactRiskReason.HighRestrictedPublishedInbound => "highRestrictedPublishedInbound",
            ImpactRiskReason.IndeterminateIndex => "indeterminateIndex",
            ImpactRiskReason.IndeterminateTruncated => "indeterminateTruncated",
            _ => "indeterminateIndex",
        };

    private static string FormatHealth(ImpactRelationshipHealth health) =>
        health switch
        {
            ImpactRelationshipHealth.Healthy => "healthy",
            ImpactRelationshipHealth.Missing => "missing",
            ImpactRelationshipHealth.Trashed => "trashed",
            ImpactRelationshipHealth.Unpublished => "unpublished",
            ImpactRelationshipHealth.CultureInvalid => "cultureInvalid",
            ImpactRelationshipHealth.Unresolvable => "unresolvable",
            ImpactRelationshipHealth.Indeterminate => "indeterminate",
            _ => "indeterminate",
        };

    private static bool TryParseKind(string value, out DependencyTargetKind kind)
    {
        kind = DependencyTargetKind.Content;
        if (string.Equals(value, "content", StringComparison.OrdinalIgnoreCase))
        {
            kind = DependencyTargetKind.Content;
            return true;
        }

        if (string.Equals(value, "media", StringComparison.OrdinalIgnoreCase))
        {
            kind = DependencyTargetKind.Media;
            return true;
        }

        return Enum.TryParse(value, ignoreCase: true, out kind);
    }

    private static bool TryParseDirection(string value, out ImpactDirection direction)
    {
        direction = ImpactDirection.Both;
        if (string.Equals(value, "inbound", StringComparison.OrdinalIgnoreCase))
        {
            direction = ImpactDirection.Inbound;
            return true;
        }

        if (string.Equals(value, "outbound", StringComparison.OrdinalIgnoreCase))
        {
            direction = ImpactDirection.Outbound;
            return true;
        }

        if (string.Equals(value, "both", StringComparison.OrdinalIgnoreCase))
        {
            direction = ImpactDirection.Both;
            return true;
        }

        return Enum.TryParse(value, ignoreCase: true, out direction);
    }

    private static bool TryParseOptionalEnum<TEnum>(string? value, out TEnum? parsed)
        where TEnum : struct, Enum
    {
        parsed = null;
        if (string.IsNullOrWhiteSpace(value))
            return true;
        if (!Enum.TryParse<TEnum>(value, ignoreCase: true, out var result))
            return false;
        parsed = result;
        return true;
    }
}
