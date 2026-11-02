using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class BillingAccount
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public string LegalName { get; set; } = string.Empty;

    public string BillingEmail { get; set; } = string.Empty;

    public string? Line1 { get; set; }

    public string? Line2 { get; set; }

    public string? City { get; set; }

    public string? Region { get; set; }

    public string? PostalCode { get; set; }

    public string? CountryCode { get; set; }

    public string? TaxId { get; set; }

    public string? TaxRegistrationType { get; set; }

    public bool TaxExempt { get; set; }

    public TaxIdVerificationStatus TaxVerificationStatus { get; set; } = TaxIdVerificationStatus.Unverified;

    public DateTimeOffset UpdatedUtc { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public byte[]? RowVersion { get; set; }
}
