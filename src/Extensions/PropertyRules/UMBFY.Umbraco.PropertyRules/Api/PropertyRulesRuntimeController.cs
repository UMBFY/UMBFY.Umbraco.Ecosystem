using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.PropertyRules.Api.Models;
using UMBFY.Umbraco.PropertyRules.Domain.Rules;
using UMBFY.Umbraco.PropertyRules.Internal;
using UMBFY.Umbraco.PropertyRules.Services;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Web.Common.Authorization;

namespace UMBFY.Umbraco.PropertyRules.Api;

/// <summary>
/// Read-only rule feed for the content editor runtime.
/// <para>
/// Separate from <see cref="PropertyRulesController"/> on purpose. Configuring rules needs
/// Document Types access, but *applying* them is something every content editor's workspace
/// does, and most editors have no Settings access at all. Folding both onto one policy
/// would either lock editors out of their own rules or hand them the ability to rewrite
/// them.
/// </para>
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(PropertyRulesConstants.ApiRoutePrefix + "/runtime")]
[ApiExplorerSettings(GroupName = PropertyRulesConstants.ApiGroupName)]
[Authorize(Policy = AuthorizationPolicies.SectionAccessContent)]
public sealed class PropertyRulesRuntimeController : ManagementApiControllerBase
{
    private readonly IPropertyRuleService _rules;

    /// <summary>Creates the controller.</summary>
    public PropertyRulesRuntimeController(IPropertyRuleService rules) => _rules = Guard.NotNull(rules);

    /// <summary>
    /// The enabled rules for one content type. Returns an empty list — never a 404 — for a
    /// content type with no rules or one that no longer exists, because the runtime asks for
    /// every workspace it opens and an error there would be noise, not information.
    /// </summary>
    [HttpGet("{contentTypeKey:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PropertyRuleListResponseModel), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetForContentType(
        Guid contentTypeKey,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<PropertyRule> rules = await _rules
            .GetActiveForContentTypeAsync(contentTypeKey, cancellationToken)
            .ConfigureAwait(false);

        return Ok(new PropertyRuleListResponseModel
        {
            Total = rules.Count,
            Items = rules.Select(PropertyRuleMapper.Map).ToArray(),
        });
    }
}
