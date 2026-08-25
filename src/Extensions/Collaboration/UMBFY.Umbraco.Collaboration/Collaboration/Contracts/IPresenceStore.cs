using UMBFY.Umbraco.Collaboration.Presence;

namespace UMBFY.Umbraco.Collaboration.Contracts;

public interface IPresenceStore
{
    Task<PresenceStatus?> GetAsync(PresenceContext context, CancellationToken cancellationToken = default);
}
