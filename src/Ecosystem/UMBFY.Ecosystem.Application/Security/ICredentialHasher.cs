namespace UMBFY.Ecosystem.Application.Security;

public interface ICredentialHasher
{
    (string Hash, string Salt) Hash(string credential);

    bool Verify(string credential, string hash, string salt);

    /// <summary>True when a verified hash should be upgraded to the current algorithm parameters.</summary>
    bool NeedsRehash(string hash);
}
