using System.Reflection;
using Microsoft.Extensions.Hosting;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;

namespace UMBFY.Umbraco.EnvironmentManager.Licensing;

/// <summary>Trusted public keys for signed license verification. Private keys are never shipped.</summary>
public static class EnvironmentManagerTrustedKeys
{
    public const string TestKeyId = "env14-test-2026";

    /// <summary>
    /// Key id for the production signing key. Its private half lives in Azure Key Vault and is
    /// never in this repository; only the public half ships, embedded beside the test key.
    /// </summary>
    public const string ProductionKeyId = "env14-2026";

    /// <summary>
    /// The test key's private half is in source control, so it is trusted only in Development, or in a
    /// non-production environment that opts in with <c>TrustTestLicenseKey</c>. Never in Production.
    /// </summary>
    public static bool ShouldTrustTestKey(IHostEnvironment environment, bool trustTestLicenseKey)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return !environment.IsProduction() && (environment.IsDevelopment() || trustTestLicenseKey);
    }

    /// <summary>
    /// Builds the trusted key set: the production key when the package ships one, any keys the
    /// installation configured, and the repository test key only where it is allowed.
    ///
    /// Returning an empty set means no licence of any kind can be verified, which is why the
    /// caller is expected to say so rather than fail silently - see <see cref="DescribeEmpty"/>.
    /// </summary>
    public static IReadOnlyList<TrustedPublicKey> Load(
        bool includeTestKey,
        IEnumerable<LicenseSigningKeyOptions>? configuredKeys = null)
    {
        var keys = new List<TrustedPublicKey>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Production key, if this build carries one.
        string? productionPem = TryReadEmbedded(ProductionResourceName) ?? TryReadAdjacent(ProductionFileName);
        if (!string.IsNullOrWhiteSpace(productionPem) && seen.Add(ProductionKeyId))
        {
            keys.Add(new TrustedPublicKey(ProductionKeyId, productionPem));
        }

        // Configured keys, so a rotation does not wait on a package release.
        foreach (LicenseSigningKeyOptions configured in configuredKeys ?? [])
        {
            if (configured is null
                || string.IsNullOrWhiteSpace(configured.KeyId)
                || string.IsNullOrWhiteSpace(configured.PublicKeyPem))
            {
                continue;
            }

            // A private key in configuration is a mistake worth refusing outright rather than
            // quietly trusting.
            if (configured.PublicKeyPem.Contains("PRIVATE KEY", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Licence signing key '{configured.KeyId}' is a PRIVATE key. Configure the public half only.");
            }

            if (seen.Add(configured.KeyId))
            {
                keys.Add(new TrustedPublicKey(configured.KeyId.Trim(), configured.PublicKeyPem));
            }
        }

        // Test key last, and only where it is permitted.
        string? testPem = includeTestKey ? TryReadEmbedded(TestResourceName) ?? TryReadAdjacent(TestFileName) : null;
        if (!string.IsNullOrWhiteSpace(testPem) && seen.Add(TestKeyId))
        {
            keys.Add(new TrustedPublicKey(TestKeyId, testPem));
        }

        return keys;
    }

    /// <summary>
    /// Explains an empty trusted set, for the caller to log. Without a trusted key, activation of
    /// any real licence fails, and the cause is otherwise invisible.
    /// </summary>
    public static string DescribeEmpty(bool includeTestKey) =>
        includeTestKey
            ? "Environment Manager has no trusted licence signing keys: no production key is embedded in this build "
              + "and none is configured. Signed licence activation will fail. Configure "
              + "UMBFY:EnvironmentManager:LicenseSigningKeys with the public key."
            : "Environment Manager has no trusted licence signing keys. The repository test key is not trusted here, "
              + "no production key is embedded in this build, and none is configured. Signed licence activation will "
              + "fail. Configure UMBFY:EnvironmentManager:LicenseSigningKeys with the public key.";

    private const string TestFileName = "env14-public-test.pem";
    private const string TestResourceName = "UMBFY.Umbraco.EnvironmentManager.Licensing.env14-public-test.pem";
    private const string ProductionFileName = "env14-public.pem";
    private const string ProductionResourceName = "UMBFY.Umbraco.EnvironmentManager.Licensing.env14-public.pem";

    private static string? TryReadEmbedded(string name)
    {
        Assembly asm = typeof(EnvironmentManagerTrustedKeys).Assembly;
        using Stream? stream = asm.GetManifestResourceStream(name);
        if (stream is null)
        {
            return null;
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static string? TryReadAdjacent(string fileName)
    {
        string? asmDir = Path.GetDirectoryName(typeof(EnvironmentManagerTrustedKeys).Assembly.Location);
        if (asmDir is not null)
        {
            string near = Path.Combine(asmDir, "Licensing", fileName);
            if (File.Exists(near))
            {
                return File.ReadAllText(near);
            }
        }

        return null;
    }
}
