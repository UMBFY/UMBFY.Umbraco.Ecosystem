using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.ContentGuard.Api.Models;
using UMBFY.Umbraco.ContentGuard.Policy;
using UMBFY.Umbraco.ContentGuard.PublishGuard;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentGuard.Api;

[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-guard/publish-guard")]
[ApiExplorerSettings(GroupName = "UMBFY Content Guard")]
public sealed class PublishGuardController : ManagementApiControllerBase
{
    private readonly IPublishGuardService _publishGuard;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly ILogger<PublishGuardController> _logger;

    public PublishGuardController(
        IPublishGuardService publishGuard,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        ILogger<PublishGuardController> logger)
    {
        _publishGuard = publishGuard;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _logger = logger;
    }

    [HttpPost("evaluate")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PublishGuardBulkResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Evaluate(
        [FromBody] PublishGuardEvaluateRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Sources is null || request.Sources.Count == 0 || request.Sources.Count > 100)
            return BadRequest();

        var user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        if (user is null)
            return Unauthorized();

        var parsed = new List<(Guid, IReadOnlyCollection<string>?)>(request.Sources.Count);
        foreach (var source in request.Sources)
        {
            if (source.SourceKey == Guid.Empty)
                return BadRequest();
            if (source.Cultures is { Count: > 50 })
                return BadRequest();
            if (source.Cultures is not null
                && source.Cultures.Any(c => c is not null && c.Length > 50))
            {
                return BadRequest();
            }

            parsed.Add((source.SourceKey, source.Cultures));
        }

        try
        {
            var result = await _publishGuard.EvaluateManyAsync(parsed, user, cancellationToken).ConfigureAwait(false);
            return Ok(Map(result));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Content Guard Publish Guard evaluate failed");
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    [HttpPost("confirm")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PublishGuardConfirmResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Confirm(
        [FromBody] PublishGuardConfirmRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.SourceKey == Guid.Empty || string.IsNullOrWhiteSpace(request.Fingerprint))
            return BadRequest();

        var user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        if (user is null)
            return Unauthorized();

        try
        {
            var ok = await _publishGuard
                .TryConfirmAsync(
                    request.SourceKey,
                    request.Fingerprint,
                    request.Context ?? "*",
                    user,
                    request.Cultures,
                    cancellationToken)
                .ConfigureAwait(false);

            var body = new PublishGuardConfirmResponseModel
            {
                Confirmed = ok,
                Fingerprint = request.Fingerprint,
                Context = request.Context ?? "*",
            };
            return ok ? Ok(body) : Conflict(body);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Content Guard Publish Guard confirm failed");
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    private static PublishGuardBulkResponseModel Map(PublishGuardBulkResult result) =>
        new()
        {
            Targets = result.Targets.Select(MapTarget).ToList(),
            AnyBlocked = result.AnyMustBlock,
            AnyRequiresConfirmation = result.AnyRequiresConfirmation,
            AllSafeOrWarning = result.AllAllowWithoutConfirmation,
        };

    private static PublishGuardTargetResponseModel MapTarget(PublishGuardTargetResult target) =>
        new()
        {
            SourceKey = target.SourceKey,
            Decision = FormatDecision(target.Decision),
            Reason = target.Reason.ToString(),
            Fingerprint = target.Fingerprint,
            Context = target.Context,
            VisibleFindingTotal = target.VisibleFindingTotal,
            HasRestrictedFindings = target.HasRestrictedFindings,
            VisibleFindings = target.VisibleFindings.Select(MapFinding).ToList(),
        };

    private static PublishGuardFindingResponseModel MapFinding(PublishGuardFindingView finding) =>
        new()
        {
            Code = finding.Code.ToString(),
            Severity = finding.Severity.ToString(),
            TargetKey = finding.TargetKey == Guid.Empty ? null : finding.TargetKey,
            TargetKind = finding.TargetKind,
            TargetName = finding.TargetName,
            PropertyAlias = finding.PropertyAlias,
            PropertyName = finding.PropertyName,
            DependencyPath = finding.DependencyPath,
            DependencyPathDisplay = finding.DependencyPathDisplay,
            DependencyType = finding.DependencyType,
            Culture = finding.Culture,
            Segment = finding.Segment,
            TargetState = finding.TargetState,
            EffectiveCulture = finding.EffectiveCulture,
            CanNavigate = finding.CanNavigate,
        };

    private static string FormatDecision(ContentGuardDecisionKind kind) =>
        kind switch
        {
            ContentGuardDecisionKind.Safe => "safe",
            ContentGuardDecisionKind.Warning => "warning",
            ContentGuardDecisionKind.RequiresConfirmation => "requiresConfirmation",
            ContentGuardDecisionKind.Blocked => "blocked",
            ContentGuardDecisionKind.Indeterminate => "indeterminate",
            _ => "blocked",
        };
}
