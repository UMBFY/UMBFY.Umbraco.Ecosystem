using System.Text.Json;
using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.Inqivo.Persistence.Leads;

namespace UMBFY.Umbraco.Inqivo.Api.Management;

public sealed partial class InqivoLeadsController
{
    [HttpPost("{root:guid}/privacy/lookup")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> PrivacyLookup(Guid root, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!LeadManagementMapper.TryParse<LeadPrivacyQuery>(body, out var request) || !request.IsValid())
            return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        return Reply(await _management.ExecutePrivacyAsync(root, access => _store.LookupPrivacy(access, request), ct), value => value);
    }
}
