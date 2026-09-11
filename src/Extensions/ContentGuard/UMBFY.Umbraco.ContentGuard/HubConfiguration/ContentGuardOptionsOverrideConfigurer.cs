using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentGuard.Configuration;
using UMBFY.Umbraco.Shared.Configuration;

namespace UMBFY.Umbraco.ContentGuard.HubConfiguration;

public sealed class ContentGuardOptionsOverrideConfigurer : IConfigureOptions<ContentGuardOptions>
{
    private readonly UmbfyOptionsOverrideStore<ContentGuardOptions> _store;

    public ContentGuardOptionsOverrideConfigurer(UmbfyOptionsOverrideStore<ContentGuardOptions> store) =>
        _store = store;

    public void Configure(ContentGuardOptions options)
    {
        ContentGuardOptions? overlay = _store.Current;
        if (overlay is null)
        {
            return;
        }

        options.Enabled = overlay.Enabled;
        options.SafeDelete = overlay.SafeDelete;
        options.PublishGuard = overlay.PublishGuard;
        options.MultilingualValidation = overlay.MultilingualValidation;
    }
}
