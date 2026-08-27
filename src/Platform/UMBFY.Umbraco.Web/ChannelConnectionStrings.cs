namespace UMBFY.Umbraco.Web;

/// <summary>
/// SQLite DSNs are defined in code so the Umbraco installer cannot empty or overwrite them
/// via appsettings.json / channel JSON during a manual install.
/// </summary>
internal static class ChannelConnectionStrings
{
    public const string ProviderName = "Microsoft.Data.Sqlite";

    public static string DatabaseFileName(string channel) =>
        channel == "17" ? "Umbraco_v17.sqlite.db" : "Umbraco_v18.sqlite.db";

    public static string ConnectionString(string channel) =>
        $"Data Source=|DataDirectory|/{DatabaseFileName(channel)};Cache=Shared;Foreign Keys=True;Pooling=True";

    public static void Apply(IConfigurationBuilder configuration, string channel)
    {
        if (channel is not ("17" or "18"))
        {
            throw new ArgumentOutOfRangeException(nameof(channel), channel, "Channel must be 17 or 18.");
        }

        // Always last: wins over installer writes and empty channel JSON values.
        configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:umbracoDbDSN"] = ConnectionString(channel),
            ["ConnectionStrings:umbracoDbDSN_ProviderName"] = ProviderName,
        });
    }
}
