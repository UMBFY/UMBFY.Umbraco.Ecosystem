using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.Inqivo.Persistence.Forms;
using UMBFY.Umbraco.Inqivo.Security;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Web.Common.Authorization;

namespace UMBFY.Umbraco.Inqivo.Api.Management;

/// <summary>Content-editor-only published form selection. A document/parent is a selector, not authority.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/inqivo/form-picker")]
[ApiExplorerSettings(GroupName = "UMBFY Inqivo")]
[Authorize(Policy = AuthorizationPolicies.BackOfficeAccess)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(8 * 1024)]
public sealed class InqivoFormPickerController(IServiceProvider services) : ManagementApiControllerBase
{
    private readonly FormPickerAccessResolver _access = services.GetRequiredService<FormPickerAccessResolver>();
    private readonly NPocoFormPickerStore _store = services.GetRequiredService<NPocoFormPickerStore>();

    [HttpPost("search")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> Search([FromBody] JsonElement body, CancellationToken ct)
    {
        if (!TryParse<PickerSearchRequest>(body, out var request) || request.Search.Length > 200 ||
            request.Search.Any(char.IsControl) || request.Page is < 1 or > 100_000 || request.PageSize is < 1 or > 25)
            return Invalid();
        var context = new FormPickerContext(request.DocumentKey, request.ParentKey);
        if (!context.IsValid) return Invalid();
        var access = await _access.ResolveAsync(context, ct);
        if (access is null) return Forbid();
        var page = _store.Search(access, request.Page, request.PageSize, request.Search);
        return await _access.ResolveAsync(context, ct) == access ? Ok(page) : Forbid();
    }

    [HttpPost("resolve")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> Resolve([FromBody] JsonElement body, CancellationToken ct)
    {
        if (!TryParse<PickerResolveRequest>(body, out var request) || request.FormId == Guid.Empty)
            return Invalid();
        var context = new FormPickerContext(request.DocumentKey, request.ParentKey);
        if (!context.IsValid) return Invalid();
        var access = await _access.ResolveAsync(context, ct);
        if (access is null) return Forbid();
        var item = _store.Resolve(access, request.FormId);
        if (await _access.ResolveAsync(context, ct) != access) return Forbid();
        return item is null ? NotFound(new FormErrorResponse("notFound", [])) : Ok(item);
    }

    private ObjectResult Invalid() => BadRequest(new FormErrorResponse("invalidRequest", []));

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 3,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    private static bool TryParse<T>(JsonElement body, [NotNullWhen(true)] out T? request) where T : class
    {
        request = null;
        if (body.ValueKind != JsonValueKind.Object ||
            body.EnumerateObject().Select(p => p.Name).Distinct(StringComparer.Ordinal).Count() != body.EnumerateObject().Count())
            return false;
        try { request = body.Deserialize<T>(Options); return request is not null; }
        catch (JsonException) { return false; }
    }

    private sealed record PickerSearchRequest(Guid? DocumentKey, Guid? ParentKey, string Search, int Page, int PageSize)
    {
        public override string ToString() => nameof(PickerSearchRequest);
    }
    private sealed record PickerResolveRequest(Guid? DocumentKey, Guid? ParentKey, Guid FormId);
}
