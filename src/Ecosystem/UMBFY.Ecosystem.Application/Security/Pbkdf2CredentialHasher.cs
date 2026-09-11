using System.Security.Cryptography;
using System.Text;

namespace UMBFY.Ecosystem.Application.Security;

/// <summary>PBKDF2-HMAC-SHA256 credential hashing. Never stores plaintext.</summary>
public sealed class Pbkdf2CredentialHasher : ICredentialHasher
{
    private const int SaltSize = 16;
    private const int KeySize = 32;
    private const int Iterations = 100_000;

    public (string Hash, string Salt) Hash(string credential)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(credential);
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] hash = Derive(credential, salt);
        return (Convert.ToBase64String(hash), Convert.ToBase64String(salt));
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
            byte[] saltBytes = Convert.FromBase64String(salt);
            byte[] expected = Convert.FromBase64String(hash);
            byte[] actual = Derive(credential, saltBytes);
            return CryptographicOperations.FixedTimeEquals(expected, actual);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static byte[] Derive(string credential, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(credential),
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            KeySize);
}
