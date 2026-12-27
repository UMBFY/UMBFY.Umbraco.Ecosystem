using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Onboarding;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

/// <summary>
/// Backoffice-owned configuration. Reads are available to any backoffice user with the section;
/// writes require an administrator because they change how this environment identifies itself.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(EnvironmentManagerConstants.ApiRoutePrefix + "/settings")]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager")]
public sealed class LocalSettingsController : ManagementApiControllerBase
{
    private readonly ILocalSettingsService _settings;
    private readonly IEnvironmentCredentialStore _credentials;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public LocalSettingsController(
        ILocalSettingsService settings,
        IEnvironmentCredentialStore credentials,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _settings = settings;
        _credentials = credentials;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(LocalSettingsResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        return Ok(await BuildResponseAsync(cancellationToken).ConfigureAwait(false));
    }

    [HttpPut]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(LocalSettingsResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Save(
        [FromBody] SaveLocalSettingsRequestModel? request,
        CancellationToken cancellationToken = default)
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        if (!user.IsAdmin())
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                new
                {
                    errorCode = "AdministratorRequired",
                    message = "Changing Environment Manager settings requires a backoffice administrator.",
                });
        }

        if (request is null)
        {
            return BadRequest(new { errorCode = "RequestMissing", message = "A settings payload is required." });
        }

        var candidate = new LocalSettings
        {
            DisplayName = request.DisplayName,
            LocalIdentity = request.LocalIdentity,
            LocalEnvironmentType = request.LocalEnvironmentType,
            NodeInstanceIdentity = request.NodeInstanceIdentity,
            AllowHttpForLocalhost = request.AllowHttpForLocalhost,
            AllowPrivateNetworkEndpoints = request.AllowPrivateNetworkEndpoints,
            ConnectionTimeoutSeconds = request.ConnectionTimeoutSeconds,
            SnapshotRetentionCount = request.SnapshotRetentionCount,
            RequireConfirmedClusterTopologyForMutation = request.RequireConfirmedClusterTopologyForMutation,
            AllowInboundDeployments = request.AllowInboundDeployments,
            RequesterCanApproveOwnPlan = request.RequesterCanApproveOwnPlan,
            DeploymentRules = request.DeploymentRules,
        };

        LocalSettingsSaveResult result = await _settings
            .SaveAsync(candidate, user.Name ?? user.Username ?? "backoffice", cancellationToken)
            .ConfigureAwait(false);

        if (!result.Succeeded)
        {
            return BadRequest(new { errorCode = result.ErrorCode, message = result.Error });
        }

        return Ok(await BuildResponseAsync(cancellationToken).ConfigureAwait(false));
    }

    private async Task<LocalSettingsResponseModel> BuildResponseAsync(CancellationToken cancellationToken)
    {
        EnvironmentManagerOptions effective = _settings.GetEffectiveOptions();
        LocalSettings stored = await _settings.GetStoredAsync(cancellationToken).ConfigureAwait(false);
        StoredCredentialMetadata? inbound = await _credentials
            .GetMetadataAsync(EnvironmentManagerConstants.LocalInboundCredentialEnvironmentId, cancellationToken)
            .ConfigureAwait(false);

        StoredCredentialMetadata? inboundRead = await _credentials
            .GetMetadataAsync(EnvironmentManagerConstants.LocalInboundReadCredentialEnvironmentId, cancellationToken)
            .ConfigureAwait(false);

        return new LocalSettingsResponseModel
        {
            DisplayName = stored.DisplayName,
            LocalIdentity = effective.LocalIdentity,
            LocalEnvironmentType = effective.LocalEnvironmentType,
            NodeInstanceIdentity = effective.NodeInstanceIdentity,
            AllowHttpForLocalhost = effective.AllowHttpForLocalhost,
            AllowPrivateNetworkEndpoints = effective.AllowPrivateNetworkEndpoints,
            ConnectionTimeoutSeconds = effective.ConnectionTimeoutSeconds,
            SnapshotRetentionCount = effective.SnapshotRetentionCount,
            RequireConfirmedClusterTopologyForMutation = effective.RequireConfirmedClusterTopologyForMutation,
            AllowInboundDeployments = effective.AllowInboundDeployments,
            RequesterCanApproveOwnPlan = effective.Approval.RequesterCanApproveOwnPlan,
            DeploymentRules = Enum.GetValues<EnvironmentType>()
                .ToDictionary(type => type.ToString(), type => effective.DeploymentRules.For(type).ToString()),
            SuggestedIdentity = _settings.SuggestLocalIdentity(),
            EnvironmentTypes = Enum.GetNames<EnvironmentType>(),
            UpdatedUtc = stored.HasAnyValue ? stored.UpdatedUtc : null,
            UpdatedBy = stored.UpdatedBy,
            HasInboundReadKey = inboundRead is { HasSecret: true },
            HasInboundKey = inbound is { HasSecret: true }
                || !string.IsNullOrWhiteSpace(effective.RemoteApiKey),
            Settings = _settings.DescribeEffectiveSettings()
                .Select(s => new EffectiveSettingResponseModel
                {
                    Key = s.Key,
                    Value = s.Value,
                    Source = s.Source.ToString(),
                    SourceLabel = s.SourceLabel,
                    IsEditable = s.IsEditable,
                })
                .ToArray(),
        };
    }

    private global::Umbraco.Cms.Core.Models.Membership.IUser? CurrentUser() =>
        _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
}
