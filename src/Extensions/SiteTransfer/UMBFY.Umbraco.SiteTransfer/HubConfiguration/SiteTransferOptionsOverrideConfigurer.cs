using Microsoft.Extensions.Options;
using UMBFY.Umbraco.SiteTransfer.Configuration;
using UMBFY.Umbraco.Shared.Configuration;

namespace UMBFY.Umbraco.SiteTransfer.HubConfiguration;

public sealed class SiteTransferOptionsOverrideConfigurer : IConfigureOptions<SiteTransferOptions>
{
    private readonly UmbfyOptionsOverrideStore<SiteTransferOptions> _store;

    public SiteTransferOptionsOverrideConfigurer(UmbfyOptionsOverrideStore<SiteTransferOptions> store) =>
        _store = store;

    public void Configure(SiteTransferOptions options)
    {
        SiteTransferOptions? overlay = _store.Current;
        if (overlay is null)
        {
            return;
        }

        options.Enabled = overlay.Enabled;
    }
}
