using Microsoft.Extensions.Options;
using UMBFY.Umbraco.SiteTransfer.Configuration;

namespace UMBFY.Umbraco.SiteTransfer.Tests.Helpers;

/// <summary>
/// Options helpers for tests. Production code consumes <see cref="IOptionsMonitor{TOptions}" />
/// so backoffice settings saves apply without a restart; tests use a fixed-value monitor.
/// </summary>
internal static class TestOptions
{
    internal static IOptionsMonitor<SiteTransferOptions> SiteTransferOptionsFor(
        SiteTransferOptions options) =>
        new StaticOptionsMonitor<SiteTransferOptions>(options);
}
