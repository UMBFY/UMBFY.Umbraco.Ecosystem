using UMBFY.Umbraco.ContentGuard.SafeDelete;

namespace UMBFY.Umbraco.ContentGuard.Licensing;

/// <summary>
/// Resolves what the configured policy actually does on this installation, once
/// licensing is taken into account.
///
/// Licensing downgrades, it never blocks. An unlicensed site keeps the free
/// behaviour — Safe Delete still warns, publishing still works — because refusing
/// a content operation to enforce a licence would break the customer's site
/// (REVIEW.md R-BEH-2, R-BEH-3, R-DATA-5).
///
/// One choke point, so no feature has to remember to ask.
/// </summary>
public interface IContentGuardEffectivePolicy
{
    /// <summary>
    /// The Safe Delete mode actually in force. Without
    /// <see cref="ContentGuardCapabilities.SafeDeleteEnforce"/>, a configured
    /// <c>RequireConfirmation</c> or <c>Block</c> degrades to <c>Warn</c>:
    /// the editor still sees what references the item, but is never refused.
    /// </summary>
    Task<SafeDeletePolicyMode> GetSafeDeleteModeAsync(
        SafeDeletePolicyMode configured,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether Publish Guard may evaluate at all. Unlicensed, it stands down
    /// entirely rather than reporting a result it is not entitled to produce —
    /// publishing is unaffected.
    /// </summary>
    Task<bool> IsPublishGuardEnabledAsync(bool configured, CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether multilingual dependency validation may run. Unlicensed, culture
    /// findings are simply not produced; nothing is blocked because of it.
    /// </summary>
    Task<bool> IsMultilingualValidationEnabledAsync(bool configured, CancellationToken cancellationToken = default);
}

public sealed class ContentGuardEffectivePolicy : IContentGuardEffectivePolicy
{
    private readonly IContentGuardEntitlements _entitlements;

    public ContentGuardEffectivePolicy(IContentGuardEntitlements entitlements)
    {
        _entitlements = entitlements ?? throw new ArgumentNullException(nameof(entitlements));
    }

    public async Task<SafeDeletePolicyMode> GetSafeDeleteModeAsync(
        SafeDeletePolicyMode configured,
        CancellationToken cancellationToken = default)
    {
        // Warn needs no entitlement, so there is nothing to downgrade to.
        if (configured == SafeDeletePolicyMode.Warn)
        {
            return SafeDeletePolicyMode.Warn;
        }

        var granted = await _entitlements
            .IsGrantedAsync(ContentGuardCapabilities.SafeDeleteEnforce, cancellationToken)
            .ConfigureAwait(false);

        return granted ? configured : SafeDeletePolicyMode.Warn;
    }

    public async Task<bool> IsPublishGuardEnabledAsync(
        bool configured,
        CancellationToken cancellationToken = default)
    {
        if (!configured)
        {
            return false;
        }

        return await _entitlements
            .IsGrantedAsync(ContentGuardCapabilities.PublishGuard, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<bool> IsMultilingualValidationEnabledAsync(
        bool configured,
        CancellationToken cancellationToken = default)
    {
        if (!configured)
        {
            return false;
        }

        return await _entitlements
            .IsGrantedAsync(ContentGuardCapabilities.MultilingualValidation, cancellationToken)
            .ConfigureAwait(false);
    }
}
