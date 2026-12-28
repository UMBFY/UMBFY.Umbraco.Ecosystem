using UMBFY.Umbraco.ContentGuard.Licensing;
using UMBFY.Umbraco.ContentGuard.SafeDelete;

namespace UMBFY.Umbraco.ContentGuard.Tests.Licensing;

/// <summary>
/// Effective policy for tests about behaviour other than licensing: returns the
/// configured value unchanged, i.e. a fully licensed installation.
///
/// Use <see cref="Unlicensed"/> to assert the free-tier degradation instead.
/// </summary>
internal sealed class TestEffectivePolicy : IContentGuardEffectivePolicy
{
    private readonly bool _licensed;

    private TestEffectivePolicy(bool licensed) => _licensed = licensed;

    public static TestEffectivePolicy Licensed { get; } = new(licensed: true);

    public static TestEffectivePolicy Unlicensed { get; } = new(licensed: false);

    public Task<SafeDeletePolicyMode> GetSafeDeleteModeAsync(
        SafeDeletePolicyMode configured,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(_licensed ? configured : SafeDeletePolicyMode.Warn);

    public Task<bool> IsPublishGuardEnabledAsync(bool configured, CancellationToken cancellationToken = default) =>
        Task.FromResult(configured && _licensed);

    public Task<bool> IsMultilingualValidationEnabledAsync(
        bool configured,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(configured && _licensed);
}
