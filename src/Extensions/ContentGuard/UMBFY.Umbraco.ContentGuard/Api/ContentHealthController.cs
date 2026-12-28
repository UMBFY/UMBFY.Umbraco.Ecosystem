using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.ContentGuard.Api.Models;
using UMBFY.Umbraco.ContentGuard.ContentHealth;
using UMBFY.Umbraco.ContentGuard.Findings;
using UMBFY.Umbraco.ContentGuard.Licensing;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using UMBFY.Umbraco.Shared.Licensing;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentGuard.Api;

[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-guard/health")]
[ApiExplorerSettings(GroupName = "UMBFY Content Guard")]
public sealed class ContentHealthController : ManagementApiControllerBase
{
    private readonly IContentHealthService _health;
    private readonly IContentGuardLicenseGate _licenseGate;
    private readonly IContentGuardEntitlements _entitlements;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly ILogger<ContentHealthController> _logger;

    public ContentHealthController(
        IContentHealthService health,
        IContentGuardLicenseGate licenseGate,
        IContentGuardEntitlements entitlements,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        ILogger<ContentHealthController> logger)
    {
        _health = health;
        _licenseGate = licenseGate;
        _entitlements = entitlements;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _logger = logger;
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ContentHealthResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(
        [FromQuery] int skip = 0,
        [FromQuery] int take = WhereUsedQueryOptions.DefaultTake,
        [FromQuery] string? findingCode = null,
        [FromQuery] string? severity = null,
        [FromQuery] string? sourceKind = null,
        [FromQuery] string? culture = null,
        [FromQuery] string? sourceState = null,
        [FromQuery] string? targetState = null,
        CancellationToken cancellationToken = default)
    {
        if (skip < 0 || take < 1 || take > WhereUsedQueryOptions.MaxTake)
            return BadRequest();

        if (!TryParseOptionalEnum(findingCode, out ContentGuardFindingCode? code))
            return BadRequest();
        if (!TryParseOptionalEnum(severity, out ContentGuardFindingSeverity? sev))
            return BadRequest();
        if (!TryParseOptionalEnum(sourceKind, out WhereUsedSourceKind? kind))
            return BadRequest();
        if (!TryParseOptionalEnum(sourceState, out WhereUsedSourceState? srcState))
            return BadRequest();
        if (!TryParseOptionalEnum(targetState, out WhereUsedSourceState? tgtState))
            return BadRequest();

        var user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        if (user is null)
            return Unauthorized();

        try
        {
            UmbfyLicenseInfo license = await ContentGuardLicenseResponses
                .EvaluateSafeAsync(_licenseGate, cancellationToken)
                .ConfigureAwait(false);

            // Content Health is a paid capability: a site-wide integrity dashboard is
            // not part of the free tier. The response tells the UI which capability
            // and edition were involved so it can offer an upgrade rather than an error.
            ContentGuardEntitlement entitlement = await _entitlements
                .EvaluateAsync(ContentGuardCapabilities.ContentHealth, cancellationToken)
                .ConfigureAwait(false);
            IActionResult? denied = ContentGuardLicenseResponses.DeniedIfNotEntitled(entitlement);
            if (denied is not null)
                return denied;

            var options = ContentHealthQueryOptions.Create(
                skip,
                take,
                code,
                sev,
                kind,
                culture,
                srcState,
                tgtState);
            var result = await _health.QueryAsync(options, user, cancellationToken).ConfigureAwait(false);
            return Ok(Map(result, license));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Content Guard Content Health query failed");
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    private static ContentHealthResponseModel Map(ContentHealthResult result, UmbfyLicenseInfo license) =>
        new()
        {
            Status = FormatStatus(result.Status),
            IndexStatus = FormatIndexStatus(result.IndexStatus),
            LastSuccessfulIndexUtc = result.LastSuccessfulIndexUtc,
            LastRebuildCompletedUtc = result.LastRebuildCompletedUtc,
            EdgeCount = result.EdgeCount,
            SourceCount = result.SourceCount,
            LastErrorSummary = result.LastErrorSummary,
            CanRebuildIndex = result.CanRebuildIndex && license.IsUsable,
            RebuildRequired = result.RebuildRequired,
            RebuildStartedUtc = result.RebuildStartedUtc,
            RebuildProcessedSources = result.RebuildProcessedSources,
            RebuildTotalSources = result.RebuildTotalSources,
            RebuildLastProgressUtc = result.RebuildLastProgressUtc,
            Summary = new ContentHealthSummaryResponseModel
            {
                VisibleIssueCount = result.Summary.VisibleIssueCount,
                MissingTargetCount = result.Summary.MissingTargetCount,
                TrashedTargetCount = result.Summary.TrashedTargetCount,
                UnpublishedTargetCount = result.Summary.UnpublishedTargetCount,
                UnavailableMediaCount = result.Summary.UnavailableMediaCount,
                UnresolvableDependencyCount = result.Summary.UnresolvableDependencyCount,
                TargetCultureMissingCount = result.Summary.TargetCultureMissingCount,
                TargetCultureUnpublishedCount = result.Summary.TargetCultureUnpublishedCount,
                CultureFallbackUnavailableCount = result.Summary.CultureFallbackUnavailableCount,
                HasRestrictedFindings = result.Summary.HasRestrictedFindings,
            },
            Items = result.Items.Select(MapItem).ToList(),
            VisibleTotal = result.VisibleTotal,
            Skip = result.Skip,
            Take = result.Take,
            License = ContentGuardLicenseResponses.Map(license),
        };

    private static ContentHealthItemResponseModel MapItem(ContentHealthItem item) =>
        new()
        {
            SourceKey = item.SourceKey,
            SourceKind = item.SourceKind == WhereUsedSourceKind.Media ? "media" : "content",
            SourceName = item.SourceName,
            SourceContentTypeAlias = item.SourceContentTypeAlias,
            SourceState = item.SourceState.ToString(),
            PropertyAlias = item.PropertyAlias,
            PropertyName = item.PropertyName,
            DependencyPath = item.DependencyPath,
            DependencyPathDisplay = item.DependencyPathDisplay,
            Culture = item.Culture,
            Segment = item.Segment,
            FindingCode = item.FindingCode.ToString(),
            Severity = item.Severity.ToString(),
            TargetKind = item.TargetKind == Dependencies.Model.DependencyTargetKind.Media ? "media" : "content",
            TargetState = item.TargetState?.ToString(),
            TargetName = item.TargetName,
            TargetKey = item.TargetKey,
            EffectiveCulture = item.EffectiveCulture,
            CanNavigateSource = item.CanNavigateSource,
            CanNavigateTarget = item.CanNavigateTarget,
            HasRestrictedFinding = item.HasRestrictedFinding,
        };

    private static string FormatStatus(ContentHealthStatus status) =>
        status switch
        {
            ContentHealthStatus.Healthy => "healthy",
            ContentHealthStatus.IssuesFound => "issuesFound",
            ContentHealthStatus.RestrictedOnly => "restrictedOnly",
            ContentHealthStatus.Indeterminate => "indeterminate",
            _ => "indeterminate",
        };

    private static string FormatIndexStatus(ContentHealthIndexStatus status) =>
        status switch
        {
            ContentHealthIndexStatus.Healthy => "healthy",
            ContentHealthIndexStatus.Rebuilding => "rebuilding",
            ContentHealthIndexStatus.Unhealthy => "unhealthy",
            ContentHealthIndexStatus.Unavailable => "unavailable",
            _ => "unavailable",
        };

    private static bool TryParseOptionalEnum<TEnum>(string? value, out TEnum? parsed)
        where TEnum : struct, Enum
    {
        parsed = null;
        if (string.IsNullOrWhiteSpace(value))
            return true;

        if (Enum.TryParse<TEnum>(value, ignoreCase: true, out var result))
        {
            parsed = result;
            return true;
        }

        // Accept camel/content kind aliases used by Where Used.
        if (typeof(TEnum) == typeof(WhereUsedSourceKind))
        {
            if (string.Equals(value, "content", StringComparison.OrdinalIgnoreCase))
            {
                parsed = (TEnum)(object)WhereUsedSourceKind.Content;
                return true;
            }

            if (string.Equals(value, "media", StringComparison.OrdinalIgnoreCase))
            {
                parsed = (TEnum)(object)WhereUsedSourceKind.Media;
                return true;
            }
        }

        return false;
    }
}
