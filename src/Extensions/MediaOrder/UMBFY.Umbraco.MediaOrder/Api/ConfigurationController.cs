using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.MediaOrder.Services;
using UMBFY.Umbraco.MediaOrder.ViewModels;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Web.Common.Authorization;
using Umbraco.Cms.Core.Security;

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

    public ConfigurationController(
        IMediaOrderConfigurationService configuration,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _configuration = configuration;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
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
