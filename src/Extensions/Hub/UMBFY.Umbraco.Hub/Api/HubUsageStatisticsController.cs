using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.Hub.Configuration;
using UMBFY.Umbraco.Hub.UsageStatistics;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.Hub.Api;

/// <summary>"Share anonymous usage statistics": status and preview for Hub users; the choice is administrators' only.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/hub/usage-statistics")]
[ApiExplorerSettings(GroupName = "UMBFY Hub")]
public sealed class HubUsageStatisticsController : ManagementApiControllerBase
{
    private readonly UmbfyUsageStatisticsService _usage;
    private readonly IBackOfficeSecurityAccessor _security;

    public HubUsageStatisticsController(UmbfyUsageStatisticsService usage, IBackOfficeSecurityAccessor security)
    {
        _usage = usage;
        _security = security;
    }

    [HttpGet("")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubUsageStatisticsResponse), StatusCodes.Status200OK)]
    public IActionResult Get()
    {
        IUser? user = _security.BackOfficeSecurity?.CurrentUser;
        if (!HubAccessEvaluator.CanConfigure(user))
        {
            return Forbid();
        }

        return Ok(HubUsageStatisticsResponse.From(_usage.GetStatus(), user!.IsAdmin()));
    }

    [HttpPut("")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubUsageStatisticsResponse), StatusCodes.Status200OK)]
    public IActionResult Set([FromBody] HubUsageStatisticsRequest request)
    {
        IUser? user = _security.BackOfficeSecurity?.CurrentUser;
        if (user is null || !HubAccessEvaluator.CanConfigure(user) || !user.IsAdmin())
        {
            return Forbid();
        }

        if (!_usage.Allowed)
        {
            return BadRequest(new { errors = new[] { "Usage statistics are turned off on this site (UMBFY:Hub:UsageStatistics:Allowed)." } });
        }

        return Ok(HubUsageStatisticsResponse.From(_usage.SetEnabled(request.Enabled, DateTimeOffset.UtcNow), canChange: true));
    }
}

public sealed class HubUsageStatisticsRequest
{
    public bool Enabled { get; init; }
}

public sealed class HubUsageStatisticsResponse
{
    /// <summary>The site allows the option (<c>UMBFY:Hub:UsageStatistics:Allowed</c>, https endpoint).</summary>
    public bool Allowed { get; init; }

    /// <summary>The site is connected; its heartbeat already reports this, so the anonymous report is not sent.</summary>
    public bool Connected { get; init; }

    /// <summary>An administrator answered (yes or no); the dashboard prompt is shown only before that.</summary>
    public bool Decided { get; init; }

    public bool Enabled { get; init; }

    public bool CanChange { get; init; }

    public DateTimeOffset? LastSentUtc { get; init; }

    /// <summary>Exactly what is sent (the anonymous id is all zeros until the option is on).</summary>
    public object? Preview { get; init; }

    public static HubUsageStatisticsResponse From(UmbfyUsageStatus status, bool canChange) => new()
    {
        Allowed = status.Allowed,
        Connected = status.Connected,
        Decided = status.Decided,
        Enabled = status.Enabled,
        CanChange = canChange && status.Allowed,
        LastSentUtc = status.LastSentUtc,
        Preview = status.Preview,
    };
}
