using System.Security.Cryptography;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: SignTestLicense <private-pem-path> <output-envelope-path>");
    return 1;
}

string privatePemPath = args[0];
string outputPath = args[1];
if (!File.Exists(privatePemPath))
{
    Console.Error.WriteLine("Private PEM was not found.");
    return 2;
}

using RSA rsa = RSA.Create();
rsa.ImportFromPem(File.ReadAllText(privatePemPath));

var payload = new SignedLicensePayload
{
    LicenseId = "docker-e2e-professional-20261024",
    ProductId = "UMBFY.Umbraco.EnvironmentManager",
    Edition = "Professional",
    OrganizationId = "umbfy-docker-e2e",
    CustomerId = "docker-e2e",
    Capabilities =
    [
        "EnvironmentManager.Dashboard",
        "EnvironmentManager.ConnectionDiagnostics",
        "EnvironmentManager.Snapshots",
        "EnvironmentManager.Compare",
        "EnvironmentManager.Drift.Basic",
        "Promotion.Plan.Create",
        "Promotion.Execute",
        "Bootstrap.Execute",
        "Verification.Execute",
        "Recovery.Execute",
        "EnvironmentManager.MultiEnvironment",
        "Approval.Advanced",
        "Cluster.Advanced",
    ],
    IssuedUtc = DateTimeOffset.UtcNow.AddMinutes(-1),
    ExpiresUtc = DateTimeOffset.UtcNow.AddDays(14),
    KeyId = "env14-test-2026",
    LicensedSiteAllowance = 3,
};

string envelope = RsaSignedLicenseValidator.CreateEnvelopeJson(payload, rsa, "env14-test-2026");
string fullOutput = Path.GetFullPath(outputPath);
Directory.CreateDirectory(Path.GetDirectoryName(fullOutput)!);
File.WriteAllText(fullOutput, envelope);
Console.WriteLine("Wrote signed Professional test envelope (14-day expiry, site allowance 3).");
return 0;
