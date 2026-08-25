using System.Text.Json;

namespace UMBFY.Umbraco.Web;

/// <summary>
/// Loads ConnectionStrings from appsettings.Umbraco{channel}.json and applies them last
/// so installer writes into appsettings.json cannot stick. Edit the channel file to use
/// SQLite or SQL Server.
/// </summary>
internal static class ChannelConnectionStrings
{
    public static void Apply(IConfigurationBuilder configuration, string contentRoot, string channel)
    {
        if (channel is not ("17" or "18"))
        {
            throw new ArgumentOutOfRangeException(nameof(channel), channel, "Channel must be 17 or 18.");
        }

        string path = Path.Combine(contentRoot, $"appsettings.Umbraco{channel}.json");
        if (!File.Exists(path))
        {
            throw new FileNotFoundException(
                $"Missing {Path.GetFileName(path)}. Create it with ConnectionStrings:umbracoDbDSN and umbracoDbDSN_ProviderName.",
                path);
        }

        using FileStream stream = File.OpenRead(path);
        using JsonDocument document = JsonDocument.Parse(stream);
        if (!document.RootElement.TryGetProperty("ConnectionStrings", out JsonElement connectionStrings))
        {
            throw new InvalidOperationException(
                $"{Path.GetFileName(path)} must define a ConnectionStrings section (SQLite or SQL Server).");
        }

        string? dsn = ReadString(connectionStrings, "umbracoDbDSN");
        string? provider = ReadString(connectionStrings, "umbracoDbDSN_ProviderName");
        if (string.IsNullOrWhiteSpace(dsn) || string.IsNullOrWhiteSpace(provider))
        {
            throw new InvalidOperationException(
                $"{Path.GetFileName(path)} must set non-empty umbracoDbDSN and umbracoDbDSN_ProviderName. " +
                "Do not clear these in the installer — edit this channel file instead.");
        }

        // Last wins over installer writes into appsettings.json / Development.json.
        configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:umbracoDbDSN"] = dsn,
            ["ConnectionStrings:umbracoDbDSN_ProviderName"] = provider,
        });
    }

    private static string? ReadString(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out JsonElement value) ? value.GetString() : null;
}
