using Microsoft.AspNetCore.DataProtection;

namespace UMBFY.Umbraco.Web;

/// <summary>
/// Channel JSON is loaded after the default host configuration. Environment variables and
/// command-line arguments are applied again so a Docker host can override the Windows URL
/// without editing the shared channel file.
/// </summary>
internal static class ValidationHostConfiguration
{
    public static void ApplyChannelFiles(ConfigurationManager configuration, string channel, string[] args)
    {
        configuration.AddJsonFile($"appsettings.Umbraco{channel}.json", optional: true, reloadOnChange: true);
        configuration.AddJsonFile($"appsettings.Umbraco{channel}.local.json", optional: true, reloadOnChange: true);
        configuration.AddEnvironmentVariables();
        if (args.Length > 0)
        {
            configuration.AddCommandLine(args);
        }
    }

    public static void UseConfiguredDataProtection(WebApplicationBuilder builder)
    {
        string? keysPath = builder.Configuration["UMBFY:DataProtection:KeysPath"];
        if (string.IsNullOrWhiteSpace(keysPath))
        {
            return;
        }

        Directory.CreateDirectory(keysPath);
        builder.Services.AddDataProtection()
            .PersistKeysToFileSystem(new DirectoryInfo(keysPath))
            .SetApplicationName("UMBFY.Umbraco.Web");
    }
}
