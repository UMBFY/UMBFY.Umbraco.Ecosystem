namespace UMBFY.Umbraco.ContentStudio.Ai.OAuth;

public interface IAiOidcTokenValidator
{
    Task ValidateIdTokenAsync(
        string idToken,
        string metadataAddress,
        string expectedIssuer,
        string expectedAudience,
        string expectedNonce,
        CancellationToken cancellationToken = default);
}