namespace UMBFY.Umbraco.Hub.Api.Models;

/// <summary>
/// What the UMBFY header app needs to list everything that wants a person: the packages with their update and licence
/// state, and whether the account is connected. Built from local caches only.
/// </summary>
public sealed class HubNotificationsResponseModel
{
    public required IReadOnlyList<HubPackageResponseModel> Packages { get; init; }

    /// <summary>The installation holds account credentials (checked locally; the portal is not asked).</summary>
    public bool IsConnected { get; init; }

    /// <summary>The site is not connected and this user may connect it.</summary>
    public bool CanConnect { get; init; }

    public bool IsDevelopmentHost { get; init; }

    public string? PortalBaseUrl { get; init; }

    public DateTimeOffset GeneratedUtc { get; init; }
}
