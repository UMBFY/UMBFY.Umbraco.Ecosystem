namespace UMBFY.Ecosystem.Application.Security;

public interface ICredentialHasher
{
    (string Hash, string Salt) Hash(string credential);

    bool Verify(string credential, string hash, string salt);
}
