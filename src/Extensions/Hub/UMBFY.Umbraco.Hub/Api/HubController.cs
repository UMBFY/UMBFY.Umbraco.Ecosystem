using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.Hub.Api.Models;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.Shared.Diagnostics;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.Hub.Api;

[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/hub")]
[ApiExplorerSettings(GroupName = "UMBFY Hub")]
public sealed class HubController : ManagementApiControllerBase
{
    private readonly IUmbfyPackageRegistry _registry;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public HubController(
        IUmbfyPackageRegistry registry,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _registry = registry;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    [HttpGet("packages")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubPackagesResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult GetPackages()
    {
        if (!IsAuthenticated())
        {
            return Unauthorized();
        }

        IReadOnlyList<UmbfyPackageInfo> packages = _registry.GetAll();
        return Ok(new HubPackagesResponseModel
        {
            Items = packages.Select(HubPackageResponseModel.From).ToArray(),
            Total = packages.Count,
        });
    }

    [HttpGet("packages/{id}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubPackageResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetPackage(string id)
    {
        if (!IsAuthenticated())
        {
            return Unauthorized();
        }

        if (!UmbfyPackageId.IsValid(id))
        {
            return NotFound();
        }

        UmbfyPackageInfo? package = _registry.GetById(id);
        if (package is null)
        {
            return NotFound();
        }

        return Ok(HubPackageResponseModel.From(package));
    }

    [HttpGet("summary")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubSummaryResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult GetSummary()
    {
        if (!IsAuthenticated())
        {
            return Unauthorized();
        }

        UmbfyHubSummary summary = UmbfyHubSummary.From(
            _registry,
            UmbfyPackageVersion.FromType(typeof(HubUmbfyPackage)));

        return Ok(new HubSummaryResponseModel
        {
            HubVersion = summary.HubVersion,
            InstalledPackageCount = summary.InstalledPackageCount,
            ActivePackageCount = summary.ActivePackageCount,
            WarningPackageCount = summary.WarningPackageCount,
            ErrorPackageCount = summary.ErrorPackageCount,
            DisabledPackageCount = summary.DisabledPackageCount,
        });
    }

    private bool IsAuthenticated() =>
        _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser is not null;
}
