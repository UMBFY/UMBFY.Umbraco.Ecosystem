using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Options;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class AdminTokenService : IAdminTokenService
{
    public const string OperatorIdClaimType = "admin_oid";
    public const string SecurityStampClaimType = "admin_sst";
    public const string RoleClaimType = "admin_role";

    private readonly EcosystemAdminOptions _options;

    public AdminTokenService(IOptions<EcosystemAdminOptions> options)
    {
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
    }

    public string CreateAccessToken(
        Guid operatorId,
        string email,
        OperatorRole role,
        string securityStamp,
        out DateTimeOffset expiresUtc)
    {
        EnsureSigningKey();
        ArgumentException.ThrowIfNullOrWhiteSpace(securityStamp);

        expiresUtc = DateTimeOffset.UtcNow.AddMinutes(Math.Clamp(_options.AccessTokenMinutes, 5, 120));
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.JwtSigningKey)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _options.JwtIssuer,
            audience: _options.JwtAudience,
            claims:
            [
                new Claim(OperatorIdClaimType, operatorId.ToString("D")),
                new Claim(JwtRegisteredClaimNames.Sub, operatorId.ToString("D")),
                new Claim(JwtRegisteredClaimNames.Email, email),
                new Claim(RoleClaimType, role.ToString()),
                new Claim(SecurityStampClaimType, securityStamp),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            ],
            notBefore: DateTime.UtcNow.AddMinutes(-1),
            expires: expiresUtc.UtcDateTime,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public bool TryValidateSecurityStamp(string? tokenSecurityStamp, string currentSecurityStamp) =>
        !string.IsNullOrWhiteSpace(tokenSecurityStamp)
        && !string.IsNullOrWhiteSpace(currentSecurityStamp)
        && string.Equals(tokenSecurityStamp, currentSecurityStamp, StringComparison.Ordinal);

    private void EnsureSigningKey()
    {
        if (string.IsNullOrWhiteSpace(_options.JwtSigningKey) || _options.JwtSigningKey.Length < 32)
        {
            throw new InvalidOperationException(
                "Ecosystem:Admin:JwtSigningKey must be configured with at least 32 characters.");
        }
    }
}
