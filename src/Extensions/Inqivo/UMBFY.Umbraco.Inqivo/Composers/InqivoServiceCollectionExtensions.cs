using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UMBFY.Umbraco.Inqivo.HubDiagnostics;
using UMBFY.Umbraco.Inqivo.HubRegistration;
using UMBFY.Umbraco.Shared.DependencyInjection;

namespace UMBFY.Umbraco.Inqivo.Composers;

internal static class InqivoServiceCollectionExtensions
{
    internal static IServiceCollection AddInqivoFoundation(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Preserve host registrations and allow repeated composition without duplicate Hub descriptors.
        services.TryAddSingleton<IInqivoModule, InqivoModule>();
        services.AddUmbfyPackage<InqivoUmbfyPackage>();
        services.AddUmbfyPackageDiagnosticsProvider<InqivoDiagnosticsProvider>();

        return services;
    }
}
