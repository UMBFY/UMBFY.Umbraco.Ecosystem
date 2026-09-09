using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.ContentGuard.Api.Models;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Policy;
using UMBFY.Umbraco.ContentGuard.SafeDelete;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentGuard.Api;

[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-guard/safe-delete")]
[ApiExplorerSettings(GroupName = "UMBFY Content Guard")]
public sealed class SafeDeleteController : ManagementApiControllerBase
{
    private readonly ISafeDeleteService _safeDelete;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly ILogger<SafeDeleteController> _logger;

    public SafeDeleteController(
        ISafeDeleteService safeDelete,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        ILogger<SafeDeleteController> logger)
    {
        _safeDelete = safeDelete;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _logger = logger;
    }

    [HttpPost("evaluate")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SafeDeleteBulkResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Evaluate(
        [FromBody] SafeDeleteEvaluateRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Targets is null || request.Targets.Count == 0)
            return BadRequest();

        if (request.Targets.Count > 100)
            return BadRequest();

        var user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        if (user is null)
            return Unauthorized();

        var parsed = new List<(Guid, DependencyTargetKind)>(request.Targets.Count);
        foreach (var target in request.Targets)
        {
            if (target.TargetKey == Guid.Empty)
                return BadRequest();
            if (!TryParseTargetKind(target.TargetKind, out var kind))
                return BadRequest();
            parsed.Add((target.TargetKey, kind));
        }

        try
        {
            var result = await _safeDelete.EvaluateManyAsync(parsed, user, cancellationToken).ConfigureAwait(false);
            return Ok(Map(result));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Content Guard Safe Delete evaluate failed");
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    [HttpPost("confirm")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SafeDeleteConfirmResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Confirm(
        [FromBody] SafeDeleteConfirmRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.TargetKey == Guid.Empty || string.IsNullOrWhiteSpace(request.Fingerprint))
            return BadRequest();
        if (!TryParseTargetKind(request.TargetKind, out var kind))
            return BadRequest();

        var user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        if (user is null)
            return Unauthorized();

        try
        {
            var ok = await _safeDelete
                .TryConfirmAsync(request.TargetKey, kind, request.Fingerprint, user, cancellationToken)
                .ConfigureAwait(false);

            if (!ok)
            {
                return Conflict(new SafeDeleteConfirmResponseModel
                {
                    Confirmed = false,
                    Fingerprint = request.Fingerprint,
                });
            }

            return Ok(new SafeDeleteConfirmResponseModel
            {
                Confirmed = true,
                Fingerprint = request.Fingerprint,
            });
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Content Guard Safe Delete confirm failed");
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    private static bool TryParseTargetKind(string? value, out DependencyTargetKind kind)
    {
        kind = DependencyTargetKind.Content;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        if (value.Equals("content", StringComparison.OrdinalIgnoreCase))
        {
            kind = DependencyTargetKind.Content;
            return true;
        }

        if (value.Equals("media", StringComparison.OrdinalIgnoreCase))
        {
            kind = DependencyTargetKind.Media;
            return true;
        }

        return false;
    }

    private static SafeDeleteBulkResponseModel Map(SafeDeleteBulkResult result) =>
        new()
        {
            Targets = result.Targets.Select(MapTarget).ToList(),
            AnyBlocked = result.AnyMustBlock,
            AnyRequiresConfirmation = result.AnyRequiresConfirmation,
            AllSafeOrWarning = result.AllAllowWithoutConfirmation,
        };

    private static SafeDeleteTargetResponseModel MapTarget(SafeDeleteTargetResult target) =>
        new()
        {
            TargetKey = target.TargetKey,
            TargetKind = WhereUsedItemResponseModel.FormatTargetKind(target.TargetKind),
            Decision = FormatDecision(target.Decision),
            Reason = target.Reason.ToString(),
            Fingerprint = target.Fingerprint,
            TargetDisplayName = target.TargetDisplayName,
            VisibleDependencyTotal = target.VisibleDependencyTotal,
            HasRestrictedDependencies = target.HasRestrictedDependencies,
            // Never include TotalDependencyCount — prevents hidden-count disclosure.
            VisibleItems = target.VisibleItems.Select(WhereUsedItemResponseModel.From).ToList(),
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
