using System.Reflection;
using Microsoft.Extensions.Hosting;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;

namespace UMBFY.Umbraco.EnvironmentManager.Licensing;

/// <summary>Trusted public keys for signed license verification. Private keys are never shipped.</summary>
public static class EnvironmentManagerTrustedKeys
{
    public const string TestKeyId = "env14-test-2026";

    /// <summary>
    /// The test key's private half is in source control, so it is trusted only in Development, or in a
    /// non-production environment that opts in with <c>TrustTestLicenseKey</c>. Never in Production.
    /// </summary>
    public static bool ShouldTrustTestKey(IHostEnvironment environment, bool trustTestLicenseKey)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return !environment.IsProduction() && (environment.IsDevelopment() || trustTestLicenseKey);
    }

    public static IReadOnlyList<TrustedPublicKey> Load(bool includeTestKey)
    {
        var keys = new List<TrustedPublicKey>();
        string? testPem = includeTestKey ? TryReadEmbedded() ?? TryReadAdjacent("env14-public-test.pem") : null;
        if (!string.IsNullOrWhiteSpace(testPem))
        {
            keys.Add(new TrustedPublicKey(TestKeyId, testPem));
        }

        return keys;
    }

    private static string? TryReadEmbedded()
    {
        Assembly asm = typeof(EnvironmentManagerTrustedKeys).Assembly;
        const string name = "UMBFY.Umbraco.EnvironmentManager.Licensing.env14-public-test.pem";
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
