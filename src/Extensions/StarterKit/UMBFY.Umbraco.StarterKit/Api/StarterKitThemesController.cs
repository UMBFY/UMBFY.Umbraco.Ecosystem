using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.StarterKit.Backoffice;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;

namespace UMBFY.Umbraco.StarterKit.Api;

/// <summary>
/// The built-in themes a website can use as its Fallback Style (read-only). Websites are designed with Theme
/// nodes; the draft / publish / activate endpoints of the retired theme store were removed in 0.69.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/starter-kit/themes")]
[ApiExplorerSettings(GroupName = "UMBFY Starter Kit")]
public sealed class StarterKitThemesController : ManagementApiControllerBase
{
    private readonly IBuiltInThemes _themes;
    private readonly IThemeAuthorizationService _authorization;

    public StarterKitThemesController(IBuiltInThemes themes, IThemeAuthorizationService authorization)
    {
        _themes = themes;
        _authorization = authorization;
    }

    [HttpGet("")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(StarterKitThemeListResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult List()
    {
        if (!_authorization.CanRead(_authorization.CurrentUser))
        {
            return Unauthorized();
        }

        return Ok(new StarterKitThemeListResponse
        {
            Items = _themes.All.Select(Map).ToArray(),
            Permissions = new StarterKitPermissionsResponse
            {
                CanRead = true,
                CanEditDraft = false,
                CanPublish = false,
                CanActivate = false,
                CanRollback = false,
            },
        });
    }

    private static StarterKitThemeSummary Map(ThemeDefinition theme) =>
        new()
        {
            Id = theme.Metadata.Id,
            Name = theme.Metadata.Name,
            Version = theme.Metadata.Version,
            Category = theme.Metadata.ResolvedCategory,
            Description = theme.Metadata.Description,
            IsBuiltIn = theme.Metadata.IsBuiltIn,
            ParentThemeId = theme.Metadata.ParentThemeId,
            AvailableColorSchemes = theme.Metadata.ResolvedAvailableColorSchemes.ToArray(),
            DefaultColorScheme = theme.Metadata.ResolvedDefaultColorScheme,
        };
}
