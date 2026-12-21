using System.Text.Json;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.StarterKit.Backoffice;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Web.Common.Authorization;

namespace UMBFY.Umbraco.StarterKit.Api;

[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/starter-kit/property-editors")]
[ApiExplorerSettings(GroupName = "UMBFY Starter Kit")]
// #268: the editors this serves live in the Content section; state the policy rather than inheriting the
// base controller's "any backoffice user", so the package's whole API surface reads the same way.
[Authorize(Policy = AuthorizationPolicies.SectionAccessContent)]
public sealed class StarterKitPropertyEditorsController : ManagementApiControllerBase
{
    private readonly IThemeAuthorizationService _authorization;
    private readonly PropertyEditorValueValidator _validator;
    private readonly IThemeRegistry _registry;

    public StarterKitPropertyEditorsController(
        IThemeAuthorizationService authorization,
        PropertyEditorValueValidator validator,
        IThemeRegistry registry)
    {
        _authorization = authorization;
        _validator = validator;
        _registry = registry;
    }

    [HttpGet("catalog")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(StarterKitPropertyEditorCatalogResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult Catalog()
    {
        if (!_authorization.CanRead(_authorization.CurrentUser))
        {
            return Unauthorized();
        }

        return Ok(new StarterKitPropertyEditorCatalogResponse
        {
            Items = PropertyEditorCatalog.All.Select(d => new StarterKitPropertyEditorItem
            {
                Alias = d.Alias,
                Name = d.Name,
                Group = d.Group,
                Icon = d.Icon,
                Description = d.Description,
            }).ToArray(),
        });
    }

    [HttpPost("validate")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(StarterKitValidatePropertyValueResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult Validate([FromBody] StarterKitValidatePropertyValueRequest request)
    {
        if (!_authorization.CanRead(_authorization.CurrentUser))
        {
            return Unauthorized();
        }

        try
        {
            PropertyEditorValidationResult result = ValidateInternal(request.EditorAlias, request.Json);
            return Ok(new StarterKitValidatePropertyValueResponse
            {
                IsValid = result.IsValid,
                Errors = result.Errors.ToArray(),
            });
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or ArgumentException)
        {
            return Ok(new StarterKitValidatePropertyValueResponse
            {
                IsValid = false,
                Errors = [ex.Message],
            });
        }
    }

    private PropertyEditorValidationResult ValidateInternal(string editorAlias, string json) =>
        editorAlias switch
        {
            PropertyEditorCatalog.ColorTokenPicker =>
                _validator.ValidateToken(PropertyEditorJson.Deserialize<TokenStyleValue>(json)),
            PropertyEditorCatalog.TypographyPicker =>
                _validator.ValidateTypography(PropertyEditorJson.Deserialize<TypographyStyleValue>(json)),
            PropertyEditorCatalog.SpacingPicker =>
                _validator.ValidateSpacing(PropertyEditorJson.Deserialize<SpacingStyleValue>(json)),
            PropertyEditorCatalog.LayoutPicker =>
                _validator.ValidateLayout(PropertyEditorJson.Deserialize<LayoutStyleValue>(json)),
            PropertyEditorCatalog.BackgroundEditor =>
                _validator.ValidateBackground(PropertyEditorJson.Deserialize<BackgroundStyleValue>(json)),
            PropertyEditorCatalog.ButtonStylePicker =>
                _validator.ValidateButton(PropertyEditorJson.Deserialize<ButtonStyleValue>(json)),
            PropertyEditorCatalog.TrackingSettings =>
                _validator.ValidateTracking(PropertyEditorJson.Deserialize<TrackingSettingsValue>(json)),
            PropertyEditorCatalog.ThemeSelector =>
                _validator.ValidateThemeSelector(PropertyEditorJson.Deserialize<ThemeSelectorValue>(json), _registry),
            PropertyEditorCatalog.SectionAppearance =>
                _validator.ValidateSection(PropertyEditorJson.Deserialize<SectionAppearanceStyleValue>(json)),
            PropertyEditorCatalog.ResponsiveEditor =>
                PropertyEditorValidationResult.Success(),
            _ => PropertyEditorValidationResult.Failure([$"Unknown property editor '{editorAlias}'."]),
        };
}
