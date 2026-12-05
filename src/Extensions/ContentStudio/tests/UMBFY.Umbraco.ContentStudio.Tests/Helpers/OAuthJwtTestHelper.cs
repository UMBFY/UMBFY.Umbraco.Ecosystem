using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

internal sealed class OAuthJwtTestHelper
{
    public OAuthJwtTestHelper()
    {
        Rsa = RSA.Create(2048);
        SigningCredentials = new SigningCredentials(new RsaSecurityKey(Rsa), SecurityAlgorithms.RsaSha256);
        SigningKeys = [SigningCredentials.Key];
    }

    public RSA Rsa { get; }

    public SigningCredentials SigningCredentials { get; }

    public ICollection<SecurityKey> SigningKeys { get; }

    public OpenIdConnectConfiguration CreateConfiguration(string issuer)
    {
        var configuration = new OpenIdConnectConfiguration { Issuer = issuer };
        foreach (SecurityKey key in SigningKeys)
            configuration.SigningKeys.Add(key);
        return configuration;
    }

    public string CreateIdToken(
        string issuer,
        string audience,
        string nonce,
        string? subject = "user-123",
        DateTimeOffset? expires = null,
        SigningCredentials? credentials = null,
        string? algorithm = null)
    {
        var handler = new JwtSecurityTokenHandler();
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, subject ?? string.Empty),
            new("nonce", nonce),
        };

        if (algorithm is "none")
        {
            return CreateUnsignedToken(issuer, audience, nonce);
        }

        var token = new JwtSecurityToken(
            issuer,
            audience,
            claims,
            expires: (expires ?? DateTimeOffset.UtcNow.AddHours(1)).UtcDateTime,
            signingCredentials: credentials ?? SigningCredentials);
        return handler.WriteToken(token);
    }

    public string CreateIdTokenSignedWithOtherKey(string issuer, string audience, string nonce)
    {
        using RSA other = RSA.Create(2048);
        var otherCreds = new SigningCredentials(new RsaSecurityKey(other), SecurityAlgorithms.RsaSha256);
        return CreateIdToken(issuer, audience, nonce, credentials: otherCreds);
    }

    /// <summary>Adds a second RSA signing key (simulates JWKS rotation) and returns credentials for it.</summary>
    public SigningCredentials AddRotatedSigningKey()
    {
        RSA rotated = RSA.Create(2048);
        var key = new RsaSecurityKey(rotated) { KeyId = "rotated-key" };
        var credentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256);
        SigningKeys.Add(key);
        return credentials;
    }

    private static string CreateUnsignedToken(string issuer, string audience, string nonce)
    {
        var header = Base64UrlEncoder.Encode("{\"alg\":\"none\",\"typ\":\"JWT\"}");
        var payload = Base64UrlEncoder.Encode(
            $$"""{"iss":"{{issuer}}","aud":"{{audience}}","nonce":"{{nonce}}","sub":"user-123"}""");
        return $"{header}.{payload}.";
    }
}