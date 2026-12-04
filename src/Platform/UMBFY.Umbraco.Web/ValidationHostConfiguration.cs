using System.Security.Cryptography.X509Certificates;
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
        // Optional local-only pilot overlay (gitignored). Prefer env vars for attestation secrets.
        configuration.AddJsonFile("appsettings.ContentStudioPilot.json", optional: true, reloadOnChange: true);
        configuration.AddEnvironmentVariables();

        // Docker / Kubernetes secrets: one file per setting, "__" in the file name for ":".
        string secretsDirectory = configuration["UMBFY_SECRETS_DIR"] ?? "/run/secrets";
        if (Directory.Exists(secretsDirectory))
        {
            configuration.AddKeyPerFile(secretsDirectory, optional: true, reloadOnChange: false);
        }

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
        string? configuredApplicationName = builder.Configuration["UMBFY:DataProtection:ApplicationName"];
        string applicationName = string.IsNullOrWhiteSpace(configuredApplicationName)
            ? "UMBFY.Umbraco.Web"
            : configuredApplicationName;

        IDataProtectionBuilder dataProtection = builder.Services.AddDataProtection()
            .PersistKeysToFileSystem(new DirectoryInfo(keysPath))
            .SetApplicationName(applicationName);

        // Encrypts the key ring at rest. Linux has no DPAPI, so without a certificate the keys are plain XML.
        string? certificatePath = builder.Configuration["UMBFY:DataProtection:CertificatePath"];
        if (!string.IsNullOrWhiteSpace(certificatePath))
        {
            dataProtection.ProtectKeysWithCertificate(X509CertificateLoader.LoadPkcs12FromFile(
                certificatePath,
                builder.Configuration["UMBFY:DataProtection:CertificatePassword"],
                X509KeyStorageFlags.EphemeralKeySet));
        }
    }
}
