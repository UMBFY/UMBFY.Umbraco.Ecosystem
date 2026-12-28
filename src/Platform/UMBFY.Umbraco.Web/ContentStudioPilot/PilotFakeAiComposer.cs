using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Registration;
using Umbraco.Cms.Core.Composing;

namespace UMBFY.Umbraco.Web.ContentStudioPilot;

/// <summary>
/// Registers <see cref="PilotFakeAiProvider"/> only when the pilot env gate is set.
/// Never default-on: production and pack/publish hosts omit <c>CONTENT_STUDIO_PILOT_FAKE_AI</c>.
/// </summary>
public sealed class PilotFakeAiComposer : IComposer
{
    public const string EnvFlag = "CONTENT_STUDIO_PILOT_FAKE_AI";

    public void Compose(IUmbracoBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        if (!IsEnabled())
            return;

        builder.Services.AddContentStudioAiProvider<PilotFakeAiProvider>();
    }

    internal static bool IsEnabled()
    {
        string? value = Environment.GetEnvironmentVariable(EnvFlag);
        return string.Equals(value, "1", StringComparison.Ordinal)
               || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
               || string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase);
    }
}
