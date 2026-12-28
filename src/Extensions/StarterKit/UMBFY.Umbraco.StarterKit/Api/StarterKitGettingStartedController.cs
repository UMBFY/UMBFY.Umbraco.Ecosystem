using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Onboarding;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Web.Common.Authorization;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.Api;

/// <summary>
/// SK v1 (#267) Getting Started: the setup checklist of each website the current user can see. Read-only; the
/// steps open the existing editors (Starter Sites, Site Settings, menus, Home), so permissions are Umbraco's own.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/starter-kit/getting-started")]
[ApiExplorerSettings(GroupName = "UMBFY Starter Kit")]
[Authorize(Policy = AuthorizationPolicies.SectionAccessContent)]
public sealed class StarterKitGettingStartedController : ManagementApiControllerBase
{
    private readonly IWebsiteSetupStatusService _status;
    private readonly IBackOfficeSecurityAccessor _security;
    private readonly IEntityService _entities;
    private readonly AppCaches _appCaches;

    public StarterKitGettingStartedController(
        IWebsiteSetupStatusService status,
        IBackOfficeSecurityAccessor security,
        IEntityService entities,
        AppCaches appCaches)
    {
        _status = status;
        _security = security;
        _entities = entities;
        _appCaches = appCaches;
    }

    [HttpGet("")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(GettingStartedResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        IUser? user = _security.BackOfficeSecurity?.CurrentUser;
        bool isAdmin = user?.IsAdmin() ?? false;
        int[]? startNodes = isAdmin || user is null ? null : user.CalculateContentStartNodeIds(_entities, _appCaches);
        IReadOnlyList<WebsiteSetup> sites = await _status
            .GetAsync(home => WebsiteSetupAccess.CanSee(isAdmin, startNodes, home), cancellationToken)
            .ConfigureAwait(false);

        return Ok(new GettingStartedResponse
        {
            CanCreateSites = isAdmin,
            Websites = sites.Select(Map).ToArray(),
            CreateWebsite = sites.Count == 0 ? MapStep(WebsiteSetupGuide.CreateWebsite(isAdmin)) : null,
        });
    }

    private static GettingStartedWebsite Map(WebsiteSetup site) => new()
    {
        HomeKey = site.HomeKey,
        Name = site.Name,
        Completed = site.Completed,
        Required = site.Required,
        IsComplete = site.IsComplete,
        Steps = site.Steps.Select(MapStep).ToArray(),
    };

    private static GettingStartedStep MapStep(WebsiteSetupStep step) => new()
    {
        Id = step.Id,
        Title = step.Title,
        Description = step.Description,
        Done = step.Done,
        Optional = step.Optional,
        Hint = step.Hint,
        ActionLabel = step.ActionLabel,
        Target = step.Target == WebsiteSetupTarget.StarterSites ? "starter-sites" : "document",
        TargetKey = step.TargetKey,
    };
}

public sealed class GettingStartedResponse
{
    /// <summary>Whether the user may create and clone websites (administrators).</summary>
    public required bool CanCreateSites { get; init; }

    public required GettingStartedWebsite[] Websites { get; init; }

    /// <summary>The first step when there is no website yet (null otherwise).</summary>
    public GettingStartedStep? CreateWebsite { get; init; }
}

public sealed class GettingStartedWebsite
{
    public required Guid HomeKey { get; init; }

    public required string Name { get; init; }

    public required int Completed { get; init; }

    public required int Required { get; init; }

    public required bool IsComplete { get; init; }

    public required GettingStartedStep[] Steps { get; init; }
}

public sealed class GettingStartedStep
{
    public required string Id { get; init; }

    public required string Title { get; init; }

    public required string Description { get; init; }

    public required bool Done { get; init; }

    public required bool Optional { get; init; }

    public string? Hint { get; init; }

    public required string ActionLabel { get; init; }

    /// <summary><c>starter-sites</c> (the Starter Sites dashboard) or <c>document</c> (<see cref="TargetKey"/>).</summary>
    public required string Target { get; init; }

    public Guid? TargetKey { get; init; }
}
