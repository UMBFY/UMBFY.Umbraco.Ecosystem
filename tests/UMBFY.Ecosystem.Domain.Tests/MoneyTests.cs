using UMBFY.Ecosystem.Domain.Commerce;
using Xunit;

namespace UMBFY.Ecosystem.Domain.Tests;

public sealed class MoneyTests
{
    [Theory]
    [InlineData("GBP")]
    [InlineData("EUR")]
    [InlineData("USD")]
    [InlineData("gbp")]
    [InlineData("Eur")]
    public void IsSupportedCurrency_Accepts_Known_Iso_Codes(string currency)
    {
        Assert.True(Money.IsSupportedCurrency(currency));
        Money.ValidateCurrency(currency);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("GB")]
    [InlineData("GBPP")]
    [InlineData("JPY")]
    [InlineData("XXX")]
    public void IsSupportedCurrency_Rejects_Invalid_Or_Unsupported(string? currency)
    {
        Assert.False(Money.IsSupportedCurrency(currency!));
        Assert.Throws<ArgumentException>(() => Money.ValidateCurrency(currency!));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2900)]
    public void ValidateAmountMinor_Accepts_NonNegative(long amount)
    {
        Money.ValidateAmountMinor(amount);
    }

    [Fact]
    public void ValidateAmountMinor_Rejects_Negative()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Money.ValidateAmountMinor(-1));
    }

    [Fact]
    public void Validate_Accepts_Currency_And_Amount()
    {
        Money.Validate("GBP", 2900);
    }

    [Fact]
    public void Validate_Rejects_Bad_Currency_Before_Amount()
    {
        Assert.Throws<ArgumentException>(() => Money.Validate("JPY", 100));
    }

    [Fact]
    public void Validate_Rejects_Negative_Amount_With_Valid_Currency()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Money.Validate("USD", -5));
    }
}
