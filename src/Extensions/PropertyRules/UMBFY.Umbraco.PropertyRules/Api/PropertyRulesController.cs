using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.PropertyRules.Api.Models;
using UMBFY.Umbraco.PropertyRules.Diagnostics;
using UMBFY.Umbraco.PropertyRules.Domain.Rules;
using UMBFY.Umbraco.PropertyRules.Domain.Schema;
using UMBFY.Umbraco.PropertyRules.Internal;
using UMBFY.Umbraco.PropertyRules.Services;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Web.Common.Authorization;

namespace UMBFY.Umbraco.PropertyRules.Api;

/// <summary>
/// Management API for configuring Property Rules.
/// <para>
/// Authorization is enforced here, on the server, by requiring Document Types tree access:
/// configuring a rule changes schema behaviour for every editor, so it is an administrative
/// action, not a content one. Hiding a button in the UI is not access control (ADR-0019 D7).
/// </para>
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(PropertyRulesConstants.ApiRoutePrefix + "/rules")]
[ApiExplorerSettings(GroupName = PropertyRulesConstants.ApiGroupName)]
[Authorize(Policy = AuthorizationPolicies.TreeAccessDocumentTypes)]
public sealed class PropertyRulesController : ManagementApiControllerBase
{
    /// <summary>Largest page the list endpoint will return.</summary>
    private const int MaxPageSize = 200;

    private readonly IPropertyRuleService _rules;
    private readonly IContentTypeSchemaProvider _schema;
    private readonly IBackOfficeSecurityAccessor _security;

    /// <summary>Creates the controller.</summary>
    public PropertyRulesController(
        IPropertyRuleService rules,
        IContentTypeSchemaProvider schema,
        IBackOfficeSecurityAccessor security)
    {
        _rules = Guard.NotNull(rules);
        _schema = Guard.NotNull(schema);
        _security = Guard.NotNull(security);
    }

    /// <summary>
    /// Lists rules, optionally filtered to one content type or by enabled state.
    /// </summary>
    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PropertyRuleListResponseModel), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        Guid? contentTypeKey = null,
        bool? enabled = null,
        int skip = 0,
        int take = 100,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<PropertyRule> rules = contentTypeKey is { } key
            ? await _rules.GetForContentTypeAsync(key, cancellationToken).ConfigureAwait(false)
            : await _rules.GetAllAsync(cancellationToken).ConfigureAwait(false);

        if (enabled is { } wanted)
        {
            rules = rules.Where(rule => rule.Enabled == wanted).ToArray();
        }

        // Clamp rather than reject: a client asking for 10,000 rules gets the first page,
        // not an error it has to special-case.
        int safeSkip = Math.Max(0, skip);
        int safeTake = Math.Clamp(take, 1, MaxPageSize);

        return Ok(new PropertyRuleListResponseModel
        {
            Total = rules.Count,
            Items = rules
                .Skip(safeSkip)
                .Take(safeTake)
                .Select(PropertyRuleMapper.Map)
                .ToArray(),
        });
    }

    /// <summary>Reads one rule.</summary>
    [HttpGet("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PropertyRuleResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        PropertyRule? rule = await _rules.GetAsync(id, cancellationToken).ConfigureAwait(false);
        return rule is null ? NotFound() : Ok(PropertyRuleMapper.Map(rule));
    }

    /// <summary>Creates a rule.</summary>
    [HttpPost]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PropertyRuleWriteResponseModel), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(PropertyRuleWriteResponseModel), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Create(
        PropertyRuleWriteModel model,
        CancellationToken cancellationToken = default)
    {
        // A create always assigns a fresh id. Honouring a client-supplied id here would let
        // a caller overwrite an existing rule through the create endpoint.
        PropertyRule? rule = PropertyRuleMapper.Map(model, idOverride: Guid.NewGuid());
        if (rule is null)
        {
            return BadRequest(new PropertyRuleWriteResponseModel
            {
                Diagnostics = [Invalid("A rule needs a content type and a name.")],
            });
        }

        RuleOperationResult result = await _rules
            .CreateAsync(rule, Actor(), cancellationToken)
            .ConfigureAwait(false);

        return Respond(result, created: true);
    }

    /// <summary>Updates a rule, honouring the concurrency version.</summary>
    [HttpPut("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PropertyRuleWriteResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(PropertyRuleWriteResponseModel), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        Guid id,
        PropertyRuleWriteModel model,
        CancellationToken cancellationToken = default)
    {
        PropertyRule? rule = PropertyRuleMapper.Map(model, idOverride: id);
        if (rule is null)
        {
            return BadRequest(new PropertyRuleWriteResponseModel
            {
                Diagnostics = [Invalid("A rule needs a content type and a name.")],
            });
        }

        RuleOperationResult result = await _rules
            .UpdateAsync(rule, model.Version, Actor(), cancellationToken)
            .ConfigureAwait(false);

        return Respond(result, created: false);
    }

    /// <summary>Deletes a rule.</summary>
    [HttpDelete("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken = default)
    {
        RuleOperationResult result = await _rules.DeleteAsync(id, cancellationToken).ConfigureAwait(false);
        return result.Succeeded ? NoContent() : Respond(result, created: false);
    }

    /// <summary>Copies a rule. The copy is created disabled.</summary>
    [HttpPost("{id:guid}/duplicate")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PropertyRuleWriteResponseModel), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Duplicate(Guid id, CancellationToken cancellationToken = default)
    {
        RuleOperationResult result = await _rules
            .DuplicateAsync(id, Actor(), cancellationToken)
            .ConfigureAwait(false);

        return Respond(result, created: true);
    }

    /// <summary>Enables or disables a rule without changing its configuration.</summary>
    [HttpPut("{id:guid}/enabled")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PropertyRuleWriteResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SetEnabled(
        Guid id,
        [FromQuery] bool enabled,
        CancellationToken cancellationToken = default)
    {
        RuleOperationResult result = await _rules
            .SetEnabledAsync(id, enabled, Actor(), cancellationToken)
            .ConfigureAwait(false);

        return Respond(result, created: false);
    }

    /// <summary>
    /// Validates a rule without storing it, so the editor can show findings as the
    /// administrator types.
    /// </summary>
    [HttpPost("validate")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<RuleDiagnosticModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Validate(
        PropertyRuleWriteModel model,
        CancellationToken cancellationToken = default)
    {
        PropertyRule? rule = PropertyRuleMapper.Map(model, idOverride: model.Id ?? Guid.NewGuid());
        if (rule is null)
        {
            return Ok(new[] { Invalid("A rule needs a content type and a name.") });
        }

        IReadOnlyList<RuleDiagnostic> diagnostics = await _rules
            .ValidateAsync(rule, cancellationToken)
            .ConfigureAwait(false);

        return Ok(diagnostics.Select(PropertyRuleMapper.Map).ToArray());
    }

    /// <summary>Diagnostics across every rule, or for one content type.</summary>
    [HttpGet("diagnostics")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<RuleDiagnosticModel>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Diagnostics(
        Guid? contentTypeKey = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<RuleDiagnostic> diagnostics = await _rules
            .GetDiagnosticsAsync(contentTypeKey, cancellationToken)
            .ConfigureAwait(false);

        return Ok(diagnostics.Select(PropertyRuleMapper.Map).ToArray());
    }

    /// <summary>
    /// One content type's schema, with each property's applicable operators. This is what
    /// the property picker and the condition builder read.
    /// </summary>
    [HttpGet("schema/{contentTypeKey:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ContentTypeSchemaResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Schema(
        Guid contentTypeKey,
        CancellationToken cancellationToken = default)
    {
        ContentTypeSchema? schema = await _schema
            .GetAsync(contentTypeKey, cancellationToken)
            .ConfigureAwait(false);

        return schema is null ? NotFound() : Ok(PropertyRuleMapper.Map(schema));
    }

    /// <summary>
    /// Every Document Type and Element Type, without properties, for the central management
    /// view's filters.
    /// </summary>
    [HttpGet("schema")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<ContentTypeSchemaResponseModel>), StatusCodes.Status200OK)]
    public async Task<IActionResult> AllSchemas(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ContentTypeSchema> schemas = await _schema
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);

        return Ok(schemas.Select(PropertyRuleMapper.Map).ToArray());
    }

    private IActionResult Respond(RuleOperationResult result, bool created)
    {
        var body = new PropertyRuleWriteResponseModel
        {
            Rule = result.Rule is null ? null : PropertyRuleMapper.Map(result.Rule),
            Diagnostics = result.Diagnostics.Select(PropertyRuleMapper.Map).ToArray(),
        };

        return result.Status switch
        {
            RuleOperationStatus.Success when created => StatusCode(StatusCodes.Status201Created, body),
            RuleOperationStatus.Success => Ok(body),
            RuleOperationStatus.NotFound => NotFound(),
            RuleOperationStatus.ContentTypeNotFound => NotFound(),

            // 409, not 400: the request was well formed and the caller should re-read and
            // re-present rather than fix and retry.
            RuleOperationStatus.ConcurrencyConflict => Conflict(body),
            RuleOperationStatus.LimitExceeded => StatusCode(StatusCodes.Status422UnprocessableEntity, body),
            _ => BadRequest(body),
        };
    }

    private static RuleDiagnosticModel Invalid(string message) => new()
    {
        Code = DiagnosticCodes.MalformedSpecification,
        Severity = "error",
        Message = message,
    };

    /// <summary>
    /// The current backoffice user, recorded on the rule. Null only if the security context
    /// is unavailable, which the authorization policy already prevents.
    /// </summary>
    private string? Actor() => _security.BackOfficeSecurity?.CurrentUser?.Username;
}
