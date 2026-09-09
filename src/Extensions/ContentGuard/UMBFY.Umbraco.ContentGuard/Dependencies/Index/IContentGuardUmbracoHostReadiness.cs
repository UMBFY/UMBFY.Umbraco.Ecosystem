using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index;

/// <summary>
/// Reports whether Umbraco core is ready for Content Guard package migrations and index bootstrap.
/// </summary>
public interface IContentGuardUmbracoHostReadiness
{
    /// <summary>
    /// True only when Umbraco is at <see cref="RuntimeLevel.Run"/> (core install/migrations complete).
    /// </summary>
    bool IsReadyForPackageInitialization { get; }

    RuntimeLevel Level { get; }
}

/// <summary>
/// Default readiness based on Umbraco <see cref="IRuntimeState"/>.
/// </summary>
public sealed class ContentGuardUmbracoHostReadiness : IContentGuardUmbracoHostReadiness
{
    private readonly IRuntimeState _runtimeState;

    public ContentGuardUmbracoHostReadiness(IRuntimeState runtimeState)
    {
        _runtimeState = runtimeState;
    }

    public RuntimeLevel Level => _runtimeState.Level;

    public bool IsReadyForPackageInitialization => _runtimeState.Level == RuntimeLevel.Run;
}
