using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.ContentGuard.Dependencies.References;

namespace UMBFY.Umbraco.ContentGuard.DependencyInjection;

/// <summary>Public DI helpers for Content Guard reference-provider extensibility.</summary>
public static class ContentGuardReferenceServiceCollectionExtensions
{
    /// <summary>
    /// Registers a custom <see cref="IContentGuardReferenceProvider"/>.
    /// Prefer priorities &gt;= <see cref="ContentGuardReferencePriorities.Custom"/> so the provider
    /// can Completely own its property editor before built-in scanners/generic fallback run.
    /// </summary>
    public static IServiceCollection AddContentGuardReferenceProvider<TProvider>(this IServiceCollection services)
        where TProvider : class, IContentGuardReferenceProvider
    {
        services.AddSingleton<IContentGuardReferenceProvider, TProvider>();
        return services;
    }
}
