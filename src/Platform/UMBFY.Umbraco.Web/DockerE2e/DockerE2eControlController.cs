using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace UMBFY.Umbraco.Web.DockerE2e;

/// <summary>
/// Development-only control surface for disposable Docker E2E schema.
/// Hidden unless UMBFY:DockerE2E:Enabled is true, and every call requires the configured control key.
/// This is not an Environment Manager remote-protocol endpoint and does not bypass licensing.
/// </summary>
[ApiController]
[AllowAnonymous]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("umbraco/umbfy/docker-e2e")]
public sealed class DockerE2eControlController : ControllerBase
{
    public const string KeyHeaderName = "X-UMBFY-DockerE2E-Key";

    private readonly DockerE2eSchemaService _schema;
    private readonly IConfiguration _configuration;

    public DockerE2eControlController(DockerE2eSchemaService schema, IConfiguration configuration)
    {
        _schema = schema;
        _configuration = configuration;
    }

    [HttpGet("status")]
    public async Task<IActionResult> Status(CancellationToken cancellationToken)
    {
        IActionResult? denied = Authorize();
        return denied ?? Ok(await _schema.GetStatusAsync(cancellationToken).ConfigureAwait(false));
    }

    [HttpPost("seed")]
    public async Task<IActionResult> Seed(CancellationToken cancellationToken)
    {
        IActionResult? denied = Authorize();
        return denied ?? Ok(await _schema.SeedAsync(cancellationToken).ConfigureAwait(false));
    }

    [HttpPost("mutate")]
    public async Task<IActionResult> Mutate(CancellationToken cancellationToken)
    {
        IActionResult? denied = Authorize();
        return denied ?? Ok(await _schema.MutateAsync(cancellationToken).ConfigureAwait(false));
    }

    [HttpPost("ensure-approver")]
    public async Task<IActionResult> EnsureApprover([FromBody] DockerE2eApproverRequest? request, CancellationToken cancellationToken)
    {
        IActionResult? denied = Authorize();
        if (denied is not null)
        {
            return denied;
        }

        if (request is null)
        {
            return BadRequest(new { error = "Approver request is required." });
        }

        try
        {
            return Ok(await _schema.EnsureApproverAsync(
                request.Email ?? string.Empty,
                request.UserName ?? string.Empty,
                request.Name,
                request.Password ?? string.Empty,
                cancellationToken).ConfigureAwait(false));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("remove-document-type")]
    public async Task<IActionResult> RemoveDocumentType(CancellationToken cancellationToken)
    {
        IActionResult? denied = Authorize();
        return denied ?? Ok(await _schema.RemoveDocumentTypeAsync(cancellationToken).ConfigureAwait(false));
    }

    public sealed class DockerE2eApproverRequest
    {
        public string? Email { get; set; }

        public string? UserName { get; set; }

        public string? Name { get; set; }

        public string? Password { get; set; }
    }

    private IActionResult? Authorize()
    {
        if (!_schema.IsEnabled)
        {
            return NotFound();
        }

        string? expected = _configuration["UMBFY:DockerE2E:ControlKey"];
        if (string.IsNullOrWhiteSpace(expected))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "Docker E2E control key is not configured." });
        }

        if (!Request.Headers.TryGetValue(KeyHeaderName, out Microsoft.Extensions.Primitives.StringValues provided)
            || !string.Equals(provided.ToString(), expected, StringComparison.Ordinal))
        {
            return Unauthorized();
        }

        return null;
    }
}
