using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Ai.Connections;

/// <summary>
/// Core-owned AI connection management (ADR-0027 §5). Responses are masked; credentials are write-only and decrypted
/// only inside <see cref="ResolveForOutboundAsync"/> after every policy precondition has passed.
/// </summary>
public interface IAiConnectionService
{
    Task<IReadOnlyList<AiConnectionView>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Installation-wide connections plus site-scoped ones whose site root <paramref name="user"/> may browse.</summary>
    Task<IReadOnlyList<AiConnectionView>> ListAuthorizedAsync(IUser user, CancellationToken cancellationToken = default);

    Task<AiConnectionView?> GetAsync(Guid id, Guid? actingUserKey = null, CancellationToken cancellationToken = default);

    Task<AiConnectionView> CreateAsync(AiConnectionWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default);

    Task<AiConnectionView> UpdateAsync(
        Guid id,
        AiConnectionWriteRequest request,
        Guid actorKey,
        CancellationToken cancellationToken = default);

    Task<AiConnectionView> SetEnabledAsync(
        Guid id,
        bool enabled,
        int expectedRevision,
        Guid actorKey,
        CancellationToken cancellationToken = default);

    Task<AiConnectionView> ReplaceCredentialAsync(
        Guid id,
        AiCredentialWriteRequest request,
        Guid actorKey,
        CancellationToken cancellationToken = default);

    Task<AiConnectionView> DeleteCredentialAsync(
        Guid id,
        int expectedRevision,
        Guid actorKey,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks connections whose provider package is no longer installed as
    /// <see cref="AiConnectionStatus.UnavailableMissingProvider"/> (and clears the mark when it returns). Never switches a
    /// connection to another provider.
    /// </summary>
    Task<int> ReconcileProviderAvailabilityAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Decrypts the credential in memory for one authorised outbound operation. Throws
    /// <see cref="AiConnectionPolicyException"/> before decryption when any precondition fails. The result has the
    /// <paramref name="model"/> of the job, which the connection must allow; without one it has the connection's own.
    /// </summary>
    Task<AiResolvedConnection> ResolveForOutboundAsync(
        Guid id,
        AiOutboundPurpose purpose,
        Guid siteRootKey,
        Guid? actingUserKey = null,
        AiModelUse? model = null,
        CancellationToken cancellationToken = default);

    /// <summary>Runs the provider's connection test. Sends no authored content.</summary>
    Task<AiConnectionTestResult> TestAsync(Guid id, Guid actorKey, CancellationToken cancellationToken = default);

    /// <summary>Lists models through the provider's catalog. Sends no authored content.</summary>
    Task<AiModelDiscoveryResult> DiscoverModelsAsync(Guid id, Guid actorKey, CancellationToken cancellationToken = default);
}
