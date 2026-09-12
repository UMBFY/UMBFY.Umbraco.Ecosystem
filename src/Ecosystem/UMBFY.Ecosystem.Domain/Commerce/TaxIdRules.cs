using System.Text.RegularExpressions;
using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Commerce;

/// <summary>
/// Format-level VAT/tax ID checks. External registry verification (VIES etc.) is out of band;
/// a passing format marks the ID Verified so tax metadata is usable for invoicing.
/// </summary>
public static class TaxIdRules
{
    private static readonly Regex EuVat = new(
        @"^[A-Z]{2}[A-Z0-9]{8,12}$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex GbVat = new(
        @"^GB([0-9]{9}|[0-9]{12}|GD[0-9]{3}|HA[0-9]{3})$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex UsEin = new(
        @"^[0-9]{2}-?[0-9]{7}$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static string? Normalize(string? taxId)
    {
        if (string.IsNullOrWhiteSpace(taxId))
        {
            return null;
        }

        return Regex.Replace(taxId.Trim().ToUpperInvariant(), @"[\s.]", string.Empty);
    }

    public static TaxIdVerificationStatus Evaluate(
        string? countryCode,
        string? taxId,
        bool taxExempt)
    {
        if (taxExempt && string.IsNullOrWhiteSpace(taxId))
        {
            return TaxIdVerificationStatus.Verified;
        }

        string? normalized = Normalize(taxId);
        if (normalized is null)
        {
            return TaxIdVerificationStatus.Unverified;
        }

        string country = (countryCode ?? string.Empty).Trim().ToUpperInvariant();
        bool ok = country switch
        {
            "GB" => GbVat.IsMatch(normalized),
            "US" => UsEin.IsMatch(normalized),
            _ when country.Length == 2 => EuVat.IsMatch(normalized) && normalized.StartsWith(country, StringComparison.Ordinal),
            _ => EuVat.IsMatch(normalized) || GbVat.IsMatch(normalized) || UsEin.IsMatch(normalized),
        };

        return ok ? TaxIdVerificationStatus.Verified : TaxIdVerificationStatus.Failed;
    }
}
