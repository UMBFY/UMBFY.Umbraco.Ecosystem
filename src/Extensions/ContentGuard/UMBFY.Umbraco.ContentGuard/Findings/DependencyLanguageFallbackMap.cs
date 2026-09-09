using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.ContentGuard.Findings;

/// <summary>
/// Reads Umbraco language FallbackIsoCode configuration. No custom fallback invention.
/// </summary>
public interface IDependencyLanguageFallbackMap
{
    Task<IReadOnlyDictionary<string, string?>> GetFallbackMapAsync(
        CancellationToken cancellationToken = default);
}

public sealed class DependencyLanguageFallbackMap : IDependencyLanguageFallbackMap
{
    private readonly ILanguageService _languageService;

    public DependencyLanguageFallbackMap(ILanguageService languageService)
    {
        _languageService = languageService;
    }

    public async Task<IReadOnlyDictionary<string, string?>> GetFallbackMapAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var languages = await _languageService.GetAllAsync().ConfigureAwait(false);
        var map = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var language in languages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(language.IsoCode))
                continue;
            map[language.IsoCode] = string.IsNullOrWhiteSpace(language.FallbackIsoCode)
                ? null
                : language.FallbackIsoCode;
        }

        return map;
    }
}

/// <summary>
/// Test/disabled double that reports no configured language fallbacks.
/// </summary>
public sealed class EmptyDependencyLanguageFallbackMap : IDependencyLanguageFallbackMap
{
    public static EmptyDependencyLanguageFallbackMap Instance { get; } = new();

    public Task<IReadOnlyDictionary<string, string?>> GetFallbackMapAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<string, string?>>(
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase));
}
