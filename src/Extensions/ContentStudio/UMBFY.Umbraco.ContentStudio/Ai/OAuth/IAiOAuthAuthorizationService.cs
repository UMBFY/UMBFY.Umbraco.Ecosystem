using UMBFY.Umbraco.ContentStudio.Ai.Connections;

namespace UMBFY.Umbraco.ContentStudio.Ai.OAuth;

public interface IAiOAuthAuthorizationService
{
    Task<AiOAuthBeginResult> BeginAsync(AiOAuthBeginRequest request, Guid actorKey, CancellationToken cancellationToken = default);

    Task<AiConnectionView> CompleteCallbackAsync(AiOAuthCompleteRequest request, Guid actorKey, CancellationToken cancellationToken = default);

    Task<AiConnectionView> RefreshAsync(AiOAuthRefreshRequest request, Guid actorKey, CancellationToken cancellationToken = default);

    Task<AiConnectionView> DisconnectAsync(Guid connectionId, Guid actorKey, CancellationToken cancellationToken = default);
}