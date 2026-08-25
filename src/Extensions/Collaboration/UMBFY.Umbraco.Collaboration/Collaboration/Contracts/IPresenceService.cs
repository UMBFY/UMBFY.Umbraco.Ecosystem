using UMBFY.Umbraco.Collaboration.Presence;

namespace UMBFY.Umbraco.Collaboration.Contracts;

public interface IPresenceService
{
    Task<PresenceStatus?> GetCurrentAsync(CancellationToken cancellationToken = default);
}
