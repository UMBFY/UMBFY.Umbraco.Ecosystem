using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Shared.Configuration;

namespace UMBFY.Umbraco.MediaOrder.HubConfiguration;

public sealed class MediaOrderOptionsOverrideConfigurer : IConfigureOptions<MediaOrderOptions>
{
    private readonly UmbfyOptionsOverrideStore<MediaOrderOptions> _store;

    public MediaOrderOptionsOverrideConfigurer(UmbfyOptionsOverrideStore<MediaOrderOptions> store) =>
        _store = store;

    public void Configure(MediaOrderOptions options)
    {
        MediaOrderOptions? overlay = _store.Current;
        if (overlay is null)
        {
            return;
        }

        options.DefaultSortField = overlay.DefaultSortField;
        options.DefaultSortDirection = overlay.DefaultSortDirection;
        options.RememberUserChoice = overlay.RememberUserChoice;
        options.MaxPageSize = overlay.MaxPageSize;
    }
}
