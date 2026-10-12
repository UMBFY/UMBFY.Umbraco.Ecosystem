using System.Text.Json;
using System.Text.Json.Nodes;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Header;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Core;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Security.Authorization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Web.Common.Authorization;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.Api;

/// <summary>Result of "Start from this style".</summary>
public sealed record HeaderBuilderStartResult(bool Created, string Message, IReadOnlyList<string> Rows);

/// <summary>
/// Header Builder (SK-08.7) for the backoffice: "Start from this style" builds a header's Custom Header Layout
/// from its current Header Style and content, saved as a draft so the editor reviews it before publishing.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/starter-kit/header-builder")]
[ApiExplorerSettings(GroupName = "UMBFY Starter Kit")]
[Authorize(Policy = AuthorizationPolicies.SectionAccessContent)]
public sealed class StarterKitHeaderBuilderController : ManagementApiControllerBase
{
    private static readonly HashSet<string> HeaderHolders = new(StringComparer.Ordinal)
    {
        SiteBuilderAliases.SiteSettingsDocumentType,
        SiteBuilderAliases.GlobalSettingsDocumentType,
        SiteBuilderAliases.HeaderDocumentType,
    };

    private readonly IContentService _content;
    private readonly IIdKeyMap _idKeys;
    private readonly IAuthorizationService _authorization;
    private readonly IBackOfficeSecurityAccessor _security;
    private readonly ILogger<StarterKitHeaderBuilderController> _logger;

    public StarterKitHeaderBuilderController(
        IContentService content,
        IIdKeyMap idKeys,
        IAuthorizationService authorization,
        IBackOfficeSecurityAccessor security,
        ILogger<StarterKitHeaderBuilderController> logger)
    {
        _content = content;
        _idKeys = idKeys;
        _authorization = authorization;
        _security = security;
        _logger = logger;
    }

    /// <summary>
    /// Builds the Custom Header Layout of Site Settings, Global Defaults or a Header node from its Header Style.
    /// Refuses when the layout already has rows unless <paramref name="replace"/> is set. Saves; never publishes.
    /// </summary>
    [HttpPost("{key:guid}/start-from-style")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HeaderBuilderStartResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> StartFromStyle(Guid key, [FromQuery] bool replace = false)
    {
        // IContentService.GetById(Guid) moved to a base interface in Umbraco 18: map the key to the id (same on 17 and 18).
        Attempt<int> id = _idKeys.GetIdForKey(key, UmbracoObjectTypes.Document);
        IContent? node = id.Success ? _content.GetById(id.Result) : null;
        if (node is null || !HeaderHolders.Contains(node.ContentType.Alias) || !node.HasProperty(HeaderBuilderAliases.HeaderLayout))
        {
            return NotFound(new HeaderBuilderStartResult(false, "This item has no header to convert.", []));
        }

        AuthorizationResult allowed = await _authorization.AuthorizeResourceAsync(
                User,
                ContentPermissionResource.WithKeys(ActionUpdate.ActionLetter, key),
                AuthorizationPolicies.ContentPermissionByResource)
            .ConfigureAwait(false);
        if (!allowed.Succeeded)
        {
            return Forbid();
        }

        if (!replace && HasRows(node.GetValue<string>(HeaderBuilderAliases.HeaderLayout)))
        {
            return Ok(new HeaderBuilderStartResult(false, "This header already has a custom layout. Remove its rows first, or confirm replacing it.", []));
        }

        HeaderSeedResult seeded = HeaderLayoutSeeder.Seed(Read(node));
        node.SetValue(HeaderBuilderAliases.HeaderLayout, seeded.Value.ToJsonString());
        int userId = _security.BackOfficeSecurity?.CurrentUser?.Id ?? -1;
        OperationResult saved = _content.Save(node, userId);
        if (!saved.Success)
        {
            _logger.LogWarning("Header layout for {Key} could not be saved: {Result}", key, saved.Result);
            return Ok(new HeaderBuilderStartResult(false, "The header layout could not be saved. Try again, or build it by hand.", []));
        }

        return Ok(new HeaderBuilderStartResult(true, "Custom header created as a draft. Review it, then save and publish.", seeded.Rows));
    }

    internal static HeaderSeedSource Read(IContent node) => new(
        DropdownValue(node.GetValue<string>(SiteBuilderAliases.HeaderVariant)) ?? HeaderComponent.Instance.DefaultVariantId,
        Flag(node.GetValue(SiteBuilderAliases.UtilityBar)),
        node.GetValue<string>(SiteBuilderAliases.UtilityMenu),
        Parse(node.GetValue<string>(SiteBuilderAliases.HeaderButtons)));

    private static bool HasRows(string? layout) =>
        Parse(layout)?["layout"]?["Umbraco.BlockGrid"] is JsonArray { Count: > 0 };

    private static JsonNode? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? DropdownValue(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored))
        {
            return null;
        }

        return Parse(stored) is JsonArray { Count: > 0 } array ? array[0]?.GetValue<string>() : stored.Trim();
    }

    /// <summary>Toggles that are off by default: only an explicit "on" is on.</summary>
    private static bool Flag(object? value) => value switch
    {
        bool b => b,
        int i => i != 0,
        string s => s == "1" || string.Equals(s, "true", StringComparison.OrdinalIgnoreCase),
        _ => false,
    };
}
