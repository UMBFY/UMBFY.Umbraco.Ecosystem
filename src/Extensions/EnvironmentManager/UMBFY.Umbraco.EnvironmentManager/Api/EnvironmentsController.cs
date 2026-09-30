using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Services;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

/// <summary>
/// ENV-00 Management API for local environment metadata only.
/// Does not establish remote connectivity or mutation capabilities.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(EnvironmentManagerConstants.ApiRoutePrefix + "/environments")]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager")]
public sealed class EnvironmentsController : ManagementApiControllerBase
{
    private readonly EnvironmentRegistryService _environments;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public EnvironmentsController(
        EnvironmentRegistryService environments,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _environments = environments;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(EnvironmentListResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        var items = await _environments.ListAsync(cancellationToken).ConfigureAwait(false);
        return Ok(new EnvironmentListResponseModel
        {
            Items = items.Select(EnvironmentMapper.Map).ToArray(),
            Total = items.Count,
        });
    }

    [HttpGet("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(EnvironmentResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (id == Guid.Empty)
        {
            return BadRequest();
        }

        var environment = await _environments.GetAsync(id, cancellationToken).ConfigureAwait(false);
        return environment is null ? NotFound() : Ok(EnvironmentMapper.Map(environment));
    }

    /// <summary>
    /// Registers local environment metadata only. Does not connect to or mutate a remote environment.
    /// </summary>
    [HttpPost]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(EnvironmentResponseModel), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(
        [FromBody] RegisterEnvironmentRequestModel request,
        CancellationToken cancellationToken = default)
    {
        var user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        if (user is null)
        {
            return Unauthorized();
        }

        if (request is null || string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest();
        }

        if (!Enum.TryParse<EnvironmentType>(request.Type, ignoreCase: true, out var type))
        {
            return BadRequest();
        }

        Uri? endpoint = null;
        if (!string.IsNullOrWhiteSpace(request.Endpoint))
        {
            if (!Uri.TryCreate(request.Endpoint, UriKind.Absolute, out endpoint)
                || (endpoint.Scheme != Uri.UriSchemeHttp && endpoint.Scheme != Uri.UriSchemeHttps))
            {
                return BadRequest();
            }
        }

        try
        {
            var created = await _environments.RegisterLocalAsync(
                    new EnvironmentRegistrationRequest(request.Name.Trim(), type, endpoint, request.IsEnabled, request.Id),
                    actor: user.Name,
                    cancellationToken)
                .ConfigureAwait(false);

            return CreatedAtAction(nameof(GetById), new { id = created.Id }, EnvironmentMapper.Map(created));
        }
        catch (InvalidOperationException)
        {
            return Conflict();
        }
    }

    private bool IsAuthorized() =>
        _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser is not null;
}
