using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Diagnostics;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Services;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

/// <summary>
/// ENV-01 Management API for local environment registration and read-only connection probes.
/// Does not establish remote mutation capabilities.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(EnvironmentManagerConstants.ApiRoutePrefix + "/environments")]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager")]
public sealed class EnvironmentsController : ManagementApiControllerBase
{
    private readonly EnvironmentRegistryService _environments;
    private readonly EnvironmentConnectionService _connections;
    private readonly EnvironmentCapabilityCatalog _capabilities;
    private readonly IEnvironmentDiagnosticsService _diagnostics;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly IOptionsMonitor<EnvironmentManagerOptions> _options;

    public EnvironmentsController(
        EnvironmentRegistryService environments,
        EnvironmentConnectionService connections,
        EnvironmentCapabilityCatalog capabilities,
        IEnvironmentDiagnosticsService diagnostics,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IOptionsMonitor<EnvironmentManagerOptions> options)
    {
        _environments = environments;
        _connections = connections;
        _capabilities = capabilities;
        _diagnostics = diagnostics;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _options = options;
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

    [HttpPost]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(EnvironmentResponseModel), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Register(
        [FromBody] RegisterEnvironmentRequestModel request,
        CancellationToken cancellationToken = default)
    {
        if (PermissionResults.DenyUnless(CurrentUser(), EnvironmentManagerPermissions.ManageEnvironments) is { } denied)
        {
            return denied;
        }

        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        if (!TryCreateRegistrationRequest(request, out EnvironmentRegistrationRequest? domainRequest, out IActionResult? error)
            || domainRequest is null)
        {
            return error ?? BadRequest();
        }

        try
        {
            var created = await _environments
                .RegisterAsync(domainRequest, actor: user.Name, cancellationToken)
                .ConfigureAwait(false);

            return CreatedAtAction(nameof(GetById), new { id = created.Id }, EnvironmentMapper.Map(created));
        }
        catch (ArgumentException)
        {
            return BadRequest();
        }
        catch (InvalidOperationException)
        {
            return Conflict();
        }
    }

    [HttpPut("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(EnvironmentResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] RegisterEnvironmentRequestModel request,
        CancellationToken cancellationToken = default)
    {
        if (PermissionResults.DenyUnless(CurrentUser(), EnvironmentManagerPermissions.ManageEnvironments) is { } denied)
        {
            return denied;
        }

        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        if (id == Guid.Empty)
        {
            return BadRequest();
        }

        if (!TryCreateRegistrationRequest(request, out EnvironmentRegistrationRequest? domainRequest, out IActionResult? error, id)
            || domainRequest is null)
        {
            return error ?? BadRequest();
        }

        try
        {
            var updated = await _environments
                .UpdateAsync(id, domainRequest, actor: user.Name, cancellationToken)
                .ConfigureAwait(false);
            return updated is null ? NotFound() : Ok(EnvironmentMapper.Map(updated));
        }
        catch (ArgumentException)
        {
            return BadRequest();
        }
        catch (InvalidOperationException)
        {
            return Conflict();
        }
    }

    /// <summary>Removes the local registration only. Does not contact or modify the remote environment.</summary>
    [HttpDelete("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken = default)
    {
        if (PermissionResults.DenyUnless(CurrentUser(), EnvironmentManagerPermissions.ManageEnvironments) is { } denied)
        {
            return denied;
        }

        if (id == Guid.Empty)
        {
            return BadRequest();
        }

        bool deleted = await _environments.DeleteLocalRegistrationAsync(id, cancellationToken).ConfigureAwait(false);
        return deleted ? NoContent() : NotFound();
    }

    [HttpPost("{id:guid}/test-connection")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ConnectionProbeResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> TestConnection(Guid id, CancellationToken cancellationToken = default)
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        if (await _environments.GetAsync(id, cancellationToken).ConfigureAwait(false) is null)
        {
            return NotFound();
        }

        ConnectionProbeResult probe = await _connections
            .TestConnectionAsync(id, actor: user.Name, cancellationToken)
            .ConfigureAwait(false);
        return Ok(EnvironmentMapper.Map(probe));
    }

    [HttpGet("{id:guid}/health")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ConnectionProbeResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetHealth(Guid id, CancellationToken cancellationToken = default)
    {
        // Health refresh performs the same read-only probe as test-connection.
        return await TestConnection(id, cancellationToken).ConfigureAwait(false);
    }

    [HttpGet("{id:guid}/capabilities")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(EnvironmentCapabilitiesResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCapabilities(Guid id, CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (await _environments.GetAsync(id, cancellationToken).ConfigureAwait(false) is null)
        {
            return NotFound();
        }

        var set = await _capabilities.GetAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(new EnvironmentCapabilitiesResponseModel
        {
            EnvironmentId = id,
            Capabilities = set.Capabilities
                .Where(c => c.IsAvailable)
                .Select(c => c.Kind.ToString())
                .ToArray(),
        });
    }

    [HttpGet("{id:guid}/diagnostics")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(EnvironmentDiagnosticsResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDiagnostics(Guid id, CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        EnvironmentDiagnostics? diagnostics = await _diagnostics.GetAsync(id, cancellationToken).ConfigureAwait(false);
        return diagnostics is null ? NotFound() : Ok(DashboardMapper.Map(diagnostics));
    }

    /// <summary>
    /// Ensures a Local registration exists for this Umbraco instance (AuthenticationType.None).
    /// Idempotent — never creates a duplicate Local for the same LocalIdentity.
    /// Does not enable remote mutation.
    /// </summary>
    [HttpPost("ensure-local")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(EnvironmentResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(EnvironmentResponseModel), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> EnsureLocal(CancellationToken cancellationToken = default)
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        string localIdentity = _options.CurrentValue.LocalIdentity;
        var existing = await _environments.ListAsync(cancellationToken).ConfigureAwait(false);
        ManagedEnvironment? local = existing.FirstOrDefault(e =>
            e.Type == EnvironmentType.Local
            && string.Equals(
                e.Connection.ExpectedRemoteIdentity ?? e.Name,
                localIdentity,
                StringComparison.OrdinalIgnoreCase));

        if (local is null)
        {
            local = existing.FirstOrDefault(e => e.Type == EnvironmentType.Local);
        }

        if (local is not null)
        {
            local = await _environments.DescribeLocalInstanceAsync(local, cancellationToken).ConfigureAwait(false);
            return Ok(EnvironmentMapper.Map(local));
        }

        var request = new EnvironmentRegistrationRequest(
            name: "Local (This instance)",
            type: EnvironmentType.Local,
            endpoint: null,
            isEnabled: true,
            id: null,
            authenticationType: AuthenticationType.None,
            expectedRemoteIdentity: localIdentity,
            apiKey: null);

        try
        {
            ManagedEnvironment created = await _environments
                .RegisterAsync(request, actor: user.Name, cancellationToken)
                .ConfigureAwait(false);
            created = await _environments.DescribeLocalInstanceAsync(created, cancellationToken).ConfigureAwait(false);
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, EnvironmentMapper.Map(created));
        }
        catch (InvalidOperationException)
        {
            existing = await _environments.ListAsync(cancellationToken).ConfigureAwait(false);
            local = existing.FirstOrDefault(e => e.Type == EnvironmentType.Local);
            return local is null ? Conflict() : Ok(EnvironmentMapper.Map(local));
        }
    }

    private bool IsAuthorized() => CurrentUser() is not null;

    private global::Umbraco.Cms.Core.Models.Membership.IUser? CurrentUser() =>
        _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;

    private static bool TryCreateRegistrationRequest(
        RegisterEnvironmentRequestModel? request,
        out EnvironmentRegistrationRequest? domainRequest,
        out IActionResult? error,
        Guid? forceId = null)
    {
        domainRequest = null;
        error = null;

        if (request is null || string.IsNullOrWhiteSpace(request.Name))
        {
            error = new BadRequestResult();
            return false;
        }

        if (!Enum.TryParse<EnvironmentType>(request.Type, ignoreCase: true, out var type))
        {
            error = new BadRequestResult();
            return false;
        }

        if (!Enum.TryParse<AuthenticationType>(request.AuthenticationType, ignoreCase: true, out var authType))
        {
            error = new BadRequestResult();
            return false;
        }

        Uri? endpoint = null;
        if (!string.IsNullOrWhiteSpace(request.Endpoint))
        {
            if (!Uri.TryCreate(request.Endpoint, UriKind.Absolute, out endpoint))
            {
                error = new BadRequestResult();
                return false;
            }
        }

        domainRequest = new EnvironmentRegistrationRequest(
            request.Name.Trim(),
            type,
            endpoint,
            request.IsEnabled,
            forceId ?? request.Id,
            authType,
            request.ExpectedRemoteIdentity,
            request.ApiKey);

        return true;
    }
}
