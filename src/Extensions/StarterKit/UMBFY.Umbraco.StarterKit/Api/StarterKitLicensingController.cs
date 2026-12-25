using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.StarterKit.Licensing;
using UMBFY.Umbraco.StarterKit.StarterSites;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Web.Common.Authorization;

namespace UMBFY.Umbraco.StarterKit.Api;

/// <summary>
/// 0.99 licensing: this website's licences and plan (every administrator), and, on the UMBFY issuing install only,
/// plans and issuing licences.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/starter-kit/licensing")]
[ApiExplorerSettings(GroupName = "UMBFY Starter Kit")]
[Authorize(Policy = AuthorizationPolicies.RequireAdminAccess)]
public sealed class StarterKitLicensingController : ManagementApiControllerBase
{
    private readonly IUmbfyLicensing _licensing;
    private readonly IUmbfyLicenceIssuer _issuer;
    private readonly IStarterSiteCatalog _kits;
    private readonly IBackOfficeSecurityAccessor _security;
    private readonly IStarterKitAllowances _allowances;

    public StarterKitLicensingController(
        IUmbfyLicensing licensing,
        IUmbfyLicenceIssuer issuer,
        IStarterSiteCatalog kits,
        IBackOfficeSecurityAccessor security,
        IStarterKitAllowances allowances)
    {
        _allowances = allowances;
        _licensing = licensing;
        _issuer = issuer;
        _kits = kits;
        _security = security;
    }

    /// <summary>The plan this backoffice works with, every feature (on or off) and the installed licences.</summary>
    [HttpGet("")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(LicensingStatusResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Status(CancellationToken cancellationToken)
    {
        string host = Request.Host.Host;
        LimitModel[] limits = await Limits(cancellationToken).ConfigureAwait(false);
        UmbfyEntitlements entitlements = _licensing.ForBackoffice(host);
        return Ok(new LicensingStatusResponse
        {
            Host = UmbfyLicenceHosts.Normalize(host),
            Mode = entitlements.Mode.ToString(),
            Source = entitlements.Mode switch
            {
                UmbfyLicenceMode.Development => "Development",
                UmbfyLicenceMode.Free => "None",
                _ => entitlements.FromSubscription ? "Subscription" : "Key",
            },
            Plan = entitlements.Plan,
            Customer = entitlements.Customer,
            ExpiresUtc = entitlements.ExpiresUtc,
            Features = UmbfyFeatureCatalog.All.Select(f => Feature(f, entitlements.Has(f.Key))).ToArray(),
            Licences = _licensing.Licences().Select(e => new LicenceModel
            {
                Id = e.Id,
                Source = e.Source,
                Valid = e.Licence is not null,
                Error = e.Error,
                InGrace = e.InGrace,
                Customer = e.Licence?.Customer,
                Plan = e.Licence?.Plan,
                Domains = e.Licence?.Domains.ToArray() ?? [],
                NonProductionHosts = e.Licence?.NonProductionHosts.ToArray() ?? [],
                ExpiresUtc = e.Licence?.ExpiresUtc,
                FeatureCount = e.Licence?.Features.Count(f => UmbfyFeatureCatalog.Find(f) is { Core: false }) ?? 0,
                CoversThisHost = e.Licence?.Covers(host) is UmbfyHostKind.Production or UmbfyHostKind.NonProduction,
                ActivatedBy = e.ActivatedBy,
                ActivatedUtc = e.ActivatedUtc,
            }).ToArray(),
            IsIssuer = _issuer.IsConfigured,
            Subscription = _licensing.Hub is { } hub
                ? new SubscriptionModel
                {
                    Plan = hub.Plan,
                    State = hub.State.ToString(),
                    Usable = hub.Usable,
                    AllFeatures = hub.Features is null,
                    FeatureCount = hub.Features?.Count(f => UmbfyFeatureCatalog.Find(f) is { Core: false }) ?? 0,
                    ValidUntil = hub.ValidUntil,
                    Reason = hub.Reason,
                    ManageSubscriptionUrl = hub.ManageSubscriptionUrl,
                    Limits = limits,
                }
                : null,
        });
    }

    /// <summary>
    /// Reads the UMBFY portal subscription now (through the UMBFY Hub) instead of waiting for the next background
    /// refresh, then answers like <see cref="Status"/>. 404 when the Hub is not installed.
    /// </summary>
    [HttpPost("subscription/refresh")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(LicensingStatusResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RefreshSubscription(CancellationToken cancellationToken) =>
        await UmbfyHubLicenceRefresh.ReadAsync(HttpContext.RequestServices, _licensing, fromPortal: true, cancellationToken).ConfigureAwait(false)
            ? await Status(cancellationToken).ConfigureAwait(false)
            : NotFound();

    /// <summary>
    /// The plan's limits that apply here, with what this website has used when the UMBFY portal can say (it is asked
    /// only when the plan has a limit).
    /// </summary>
    private async Task<LimitModel[]> Limits(CancellationToken cancellationToken)
    {
        List<(string Key, int Limit)> limited = StarterKitAllowanceKeys.All
            .Select(key => (key, _allowances.Limit(key)))
            .Where(x => x.Item2 is not null)
            .Select(x => (x.key, x.Item2!.Value))
            .ToList();
        if (limited.Count == 0)
        {
            return [];
        }

        UmbfyPackageAllowances? counted = null;
        if (HttpContext.RequestServices.GetService<IUmbfyAllowanceClient>() is { } client)
        {
            try
            {
                counted = await client.GetAllowancesAsync(StarterKitConstants.PackageId, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                counted = null; // shown without the numbers used
            }
        }

        return limited.Select(x => counted?.Find(x.Key) is { } used
                ? new LimitModel { Key = x.Key, Name = LimitName(x.Key), Limit = used.Limit, Used = used.Used, Remaining = used.Remaining }
                : new LimitModel { Key = x.Key, Name = LimitName(x.Key), Limit = x.Limit })
            .ToArray();
    }

    private static string LimitName(string key) => key switch
    {
        StarterKitAllowanceKeys.Websites => "New websites",
        StarterKitAllowanceKeys.Pages => "New pages",
        _ => key,
    };

    /// <summary>Adds a licence key.</summary>
    [HttpPost("")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(LicenceActivationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(LicenceActivationResponse), StatusCodes.Status400BadRequest)]
    public IActionResult Activate([FromBody] LicenceActivationRequest model)
    {
        UmbfyLicenceActivation result = _licensing.Activate(model.Key ?? string.Empty, Actor());
        LicenceActivationResponse response = new() { Success = result.Success, Message = result.Message };
        return result.Success ? Ok(response) : BadRequest(response);
    }

    /// <summary>Removes a licence that was added in the backoffice (licences from configuration stay).</summary>
    [HttpDelete("{id}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult Remove(string id) => _licensing.Remove(id) ? NoContent() : NotFound();

    /// <summary>Issuing: the feature catalogue, what each starter kit uses, the plans and the licences issued.</summary>
    [HttpGet("issuer")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IssuerResponse), StatusCodes.Status200OK)]
    public IActionResult Issuer() => Ok(new IssuerResponse
    {
        Configured = _issuer.IsConfigured,
        Problem = _issuer.Problem,
        Features = UmbfyFeatureCatalog.All.Select(f => Feature(f, f.Core)).ToArray(),
        Kits = _kits.All.Select(k => new KitRequirementModel
        {
            Key = UmbfyFeatureCatalog.KitKey(k.Id),
            Name = k.Name,
            Requires = UmbfyKitRequirements.For(k).ToArray(),
        }).ToArray(),
        Plans = _issuer.IsConfigured ? _issuer.Plans().ToArray() : [],
        Issued = _issuer.IsConfigured ? _issuer.Issued().ToArray() : [],
    });

    [HttpPost("issuer/plans")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(UmbfyPlan), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(IssuerErrorResponse), StatusCodes.Status400BadRequest)]
    public IActionResult SavePlan([FromBody] PlanRequest model)
    {
        if (!_issuer.IsConfigured)
        {
            return BadRequest(new IssuerErrorResponse { Error = _issuer.Problem });
        }

        try
        {
            return Ok(_issuer.SavePlan(model.Id, model.Name ?? string.Empty, model.Description, model.Features ?? []));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new IssuerErrorResponse { Error = Message(ex) });
        }
    }

    [HttpDelete("issuer/plans/{id}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult DeletePlan(string id) => _issuer.IsConfigured && _issuer.DeletePlan(id) ? NoContent() : NotFound();

    [HttpPost("issuer/licences")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(UmbfyIssuedLicence), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(IssuerErrorResponse), StatusCodes.Status400BadRequest)]
    public IActionResult Issue([FromBody] IssueRequest model)
    {
        if (!_issuer.IsConfigured)
        {
            return BadRequest(new IssuerErrorResponse { Error = _issuer.Problem });
        }

        try
        {
            return Ok(_issuer.Issue(
                new UmbfyIssueRequest(model.PlanId ?? string.Empty, model.Customer, model.Domains ?? [], model.NonProductionHosts, model.ExpiresUtc),
                Actor()));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new IssuerErrorResponse { Error = Message(ex) });
        }
    }

    private static FeatureModel Feature(UmbfyFeature f, bool on) => new()
    {
        Key = f.Key,
        Name = f.Name,
        Group = f.Group,
        Description = f.Description,
        Core = f.Core,
        On = on,
    };

    // ArgumentException appends " (Parameter 'x')"; editors only need the sentence.
    private static string Message(ArgumentException ex) =>
        ex.ParamName is null ? ex.Message : ex.Message.Replace($" (Parameter '{ex.ParamName}')", string.Empty, StringComparison.Ordinal);

    private string Actor() => _security.BackOfficeSecurity?.CurrentUser?.Email ?? "unknown";
}

public sealed class LicensingStatusResponse
{
    public string Host { get; init; } = string.Empty;

    /// <summary>Free, Production, NonProduction, Grace or Development.</summary>
    public string Mode { get; init; } = string.Empty;

    /// <summary>Where this host's plan comes from: Key, Subscription, Development or None.</summary>
    public string Source { get; init; } = string.Empty;

    public string? Plan { get; init; }

    public string? Customer { get; init; }

    public DateTimeOffset? ExpiresUtc { get; init; }

    public FeatureModel[] Features { get; init; } = [];

    public LicenceModel[] Licences { get; init; } = [];

    public bool IsIssuer { get; init; }

    /// <summary>The installation's UMBFY portal subscription (UMBFY Hub), or null without the Hub.</summary>
    public SubscriptionModel? Subscription { get; init; }
}

public sealed class SubscriptionModel
{
    public string? Plan { get; init; }

    public string State { get; init; } = string.Empty;

    public bool Usable { get; init; }

    /// <summary>The plan does not restrict features.</summary>
    public bool AllFeatures { get; init; }

    public int FeatureCount { get; init; }

    public DateTimeOffset? ValidUntil { get; init; }

    public string? Reason { get; init; }

    public string? ManageSubscriptionUrl { get; init; }

    /// <summary>The plan's lifetime totals for this website that apply here (a free plan's limits).</summary>
    public LimitModel[] Limits { get; init; } = [];
}

public sealed class LimitModel
{
    public string Key { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public int Limit { get; init; }

    /// <summary>Null when the UMBFY portal could not be asked.</summary>
    public int? Used { get; init; }

    public int? Remaining { get; init; }
}

public sealed class FeatureModel
{
    public string Key { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string Group { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public bool Core { get; init; }

    public bool On { get; init; }
}

public sealed class LicenceModel
{
    public string Id { get; init; } = string.Empty;

    public string Source { get; init; } = string.Empty;

    public bool Valid { get; init; }

    public string? Error { get; init; }

    public bool InGrace { get; init; }

    public string? Customer { get; init; }

    public string? Plan { get; init; }

    public string[] Domains { get; init; } = [];

    public string[] NonProductionHosts { get; init; } = [];

    public DateTimeOffset? ExpiresUtc { get; init; }

    public int FeatureCount { get; init; }

    public bool CoversThisHost { get; init; }

    public string? ActivatedBy { get; init; }

    public DateTimeOffset? ActivatedUtc { get; init; }
}

public sealed class LicenceActivationRequest
{
    public string? Key { get; init; }
}

public sealed class LicenceActivationResponse
{
    public bool Success { get; init; }

    public string Message { get; init; } = string.Empty;
}

public sealed class IssuerResponse
{
    public bool Configured { get; init; }

    public string? Problem { get; init; }

    public FeatureModel[] Features { get; init; } = [];

    public KitRequirementModel[] Kits { get; init; } = [];

    public UmbfyPlan[] Plans { get; init; } = [];

    public UmbfyIssuedLicence[] Issued { get; init; } = [];
}

public sealed class KitRequirementModel
{
    public string Key { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string[] Requires { get; init; } = [];
}

public sealed class PlanRequest
{
    public string? Id { get; init; }

    public string? Name { get; init; }

    public string? Description { get; init; }

    public string[]? Features { get; init; }
}

public sealed class IssueRequest
{
    public string? PlanId { get; init; }

    public string? Customer { get; init; }

    public string[]? Domains { get; init; }

    public string[]? NonProductionHosts { get; init; }

    public DateTimeOffset ExpiresUtc { get; init; }
}

public sealed class IssuerErrorResponse
{
    public string? Error { get; init; }
}
