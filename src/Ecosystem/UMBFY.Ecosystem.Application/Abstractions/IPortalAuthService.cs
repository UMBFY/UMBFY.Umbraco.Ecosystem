using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IPortalAuthService
{
    Task<PortalAuthResult> RegisterAsync(PortalRegisterRequest request, CancellationToken cancellationToken = default);

    Task<PortalAuthResult?> LoginAsync(PortalLoginRequest request, CancellationToken cancellationToken = default);

    Task<PortalUserDto?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default);
}
