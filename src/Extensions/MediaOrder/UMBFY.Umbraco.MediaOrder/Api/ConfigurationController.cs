using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.MediaOrder.Services;
using UMBFY.Umbraco.MediaOrder.ViewModels;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Web.Common.Authorization;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.MediaOrder.Api;

[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/media-order/configuration")]
[ApiExplorerSettings(GroupName = "UMBFY Media Order")]
[Authorize(Policy = AuthorizationPolicies.SectionAccessForMediaTree)]
public sealed class ConfigurationController : ManagementApiControllerBase
{
    private readonly IMediaOrderConfigurationService _configuration;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly IMediaTypeService _mediaTypeService;

    public ConfigurationController(
        IMediaOrderConfigurationService configuration,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IMediaTypeService mediaTypeService)
    {
        _configuration = configuration;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _mediaTypeService = mediaTypeService;
    }

    /// <summary>Display names and icons for media types, so the UI never shows raw aliases.</summary>
    [HttpGet("media-types")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IEnumerable<MediaTypeLabelResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult MediaTypes()
    {
        if (_backOfficeSecurityAccessor.GetCurrentUser() is null)
            return Unauthorized();

        MediaTypeLabelResponse[] labels = _mediaTypeService.GetAll()
            .Select(type => new MediaTypeLabelResponse(
                type.Alias,
                type.Name ?? type.Alias,
                type.Icon,
                !type.CompositionPropertyTypes.Any(p => p.Alias == Constants.Conventions.Media.File)))
            .OrderBy(label => label.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return Ok(labels);
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MediaOrderConfigurationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult Get()
    {
        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        return Ok(_configuration.GetConfiguration());
    }
}

public sealed record MediaTypeLabelResponse(string Alias, string Name, string? Icon, bool IsFolder);
