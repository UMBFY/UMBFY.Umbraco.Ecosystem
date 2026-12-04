using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.AI.Abstractions.Registration;

/// <summary>
/// Documented registration entry point for provider packages. Prefer this over assembly scanning.
/// </summary>
public static class ContentStudioAiServiceCollectionExtensions
{
    /// <summary>
    /// Registers <typeparamref name="TProvider"/> as an <see cref="IContentStudioAiProvider"/> (singleton enumerable).
    /// Capability interfaces are discovered by casting the provider instance; do not register vendor types into core DI.
    /// </summary>
    public static IServiceCollection AddContentStudioAiProvider<TProvider>(this IServiceCollection services)
        where TProvider : class, IContentStudioAiProvider
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IContentStudioAiProvider, TProvider>());
        return services;
    }
}
