using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Web.Common.Authorization;

namespace UMBFY.Umbraco.StarterKit.Api;

/// <summary>
/// Marketing (SK-09) for the backoffice: available providers, optional appsettings connections,
/// list probing with editor-supplied credentials, and recent signups.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/starter-kit/marketing")]
[ApiExplorerSettings(GroupName = "UMBFY Starter Kit")]
[Authorize(Policy = AuthorizationPolicies.SectionAccessContent)]
public sealed class StarterKitMarketingController : ManagementApiControllerBase
{
    private readonly IMarketingConnections _connections;
    private readonly INewsletterSignupStore _signups;
    private readonly IEnquiryAccess _enquiries;
    private readonly IBackOfficeSecurityAccessor _security;
    private readonly ILogger<StarterKitMarketingController> _logger;

    public StarterKitMarketingController(
        IMarketingConnections connections,
        INewsletterSignupStore signups,
        IEnquiryAccess enquiries,
        IBackOfficeSecurityAccessor security,
        ILogger<StarterKitMarketingController> logger)
    {
        _connections = connections;
        _signups = signups;
        _enquiries = enquiries;
        _security = security;
        _logger = logger;
    }

    /// <summary>All shipped providers editors can configure in Website Settings (no API keys).</summary>
    [HttpGet("providers")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<MarketingProviderInfo>), StatusCodes.Status200OK)]
    public IActionResult Providers()
    {
        Dictionary<string, INewsletterProvider> live = _connections.Providers.ToDictionary(p => p.Id, StringComparer.OrdinalIgnoreCase);
        return Ok(MarketingProviderCatalog.All.Select(d =>
        {
            live.TryGetValue(d.Id, out INewsletterProvider? provider);
            string doi = provider is null
                ? "none"
                : DoubleOptInId(provider.DoubleOptIn(new MarketingConnectionOptions { Provider = d.Id, ApiKey = "x", Url = "https://example.com", PortalId = "1" }));
            return new MarketingProviderInfo(d.Id, d.Name, d.ListLabel, d.Accent, d.Help, doi, d.Fields);
        }).ToArray());
    }

    /// <summary>Optional named connections from appsettings (never their keys).</summary>
    [HttpGet("connections")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<MarketingConnectionInfo>), StatusCodes.Status200OK)]
    public IActionResult Connections() =>
        Ok(_connections.All.Select(c => new MarketingConnectionInfo(
            c.Name,
            c.DisplayName,
            c.Options.Provider,
            c.Provider?.Name ?? c.Options.Provider,
            c.Provider?.ListLabel ?? "List",
            c.IsUsable,
            c.Problem,
            c.Provider is null ? "none" : DoubleOptInId(c.Provider.DoubleOptIn(c.Options)))).ToArray());

    /// <summary>Lists for a named appsettings connection.</summary>
    [HttpGet("lists")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MarketingListsResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> Lists([FromQuery] string connection, CancellationToken cancellationToken)
    {
        MarketingConnection? found = _connections.Find(connection);
        if (found is null)
        {
            return Ok(new MarketingListsResult([], $"No connection named \"{connection}\" is configured."));
        }

        return Ok(await LoadListsAsync(found, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Lists for editor-supplied credentials (Website Settings › Marketing — no appsettings).</summary>
    [HttpPost("lists")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MarketingListsResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListsFromCredentials([FromBody] MarketingCredentialsRequest? body, CancellationToken cancellationToken)
    {
        if (body is null || string.IsNullOrWhiteSpace(body.Provider))
        {
            return Ok(new MarketingListsResult([], "Choose a newsletter tool first."));
        }

        MarketingConnectionOptions options = new()
        {
            Provider = body.Provider.Trim(),
            ApiKey = body.ApiKey,
            Url = body.Url,
            PortalId = body.PortalId,
            Secret = body.Secret,
            DoubleOptInTemplateId = body.DoubleOptInTemplateId,
        };
        MarketingConnection found = _connections.FromOptions(body.Provider.Trim(), options);
        if (!found.IsUsable)
        {
            return Ok(new MarketingListsResult([], found.Problem));
        }

        return Ok(await LoadListsAsync(found, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Most recent signups (newest first) from the pages this user can open, with their delivery status.</summary>
    [HttpGet("signups")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MarketingSignupPage), StatusCodes.Status200OK)]
    public async Task<IActionResult> Signups([FromQuery] int skip = 0, [FromQuery] int take = 50, CancellationToken cancellationToken = default)
    {
        IReadOnlyCollection<Guid>? pages = await _enquiries
            .VisiblePagesAsync(_security.BackOfficeSecurity?.CurrentUser, () => _signups.PagesAsync(cancellationToken))
            .ConfigureAwait(false);
        IReadOnlyList<NewsletterSignup> items = await _signups.ListAsync(skip, take, pages, cancellationToken).ConfigureAwait(false);
        int total = await _signups.CountAsync(pages, cancellationToken).ConfigureAwait(false);
        return Ok(new MarketingSignupPage(total, items));
    }

    private async Task<MarketingListsResult> LoadListsAsync(MarketingConnection found, CancellationToken cancellationToken)
    {
        if (!found.IsUsable)
        {
            return new MarketingListsResult([], found.Problem);
        }

        try
        {
            IReadOnlyList<NewsletterList> lists = await found.Provider!.GetListsAsync(found.Options, cancellationToken).ConfigureAwait(false);
            string? message = lists.Count > 0
                ? null
                : found.Provider.Id == "webhook"
                    ? "Type any list name; it is sent with each signup so your automation can route it."
                    : $"No {found.Provider.ListLabel.ToLowerInvariant()}s found: enter the id yourself.";
            return new MarketingListsResult(lists, message);
        }
        catch (MarketingApiException ex)
        {
            return new MarketingListsResult([], $"{found.Provider!.Name} answered {ex.Summary}. Check the API key and permissions.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(ex, "Could not read lists of marketing provider {Provider}", found.Provider?.Id);
            return new MarketingListsResult([], $"{found.Provider!.Name} could not be reached. Enter the id yourself or try again.");
        }
    }

    private static string DoubleOptInId(DoubleOptInSupport support) => support switch
    {
        DoubleOptInSupport.OnRequest => "on-request",
        DoubleOptInSupport.ToolSettings => "tool-settings",
        _ => "none",
    };
}

public sealed record MarketingProviderInfo(
    string Id,
    string Name,
    string ListLabel,
    string Accent,
    string Help,
    string DoubleOptIn,
    IReadOnlyList<NewsletterProviderField> Fields);

public sealed record MarketingCredentialsRequest(
    string? Provider,
    string? ApiKey,
    string? Url,
    string? PortalId,
    string? Secret,
    string? DoubleOptInTemplateId);

public sealed record MarketingConnectionInfo(
    string Name,
    string DisplayName,
    string Provider,
    string ProviderName,
    string ListLabel,
    bool Usable,
    string? Problem,
    string DoubleOptIn);

public sealed record MarketingListsResult(IReadOnlyList<NewsletterList> Lists, string? Message);

public sealed record MarketingSignupPage(int Total, IReadOnlyList<NewsletterSignup> Items);
