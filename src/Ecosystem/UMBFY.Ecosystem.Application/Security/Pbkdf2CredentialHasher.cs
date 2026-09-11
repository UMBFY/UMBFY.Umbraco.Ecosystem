using System.Security.Cryptography;
using System.Text;

namespace UMBFY.Ecosystem.Application.Security;

/// <summary>
/// Versioned PBKDF2-HMAC-SHA256 credential hashing.
/// Hash format: <c>v{n}.{base64}</c>. Legacy unversioned hashes use v1 parameters.
/// </summary>
public sealed class Pbkdf2CredentialHasher : ICredentialHasher
{
    public const int CurrentVersion = 2;
    private const int SaltSize = 16;
    private const int KeySize = 32;
    private const int V1Iterations = 100_000;
    private const int V2Iterations = 210_000;

    public (string Hash, string Salt) Hash(string credential)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(credential);
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] hash = Derive(credential, salt, V2Iterations);
        return ($"v{CurrentVersion}.{Convert.ToBase64String(hash)}", Convert.ToBase64String(salt));
    }

    public bool Verify(string credential, string hash, string salt)
    {
        if (string.IsNullOrWhiteSpace(credential)
            || string.IsNullOrWhiteSpace(hash)
            || string.IsNullOrWhiteSpace(salt))
        {
            return false;
        }

        try
        {
            (int version, byte[] expected) = ParseHash(hash);
            int iterations = IterationsFor(version);
            byte[] saltBytes = Convert.FromBase64String(salt);
            byte[] actual = Derive(credential, saltBytes, iterations);
            if (expected.Length != actual.Length)
            {
                return false;
            }

            return CryptographicOperations.FixedTimeEquals(expected, actual);
        }
        catch (FormatException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    public bool NeedsRehash(string hash)
    {
        if (string.IsNullOrWhiteSpace(hash))
        {
            return true;
        }

        try
        {
            (int version, _) = ParseHash(hash);
            return version < CurrentVersion;
        }
        catch (FormatException)
        {
            return true;
        }
    }

    private static (int Version, byte[] HashBytes) ParseHash(string hash)
    {
        if (hash.StartsWith("v", StringComparison.Ordinal) && hash.Contains('.'))
        {
            int dot = hash.IndexOf('.');
            string versionPart = hash[1..dot];
            if (!int.TryParse(versionPart, out int version) || version < 1)
            {
                throw new FormatException("Invalid credential hash version.");
            }

            return (version, Convert.FromBase64String(hash[(dot + 1)..]));
        }

        // Legacy unversioned hashes from HUB-04/HUB-05.
        return (1, Convert.FromBase64String(hash));
    }

    private static int IterationsFor(int version) => version switch
    {
        1 => V1Iterations,
        _ => V2Iterations,
    };

    private static byte[] Derive(string credential, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(credential),
            salt,
            iterations,
            HashAlgorithmName.SHA256,
            KeySize);
}
