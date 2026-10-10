using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Web.Common.Authorization;

namespace UMBFY.Umbraco.StarterKit.Api;

/// <summary>
/// Marketing (SK-09) for the backoffice: the configured connections (never their keys), the lists of a
/// connection for the Newsletter picker, and recent signups.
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
    private readonly ILogger<StarterKitMarketingController> _logger;

    public StarterKitMarketingController(IMarketingConnections connections, INewsletterSignupStore signups, ILogger<StarterKitMarketingController> logger)
    {
        _connections = connections;
        _signups = signups;
        _logger = logger;
    }

    /// <summary>Configured connections with their status; API keys are never returned.</summary>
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

    /// <summary>The lists (audiences, forms, groups) of a connection, read live from the tool.</summary>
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

        if (!found.IsUsable)
        {
            return Ok(new MarketingListsResult([], found.Problem));
        }

        try
        {
            IReadOnlyList<NewsletterList> lists = await found.Provider!.GetListsAsync(found.Options, cancellationToken).ConfigureAwait(false);
            string? message = lists.Count > 0
                ? null
                : found.Provider.Id == "webhook"
                    ? "Type any list name; it is sent with each signup so your automation can route it."
                    : $"No {found.Provider.ListLabel.ToLowerInvariant()}s found: enter the id yourself.";
            return Ok(new MarketingListsResult(lists, message));
        }
        catch (MarketingApiException ex)
        {
            return Ok(new MarketingListsResult([], $"{found.Provider!.Name} answered {ex.Summary}. Check the connection's API key and permissions."));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(ex, "Could not read lists of marketing connection {Connection}", connection);
            return Ok(new MarketingListsResult([], $"{found.Provider!.Name} could not be reached. Enter the id yourself or try again."));
        }
    }

    /// <summary>Most recent signups (newest first) with their delivery status.</summary>
    [HttpGet("signups")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MarketingSignupPage), StatusCodes.Status200OK)]
    public async Task<IActionResult> Signups([FromQuery] int skip = 0, [FromQuery] int take = 50, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<NewsletterSignup> items = await _signups.ListAsync(skip, take, cancellationToken).ConfigureAwait(false);
        int total = await _signups.CountAsync(cancellationToken).ConfigureAwait(false);
        return Ok(new MarketingSignupPage(total, items));
    }

    private static string DoubleOptInId(DoubleOptInSupport support) => support switch
    {
        DoubleOptInSupport.OnRequest => "on-request",
        DoubleOptInSupport.ToolSettings => "tool-settings",
        _ => "none",
    };
}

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
