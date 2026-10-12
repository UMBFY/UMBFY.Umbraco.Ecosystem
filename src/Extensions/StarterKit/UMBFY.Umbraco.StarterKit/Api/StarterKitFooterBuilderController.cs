using System.Text.Json;
using System.Text.Json.Nodes;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;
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
public sealed record FooterBuilderStartResult(bool Created, string Message, IReadOnlyList<string> Rows);

/// <summary>
/// Footer Builder (SK-08.6) for the backoffice: "Start from this style" builds a footer's Custom Footer Layout
/// from its current Footer Style and content, saved as a draft so the editor reviews it before publishing.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/starter-kit/footer-builder")]
[ApiExplorerSettings(GroupName = "UMBFY Starter Kit")]
[Authorize(Policy = AuthorizationPolicies.SectionAccessContent)]
public sealed class StarterKitFooterBuilderController : ManagementApiControllerBase
{
    private static readonly HashSet<string> FooterHolders = new(StringComparer.Ordinal)
    {
        SiteBuilderAliases.SiteSettingsDocumentType,
        SiteBuilderAliases.GlobalSettingsDocumentType,
        SiteBuilderAliases.FooterDocumentType,
    };

    private readonly IContentService _content;
    private readonly IIdKeyMap _idKeys;
    private readonly IAuthorizationService _authorization;
    private readonly IBackOfficeSecurityAccessor _security;
    private readonly ILogger<StarterKitFooterBuilderController> _logger;

    public StarterKitFooterBuilderController(
        IContentService content,
        IIdKeyMap idKeys,
        IAuthorizationService authorization,
        IBackOfficeSecurityAccessor security,
        ILogger<StarterKitFooterBuilderController> logger)
    {
        _content = content;
        _idKeys = idKeys;
        _authorization = authorization;
        _security = security;
        _logger = logger;
    }

    /// <summary>
    /// Builds the Custom Footer Layout of Site Settings, Global Defaults or a Footer node from its Footer Style.
    /// Refuses when the layout already has rows unless <paramref name="replace"/> is set. Saves; never publishes.
    /// </summary>
    [HttpPost("{key:guid}/start-from-style")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(FooterBuilderStartResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> StartFromStyle(Guid key, [FromQuery] bool replace = false)
    {
        // IContentService.GetById(Guid) moved to a base interface in Umbraco 18: map the key to the id (same on 17 and 18).
        Attempt<int> id = _idKeys.GetIdForKey(key, UmbracoObjectTypes.Document);
        IContent? node = id.Success ? _content.GetById(id.Result) : null;
        if (node is null || !FooterHolders.Contains(node.ContentType.Alias) || !node.HasProperty(FooterBuilderAliases.FooterLayout))
        {
            return NotFound(new FooterBuilderStartResult(false, "This item has no footer to convert.", []));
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

        if (!replace && HasRows(node.GetValue<string>(FooterBuilderAliases.FooterLayout)))
        {
            return Ok(new FooterBuilderStartResult(false, "This footer already has a custom layout. Remove its rows first, or confirm replacing it.", []));
        }

        FooterSeedResult seeded = FooterLayoutSeeder.Seed(Read(node));
        node.SetValue(FooterBuilderAliases.FooterLayout, seeded.Value.ToJsonString());
        int userId = _security.BackOfficeSecurity?.CurrentUser?.Id ?? -1;
        OperationResult saved = _content.Save(node, userId);
        if (!saved.Success)
        {
            _logger.LogWarning("Footer layout for {Key} could not be saved: {Result}", key, saved.Result);
            return Ok(new FooterBuilderStartResult(false, "The footer layout could not be saved. Try again, or build it by hand.", []));
        }

        return Ok(new FooterBuilderStartResult(true, "Custom footer created as a draft. Review it, then save and publish.", seeded.Rows));
    }

    internal static FooterSeedSource Read(IContent node)
    {
        string variant = DropdownValue(node.GetValue<string>(SiteBuilderAliases.FooterVariant)) ?? FooterComponent.Instance.DefaultVariantId;
        List<FooterSeedColumn> columns = [];
        foreach (JsonObject column in Elements(node.GetValue<string>(SiteBuilderAliases.FooterColumns), "contentData"))
        {
            columns.Add(new FooterSeedColumn(ValueOf(column, "title")?.GetValue<string>(), Parsed(ValueOf(column, "links"))));
        }

        JsonObject? newsletter = Elements(node.GetValue<string>(SiteBuilderAliases.FooterNewsletter), "contentData").FirstOrDefault();
        JsonObject? newsletterSettings = Elements(node.GetValue<string>(SiteBuilderAliases.FooterNewsletter), "settingsData").FirstOrDefault();
        return new FooterSeedSource(
            variant,
            node.GetValue<string>(SiteBuilderAliases.FooterCtaHeading),
            node.GetValue<string>(SiteBuilderAliases.FooterCtaText),
            Parse(node.GetValue<string>(SiteBuilderAliases.FooterCtaButtons)),
            columns,
            Toggle(node.GetValue(SiteBuilderAliases.ShowContact)),
            Toggle(node.GetValue(SiteBuilderAliases.ShowSocialLinks)),
            newsletter,
            newsletterSettings);
    }

    private static bool HasRows(string? layout) =>
        Parse(layout)?["layout"]?["Umbraco.BlockGrid"] is JsonArray { Count: > 0 };

    private static IEnumerable<JsonObject> Elements(string? blockValue, string list) =>
        (Parse(blockValue)?[list] as JsonArray ?? []).OfType<JsonObject>();

    private static JsonNode? ValueOf(JsonObject element, string alias) =>
        (element["values"] as JsonArray ?? []).OfType<JsonObject>()
            .FirstOrDefault(v => string.Equals(v["alias"]?.GetValue<string>(), alias, StringComparison.Ordinal))?["value"];

    /// <summary>Nested values may be stored as JSON or as a JSON string.</summary>
    private static JsonNode? Parsed(JsonNode? value) =>
        value is JsonValue v && v.TryGetValue(out string? text) ? Parse(text) : value?.DeepClone();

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

    /// <summary>Toggles that are on by default: only an explicit "off" is off.</summary>
    private static bool Toggle(object? value) => value switch
    {
        null => true,
        bool b => b,
        int i => i != 0,
        string s => !(s == "0" || string.Equals(s, "false", StringComparison.OrdinalIgnoreCase)),
        _ => true,
    };
}
