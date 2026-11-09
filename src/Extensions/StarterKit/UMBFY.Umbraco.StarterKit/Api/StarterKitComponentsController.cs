using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Demo;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Web.Common.Authorization;

namespace UMBFY.Umbraco.StarterKit.Api;

/// <summary>SK-NEXT-01: Component Catalog / Playground management API (not a Visual Editor).</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/starter-kit/components")]
[ApiExplorerSettings(GroupName = "UMBFY Starter Kit")]
[Authorize(Policy = AuthorizationPolicies.SectionAccessContent)]
public sealed class StarterKitComponentsController : ManagementApiControllerBase
{
    private readonly IComponentPlayground _playground;
    private readonly IComponentLibraryDocument _library;

    public StarterKitComponentsController(IComponentPlayground playground, IComponentLibraryDocument library)
    {
        _playground = playground;
        _library = library;
    }

    [HttpGet("catalog")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ComponentCatalogResponse), StatusCodes.Status200OK)]
    public IActionResult Catalog([FromQuery] string? group = null, [FromQuery] string? q = null)
    {
        IReadOnlyList<ComponentPlaygroundEntry> all = _playground.GetEntries(null, q);
        IReadOnlyList<ComponentPlaygroundEntry> items = string.IsNullOrWhiteSpace(group)
            ? all
            : all.Where(i => string.Equals(i.PlaygroundGroup, group, StringComparison.OrdinalIgnoreCase)).ToArray();
        return Ok(new ComponentCatalogResponse
        {
            Groups = _playground.Groups.Select(g => new ComponentGroupDto
            {
                Id = g.Id,
                Name = g.DisplayName,
                Description = g.Description,
                Icon = g.Icon,
                SortOrder = g.SortOrder,
                Count = all.Count(i => i.PlaygroundGroup == g.Id),
            }).ToArray(),
            Items = items.Select(Map).ToArray(),
            Total = items.Count,
            RegisteredCount = all.Count(i => i.Registered),
            VariantCount = all.Where(i => i.Registered).Sum(i => i.Variants.Count),
        });
    }

    [HttpGet("{componentId}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ComponentEntryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult Get(string componentId)
    {
        ComponentPlaygroundEntry? entry = _playground.TryGet(componentId);
        return entry is null ? NotFound() : Ok(Map(entry));
    }

    /// <summary>Sample HTML for a registered component variant (srcdoc-friendly).</summary>
    [HttpGet("{componentId}/preview")]
    [MapToApiVersion("1.0")]
    [Produces("text/html")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Preview(string componentId, [FromQuery] string? variant = null, [FromQuery] string? themeId = null, CancellationToken cancellationToken = default)
    {
        string? html = await _library
            .RenderComponentHtmlAsync(componentId, variant, themeId, cancellationToken)
            .ConfigureAwait(false);
        return html is null ? NotFound() : Content(html, "text/html; charset=utf-8");
    }

    private static ComponentEntryDto Map(ComponentPlaygroundEntry e) => new()
    {
        Id = e.Id,
        Name = e.Name,
        Description = e.Description,
        Icon = e.Icon,
        RegistryCategory = e.RegistryCategory,
        PlaygroundGroup = e.PlaygroundGroup,
        Keywords = e.Keywords.ToArray(),
        ContentElementAlias = e.ContentElementAlias,
        SettingsElementAlias = e.SettingsElementAlias,
        ViewFolder = e.ViewFolder,
        DefaultVariantId = e.DefaultVariantId,
        RenderingStrategy = e.RenderingStrategy,
        Variants = e.Variants.Select(v => new ComponentVariantDto { Id = v.Id, Name = v.Name, Description = v.Description }).ToArray(),
        Capabilities = e.Capabilities.ToArray(),
        RequiredAssetDependencies = e.RequiredAssetDependencies.ToArray(),
        ValidationStatus = e.ValidationStatus,
        PreviewAvailable = e.PreviewAvailable,
        Registered = e.Registered,
        Notes = e.Notes,
    };
}

public sealed class ComponentCatalogResponse
{
    public required ComponentGroupDto[] Groups { get; init; }
    public required ComponentEntryDto[] Items { get; init; }
    public int Total { get; init; }
    public int RegisteredCount { get; init; }
    public int VariantCount { get; init; }
}

public sealed class ComponentGroupDto
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required string Icon { get; init; }
    public int SortOrder { get; init; }
    public int Count { get; init; }
}

public sealed class ComponentEntryDto
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required string Icon { get; init; }
    public required string RegistryCategory { get; init; }
    public required string PlaygroundGroup { get; init; }
    public required string[] Keywords { get; init; }
    public required string ContentElementAlias { get; init; }
    public required string SettingsElementAlias { get; init; }
    public required string ViewFolder { get; init; }
    public required string DefaultVariantId { get; init; }
    public required string RenderingStrategy { get; init; }
    public required ComponentVariantDto[] Variants { get; init; }
    public required string[] Capabilities { get; init; }
    public required string[] RequiredAssetDependencies { get; init; }
    public required string ValidationStatus { get; init; }
    public bool PreviewAvailable { get; init; }
    public bool Registered { get; init; }
    public string? Notes { get; init; }
}

public sealed class ComponentVariantDto
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
}
