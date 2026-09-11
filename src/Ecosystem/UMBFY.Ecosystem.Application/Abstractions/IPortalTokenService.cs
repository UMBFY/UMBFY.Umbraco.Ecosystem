namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IPortalTokenService
{
    string CreateAccessToken(Guid userId, string email, out DateTimeOffset expiresUtc);
}
