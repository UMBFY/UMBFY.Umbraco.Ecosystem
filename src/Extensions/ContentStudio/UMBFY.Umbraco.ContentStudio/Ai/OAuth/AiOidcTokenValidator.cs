using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace UMBFY.Umbraco.ContentStudio.Ai.OAuth;

public sealed class AiOidcTokenValidator : IAiOidcTokenValidator
{
    private static readonly string[] AllowedAlgorithms = ["RS256", "RS384", "RS512", "ES256"];

    private readonly IAiOidcConfigurationManager _configuration;
    private readonly IOptionsMonitor<ContentStudioAiOptions> _options;

    public AiOidcTokenValidator(IAiOidcConfigurationManager configuration, IOptionsMonitor<ContentStudioAiOptions> options)
    {
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public async Task ValidateIdTokenAsync(
        string idToken,
        string metadataAddress,
        string expectedIssuer,
        string expectedAudience,
        string expectedNonce,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(idToken))
            throw new AiOAuthAuthorizationException("The identity token is missing.");

        if (HasNoneAlgorithm(idToken))
            throw new AiOAuthAuthorizationException("The identity token uses a disallowed algorithm.");

        OpenIdConnectConfiguration configuration = await _configuration
            .GetConfigurationAsync(metadataAddress, cancellationToken)
            .ConfigureAwait(false);

        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        TimeSpan skew = _options.CurrentValue.OidcClockSkew;
        if (skew <= TimeSpan.Zero)
            skew = TimeSpan.FromMinutes(5);

        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = expectedIssuer,
            ValidateAudience = true,
            ValidAudience = expectedAudience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKeys = configuration.SigningKeys,
            ClockSkew = skew,
            RequireSignedTokens = true,
            RequireExpirationTime = true,
            ValidAlgorithms = AllowedAlgorithms,
        };

        try
        {
            handler.ValidateToken(idToken, parameters, out SecurityToken validated);
            if (validated is JwtSecurityToken jwt)
            {
                string sub = jwt.Subject ?? string.Empty;
                if (string.IsNullOrWhiteSpace(sub))
                    throw new AiOAuthAuthorizationException("The identity token subject is missing.");

                string nonce = jwt.Payload.TryGetValue("nonce", out object? nonceObj)
                    ? Convert.ToString(nonceObj, CultureInfo.InvariantCulture) ?? string.Empty
                    : string.Empty;
                if (!string.Equals(nonce, expectedNonce, StringComparison.Ordinal))
                    throw new AiOAuthAuthorizationException("The identity token nonce does not match.");
            }
        }
        catch (AiOAuthAuthorizationException)
        {
            throw;
        }
        catch (SecurityTokenException)
        {
            throw new AiOAuthAuthorizationException("The identity token is not trusted.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            throw new AiOAuthAuthorizationException("The identity token could not be validated.");
        }
    }

    private static bool HasNoneAlgorithm(string jwt)
    {
        string[] parts = jwt.Split('.');
        if (parts.Length < 1)
            return true;

        try
        {
            string headerJson = System.Text.Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(parts[0]));
            return headerJson.Contains("\"alg\":\"none\"", StringComparison.OrdinalIgnoreCase)
                || headerJson.Contains("\"alg\": \"none\"", StringComparison.OrdinalIgnoreCase);
        }
        catch (FormatException)
        {
            return true;
        }
    }
}