namespace UMBFY.Ecosystem.Domain.Commerce;

/// <summary>Validates commercial money amounts in minor currency units.</summary>
public static class Money
{
    private static readonly HashSet<string> SupportedCurrencies =
        new(StringComparer.OrdinalIgnoreCase) { "GBP", "EUR", "USD", "INR" };

    public static bool IsSupportedCurrency(string currency) =>
        !string.IsNullOrWhiteSpace(currency)
        && currency.Length == 3
        && SupportedCurrencies.Contains(currency);

    public static void ValidateCurrency(string currency)
    {
        if (!IsSupportedCurrency(currency))
        {
            throw new ArgumentException(
                $"Currency must be a supported 3-letter ISO code (GBP, EUR, USD, INR). Value: '{currency}'.",
                nameof(currency));
        }
    }

    public static void ValidateAmountMinor(long amountMinor)
    {
        if (amountMinor < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(amountMinor),
                amountMinor,
                "AmountMinor must be greater than or equal to zero.");
        }
    }

    public static void Validate(string currency, long amountMinor)
    {
        ValidateCurrency(currency);
        ValidateAmountMinor(amountMinor);
    }

    public static void ValidatePositiveAmountMinor(long amountMinor)
    {
        if (amountMinor <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(amountMinor),
                amountMinor,
                "AmountMinor must be greater than zero.");
        }
    }

    public static void ValidateInvoiceTotals(
        string currency,
        long subtotalMinor,
        long taxMinor,
        long discountMinor,
        long totalMinor,
        long amountPaidMinor,
        long amountDueMinor,
        long amountRefundedMinor)
    {
        ValidateCurrency(currency);
        ValidateAmountMinor(subtotalMinor);
        ValidateAmountMinor(taxMinor);
        ValidateAmountMinor(discountMinor);
        ValidateAmountMinor(totalMinor);
        ValidateAmountMinor(amountPaidMinor);
        ValidateAmountMinor(amountDueMinor);
        ValidateAmountMinor(amountRefundedMinor);

        long expectedTotal = subtotalMinor + taxMinor - discountMinor;
        if (totalMinor != expectedTotal)
        {
            throw new ArgumentException(
                $"TotalMinor ({totalMinor}) must equal SubtotalMinor + TaxMinor - DiscountMinor ({expectedTotal}).");
        }

        long expectedDue = Math.Max(0, totalMinor - amountPaidMinor);
        if (amountDueMinor != expectedDue)
        {
            throw new ArgumentException(
                $"AmountDueMinor ({amountDueMinor}) must equal max(0, TotalMinor - AmountPaidMinor) ({expectedDue}).");
        }

        if (amountRefundedMinor > amountPaidMinor)
        {
            throw new ArgumentException(
                $"AmountRefundedMinor ({amountRefundedMinor}) cannot exceed AmountPaidMinor ({amountPaidMinor}).");
        }
    }

    public static void ValidateRefundable(long amountMinor, long refundableBalanceMinor)
    {
        ValidatePositiveAmountMinor(amountMinor);
        ValidateAmountMinor(refundableBalanceMinor);
        if (amountMinor > refundableBalanceMinor)
        {
            throw new ArgumentOutOfRangeException(
                nameof(amountMinor),
                amountMinor,
                $"Refund amount cannot exceed refundable balance ({refundableBalanceMinor}).");
        }
    }
}

