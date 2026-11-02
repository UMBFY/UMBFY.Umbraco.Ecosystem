using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.Shared.Configuration;

namespace UMBFY.Umbraco.EnvironmentManager.HubConfiguration;

public sealed class EnvironmentManagerOptionsOverrideConfigurer : IConfigureOptions<EnvironmentManagerOptions>
{
    private readonly UmbfyOptionsOverrideStore<EnvironmentManagerOptions> _store;

    public EnvironmentManagerOptionsOverrideConfigurer(UmbfyOptionsOverrideStore<EnvironmentManagerOptions> store) =>
        _store = store;

    public void Configure(EnvironmentManagerOptions options)
    {
        EnvironmentManagerOptions? overlay = _store.Current;
        if (overlay is null)
        {
            return;
        }

        options.Enabled = overlay.Enabled;
    }
}
