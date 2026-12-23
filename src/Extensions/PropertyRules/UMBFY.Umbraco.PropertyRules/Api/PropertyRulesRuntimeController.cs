using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.PropertyRules.Api.Models;
using UMBFY.Umbraco.PropertyRules.Domain.Rules;
using UMBFY.Umbraco.PropertyRules.Domain.Schema;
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
    private readonly IContentTypeSchemaProvider _schema;

    /// <summary>Creates the controller.</summary>
    public PropertyRulesRuntimeController(IPropertyRuleService rules, IContentTypeSchemaProvider schema)
    {
        _rules = Guard.NotNull(rules);
        _schema = Guard.NotNull(schema);
    }

    /// <summary>
    /// The enabled rules for one content type. Returns an empty list — never a 404 — for a
    /// content type with no rules or one that no longer exists, because the runtime asks for
    /// every workspace it opens and an error there would be noise, not information.
    /// </summary>
    [HttpGet("{contentTypeKey:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(RuntimeRuleSetResponseModel), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetForContentType(
        Guid contentTypeKey,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<PropertyRule> rules = await _rules
            .GetActiveForContentTypeAsync(contentTypeKey, cancellationToken)
            .ConfigureAwait(false);

        // The property editors travel with the rules so the client can apply the same
        // editor-aware emptiness semantics the publish validator applies. Fetched only when
        // there is at least one rule: a workspace with no rules costs one cheap query.
        IReadOnlyList<RuntimePropertyModel> properties = Array.Empty<RuntimePropertyModel>();

        if (rules.Count > 0)
        {
            ContentTypeSchema? schema = await _schema
                .GetAsync(contentTypeKey, cancellationToken)
                .ConfigureAwait(false);

            if (schema is not null)
            {
                properties = schema.Properties
                    .Select(property => new RuntimePropertyModel
                    {
                        PropertyKey = property.Key,
                        Alias = property.Alias,
                        EditorAlias = property.EditorAlias,
                    })
                    .ToArray();
            }
        }

        return Ok(new RuntimeRuleSetResponseModel
        {
            Total = rules.Count,
            Items = rules.Select(PropertyRuleMapper.Map).ToArray(),
            Properties = properties,
        });
    }
}
