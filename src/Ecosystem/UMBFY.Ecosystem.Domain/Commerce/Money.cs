namespace UMBFY.Ecosystem.Domain.Commerce;

/// <summary>Validates commercial money amounts in minor currency units.</summary>
public static class Money
{
    private static readonly HashSet<string> SupportedCurrencies =
        new(StringComparer.OrdinalIgnoreCase) { "GBP", "EUR", "USD" };

    public static bool IsSupportedCurrency(string currency) =>
        !string.IsNullOrWhiteSpace(currency)
        && currency.Length == 3
        && SupportedCurrencies.Contains(currency);

    public static void ValidateCurrency(string currency)
    {
        if (!IsSupportedCurrency(currency))
        {
            throw new ArgumentException(
                $"Currency must be a supported 3-letter ISO code (GBP, EUR, USD). Value: '{currency}'.",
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
}
