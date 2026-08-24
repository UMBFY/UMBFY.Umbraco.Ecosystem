using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace UMBFY.Umbraco.Web;

internal static class ChannelConnectionStrings
{
    public static void Apply(IConfigurationBuilder configuration, string contentRoot, string channel)
    {
        string path = Path.Combine(contentRoot, $"appsettings.Umbraco{channel}.json");
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Missing channel settings file for Umbraco {channel}.", path);
        }

        using FileStream stream = File.OpenRead(path);
        using JsonDocument document = JsonDocument.Parse(stream);
        if (!document.RootElement.TryGetProperty("ConnectionStrings", out JsonElement connectionStrings))
        {
            throw new InvalidOperationException($"appsettings.Umbraco{channel}.json must define ConnectionStrings.");
        }

        string? dsn = connectionStrings.GetProperty("umbracoDbDSN").GetString();
        string? provider = connectionStrings.GetProperty("umbracoDbDSN_ProviderName").GetString();
        if (string.IsNullOrWhiteSpace(dsn) || string.IsNullOrWhiteSpace(provider))
        {
            throw new InvalidOperationException(
                $"appsettings.Umbraco{channel}.json must define umbracoDbDSN and umbracoDbDSN_ProviderName.");
        }

        // Last wins over installer writes into appsettings.json / Development.json.
        configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:umbracoDbDSN"] = dsn,
            ["ConnectionStrings:umbracoDbDSN_ProviderName"] = provider,
        });
    }
}
