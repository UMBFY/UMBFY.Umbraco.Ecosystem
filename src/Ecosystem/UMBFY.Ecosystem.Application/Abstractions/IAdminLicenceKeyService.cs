using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Abstractions;

/// <summary>Issues offline licence keys (domain licences) signed with the UMBFY licence signing key.</summary>
public interface IAdminLicenceKeyService
{
    Task<AdminLicenceKeysDto> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Signs and records a key. <see cref="ArgumentException"/> for invalid input, <see cref="InvalidOperationException"/> when signing is not configured.</summary>
    Task<AdminIssuedLicenceKeyDto> IssueAsync(
        Guid operatorId,
        string operatorEmail,
        IssueAdminLicenceKeyRequest request,
        CancellationToken cancellationToken = default);
}
