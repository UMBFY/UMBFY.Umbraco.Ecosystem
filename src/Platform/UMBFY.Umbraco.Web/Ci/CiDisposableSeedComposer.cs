using Umbraco.Cms.Core.Composing;

namespace UMBFY.Umbraco.Web;

/// <summary>
/// Registers deterministic content seeding only for disposable CI processes.
/// </summary>
public sealed class CiDisposableSeedComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        if (!CiDisposableConfiguration.IsEnabled)
        {
            return;
        }

        builder.Services.AddTransient<CiDisposableSeedHandler>();
        builder.Services.AddHostedService<CiDisposableSeedHostedService>();
    }
}
