using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Helpers;

/// <summary>
/// Options helpers for tests. Production code consumes <see cref="IOptionsMonitor{TOptions}" />
/// so backoffice settings saves apply without a restart; tests use a fixed-value monitor.
/// </summary>
internal static class TestOptions
{
    internal static IOptionsMonitor<EnvironmentManagerOptions> EnvironmentManagerOptionsFor(
        EnvironmentManagerOptions options) =>
        new StaticOptionsMonitor<EnvironmentManagerOptions>(options);
}
