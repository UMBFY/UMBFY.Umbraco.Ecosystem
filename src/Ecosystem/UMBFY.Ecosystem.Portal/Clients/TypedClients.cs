using UMBFY.Ecosystem.Portal.Models;

namespace UMBFY.Ecosystem.Portal.Clients;

public interface IAccountClient
{
    Task<RegisterResponseDto?> RegisterAsync(
        string email,
        string displayName,
        string password,
        string organizationName,
        CancellationToken cancellationToken = default);

    Task<AuthResponseDto?> LoginAsync(string email, string password, CancellationToken cancellationToken = default);

    Task VerifyEmailAsync(string email, string token, CancellationToken cancellationToken = default);

    Task ResendVerificationAsync(string email, CancellationToken cancellationToken = default);

    Task ForgotPasswordAsync(string email, CancellationToken cancellationToken = default);

    Task ResetPasswordAsync(string email, string token, string newPassword, CancellationToken cancellationToken = default);

    Task<AuthResponseDto?> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default);

    Task ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalAuthSessionDto>> ListSessionsAsync(CancellationToken cancellationToken = default);

    Task RevokeSessionAsync(Guid sessionId, CancellationToken cancellationToken = default);

    Task RevokeOtherSessionsAsync(Guid currentSessionId, CancellationToken cancellationToken = default);

    Task LogoutAsync(Guid? currentSessionId, CancellationToken cancellationToken = default);

    Task<PortalUserDto?> MeAsync(CancellationToken cancellationToken = default);
}

public sealed class AccountClient(IPortalApiClient api) : IAccountClient
{
    public Task<RegisterResponseDto?> RegisterAsync(
        string email,
        string displayName,
        string password,
        string organizationName,
        CancellationToken cancellationToken = default) =>
        api.RegisterAsync(email, displayName, password, organizationName, cancellationToken);

    public Task<AuthResponseDto?> LoginAsync(string email, string password, CancellationToken cancellationToken = default) =>
        api.LoginAsync(email, password, cancellationToken);

    public Task VerifyEmailAsync(string email, string token, CancellationToken cancellationToken = default) =>
        api.VerifyEmailAsync(email, token, cancellationToken);

    public Task ResendVerificationAsync(string email, CancellationToken cancellationToken = default) =>
        api.ResendVerificationAsync(email, cancellationToken);

    public Task ForgotPasswordAsync(string email, CancellationToken cancellationToken = default) =>
        api.ForgotPasswordAsync(email, cancellationToken);

    public Task ResetPasswordAsync(
        string email,
        string token,
        string newPassword,
        CancellationToken cancellationToken = default) =>
        api.ResetPasswordAsync(email, token, newPassword, cancellationToken);

    public Task<AuthResponseDto?> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default) =>
        api.RefreshAsync(refreshToken, cancellationToken);

    public Task ChangePasswordAsync(
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default) =>
        api.ChangePasswordAsync(currentPassword, newPassword, cancellationToken);

    public Task<IReadOnlyList<PortalAuthSessionDto>> ListSessionsAsync(CancellationToken cancellationToken = default) =>
        api.ListSessionsAsync(cancellationToken);

    public Task RevokeSessionAsync(Guid sessionId, CancellationToken cancellationToken = default) =>
        api.RevokeSessionAsync(sessionId, cancellationToken);

    public Task RevokeOtherSessionsAsync(Guid currentSessionId, CancellationToken cancellationToken = default) =>
        api.RevokeOtherSessionsAsync(currentSessionId, cancellationToken);

    public Task LogoutAsync(Guid? currentSessionId, CancellationToken cancellationToken = default) =>
        api.LogoutAsync(currentSessionId, cancellationToken);

    public Task<PortalUserDto?> MeAsync(CancellationToken cancellationToken = default) =>
        api.MeAsync(cancellationToken);
}

public interface IOrganizationClient
{
    Task<IReadOnlyList<PortalOrganizationDto>> ListAsync(CancellationToken cancellationToken = default);

    Task<PortalOrganizationDto?> GetAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalMemberDto>> ListMembersAsync(Guid organizationId, CancellationToken cancellationToken = default);
}

public sealed class OrganizationClient(IPortalApiClient api) : IOrganizationClient
{
    public Task<IReadOnlyList<PortalOrganizationDto>> ListAsync(CancellationToken cancellationToken = default) =>
        api.ListOrganizationsAsync(cancellationToken);

    public Task<PortalOrganizationDto?> GetAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        api.GetOrganizationAsync(organizationId, cancellationToken);

    public Task<IReadOnlyList<PortalMemberDto>> ListMembersAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        api.ListMembersAsync(organizationId, cancellationToken);
}

public interface IDashboardClient
{
    Task<PortalDashboardDto?> GetAsync(Guid organizationId, CancellationToken cancellationToken = default);
}

public sealed class DashboardClient(IPortalApiClient api) : IDashboardClient
{
    public Task<PortalDashboardDto?> GetAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        api.GetDashboardAsync(organizationId, cancellationToken);
}

public interface IInstallationClient
{
    Task<IReadOnlyList<PortalInstallationDto>> ListAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<PortalInstallationDto?> GetAsync(Guid organizationId, Guid installationId, CancellationToken cancellationToken = default);
}

public sealed class InstallationClient(IPortalApiClient api) : IInstallationClient
{
    public Task<IReadOnlyList<PortalInstallationDto>> ListAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        api.ListInstallationsAsync(organizationId, cancellationToken);

    public Task<PortalInstallationDto?> GetAsync(
        Guid organizationId,
        Guid installationId,
        CancellationToken cancellationToken = default) =>
        api.GetInstallationAsync(organizationId, installationId, cancellationToken);
}

public interface IPackageClient
{
    Task<IReadOnlyList<PortalPackageDto>> ListAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<PortalPackageDto?> GetAsync(Guid organizationId, string packageId, CancellationToken cancellationToken = default);
}

public sealed class PackageClient(IPortalApiClient api) : IPackageClient
{
    public Task<IReadOnlyList<PortalPackageDto>> ListAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        api.ListPackagesAsync(organizationId, cancellationToken);

    public Task<PortalPackageDto?> GetAsync(
        Guid organizationId,
        string packageId,
        CancellationToken cancellationToken = default) =>
        api.GetPackageAsync(organizationId, packageId, cancellationToken);
}

public interface ILicenseClient
{
    Task<IReadOnlyList<PortalLicenseDto>> ListAsync(Guid organizationId, string? status = null, CancellationToken cancellationToken = default);
}

public sealed class LicenseClient(IPortalApiClient api) : ILicenseClient
{
    public Task<IReadOnlyList<PortalLicenseDto>> ListAsync(
        Guid organizationId,
        string? status = null,
        CancellationToken cancellationToken = default) =>
        api.ListLicensesAsync(organizationId, status, cancellationToken);
}

public interface ISupportClient
{
    Task<IReadOnlyList<PortalSupportDto>> ListAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<PortalSupportDto?> GetAsync(Guid organizationId, Guid submissionId, CancellationToken cancellationToken = default);

    Task<PortalSupportDto?> CreateAsync(Guid organizationId, CreateSupportRequest request, CancellationToken cancellationToken = default);
}

public sealed class SupportClient(IPortalApiClient api) : ISupportClient
{
    public Task<IReadOnlyList<PortalSupportDto>> ListAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default) =>
        api.ListSupportAsync(organizationId, cancellationToken);

    public Task<PortalSupportDto?> GetAsync(
        Guid organizationId,
        Guid submissionId,
        CancellationToken cancellationToken = default) =>
        api.GetSupportAsync(organizationId, submissionId, cancellationToken);

    public Task<PortalSupportDto?> CreateAsync(
        Guid organizationId,
        CreateSupportRequest request,
        CancellationToken cancellationToken = default) =>
        api.CreateSupportAsync(organizationId, request, cancellationToken);
}
