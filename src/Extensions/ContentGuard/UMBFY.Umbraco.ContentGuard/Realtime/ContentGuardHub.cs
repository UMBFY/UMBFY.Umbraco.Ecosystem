using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace UMBFY.Umbraco.ContentGuard.Realtime;

/// <summary>
/// Receive-only hub for Content Guard invalidation. Clients connect for push hints and re-query APIs.
/// </summary>
[Authorize(Policy = "BackOfficeAccess")]
public sealed class ContentGuardHub : Hub
{
}
