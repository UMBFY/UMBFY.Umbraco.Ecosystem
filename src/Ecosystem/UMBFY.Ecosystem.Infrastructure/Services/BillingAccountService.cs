using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Commerce;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class BillingAccountService : IBillingAccountService
{
    private readonly EcosystemDbContext _db;
    private readonly IPortalAuthorizationService _authz;

    public BillingAccountService(EcosystemDbContext db, IPortalAuthorizationService authz)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _authz = authz ?? throw new ArgumentNullException(nameof(authz));
    }

    public async Task<BillingAccountDto> GetOrCreateAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        BillingAccount account = await GetOrCreateEntityAsync(organizationId, cancellationToken)
            .ConfigureAwait(false);
        return Map(account);
    }

    public async Task<BillingAccountDto> UpdateAsync(
        Guid userId,
        Guid organizationId,
        UpdateBillingAccountRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await _authz.EnsureMembershipAsync(
                    userId,
                    organizationId,
                    OrganizationMembershipRole.Admin,
                    cancellationToken)
                .ConfigureAwait(false))
        {
            throw new UnauthorizedAccessException("Owner or Admin role required to update billing account.");
        }

        BillingAccount account = await GetOrCreateEntityAsync(organizationId, cancellationToken)
            .ConfigureAwait(false);
        DateTimeOffset now = DateTimeOffset.UtcNow;

        if (request.LegalName is not null)
        {
            account.LegalName = Bound(request.LegalName, 256) ?? string.Empty;
        }

        if (request.BillingEmail is not null)
        {
            account.BillingEmail = Bound(request.BillingEmail, 320) ?? string.Empty;
        }

        if (request.AddressLine1 is not null)
        {
            account.Line1 = Bound(request.AddressLine1, 200);
        }

        if (request.AddressLine2 is not null)
        {
            account.Line2 = Bound(request.AddressLine2, 200);
        }

        if (request.City is not null)
        {
            account.City = Bound(request.City, 100);
        }

        if (request.Region is not null)
        {
            account.Region = Bound(request.Region, 100);
        }

        if (request.PostalCode is not null)
        {
            account.PostalCode = Bound(request.PostalCode, 32);
        }

        if (request.CountryCode is not null)
        {
            string? country = Bound(request.CountryCode, 2)?.ToUpperInvariant();
            if (!string.IsNullOrWhiteSpace(country) && country.Length != 2)
            {
                throw new ArgumentException("CountryCode must be a 2-letter ISO code.", nameof(request));
            }

            account.CountryCode = country;
        }

        if (request.TaxId is not null)
        {
            account.TaxId = TaxIdRules.Normalize(Bound(request.TaxId, 64));
        }

        if (request.TaxRegistrationType is not null)
        {
            account.TaxRegistrationType = Bound(request.TaxRegistrationType, 32);
        }

        if (request.TaxExempt is bool taxExempt)
        {
            account.TaxExempt = taxExempt;
        }

        if (request.TaxId is not null || request.TaxExempt is not null || request.CountryCode is not null)
        {
            account.TaxVerificationStatus = TaxIdRules.Evaluate(
                account.CountryCode,
                account.TaxId,
                account.TaxExempt);
        }

        account.UpdatedUtc = now;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Map(account);
    }

    private async Task<BillingAccount> GetOrCreateEntityAsync(
        Guid organizationId,
        CancellationToken cancellationToken)
    {
        BillingAccount? existing = await _db.BillingAccounts
            .FirstOrDefaultAsync(x => x.OrganizationId == organizationId, cancellationToken)
            .ConfigureAwait(false);
        if (existing is not null)
        {
            return existing;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        Organization? org = await _db.Organizations.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == organizationId, cancellationToken)
            .ConfigureAwait(false);

        var account = new BillingAccount
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            LegalName = Bound(org?.Name, 256) ?? string.Empty,
            BillingEmail = string.Empty,
            TaxVerificationStatus = TaxIdVerificationStatus.Unverified,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        _db.BillingAccounts.Add(account);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return account;
    }

    private static BillingAccountDto Map(BillingAccount account) =>
        new()
        {
            OrganizationId = account.OrganizationId,
            LegalName = account.LegalName,
            BillingEmail = account.BillingEmail,
            AddressLine1 = account.Line1,
            AddressLine2 = account.Line2,
            City = account.City,
            Region = account.Region,
            PostalCode = account.PostalCode,
            CountryCode = account.CountryCode,
            TaxId = account.TaxId,
            TaxRegistrationType = account.TaxRegistrationType,
            TaxExempt = account.TaxExempt,
            TaxVerificationStatus = account.TaxVerificationStatus.ToString(),
            UpdatedUtc = account.UpdatedUtc,
        };

    private static string? Bound(string? value, int max)
    {
        if (value is null)
        {
            return null;
        }

        string trimmed = value.Trim();
        if (trimmed.Length == 0)
        {
            return string.Empty;
        }

        return trimmed.Length <= max ? trimmed : trimmed[..max];
    }
}
