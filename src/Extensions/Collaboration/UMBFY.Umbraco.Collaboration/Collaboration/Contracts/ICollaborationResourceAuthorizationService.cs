using UMBFY.Umbraco.Collaboration.Resources;

namespace UMBFY.Umbraco.Collaboration.Contracts;

/// <summary>
/// Umbraco-permission gate for Collaboration resource operations (COL-09).
/// Does not grant new rights — only asks Umbraco whether the user may access the resource.
/// </summary>
public interface ICollaborationResourceAuthorizationService
{
    /// <summary>
    /// Returns true when <paramref name="userKey"/> is authorized to browse the resource.
    /// Fail-closed on unknown users, unsupported types, or authorization failures.
    /// </summary>
    Task<bool> CanAccessAsync(
        string userKey,
        CollaborationResource resource,
        CancellationToken cancellationToken = default);
}
