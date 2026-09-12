using UMBFY.Ecosystem.Domain.Commerce;
using Xunit;

namespace UMBFY.Ecosystem.Domain.Tests;

public sealed class BillingMoneyTests
{
    [Fact]
    public void ValidateInvoiceTotals_Accepts_Consistent_Amounts()
    {
        Money.ValidateInvoiceTotals("GBP", 1000, 200, 100, 1100, 1100, 0, 0);
    }

    [Fact]
    public void ValidateInvoiceTotals_Rejects_Mismatched_Total()
    {
        Assert.Throws<ArgumentException>(() =>
            Money.ValidateInvoiceTotals("EUR", 1000, 0, 0, 999, 0, 999, 0));
    }

    [Fact]
    public void ValidateInvoiceTotals_Rejects_Refund_Over_Paid()
    {
        Assert.Throws<ArgumentException>(() =>
            Money.ValidateInvoiceTotals("USD", 500, 0, 0, 500, 400, 100, 401));
    }

    [Fact]
    public void ValidateRefundable_Accepts_Partial()
    {
        Money.ValidateRefundable(250, 1000);
    }

    [Fact]
    public void ValidateRefundable_Rejects_Over_Balance()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Money.ValidateRefundable(1001, 1000));
    }

    [Fact]
    public void ValidatePositiveAmountMinor_Rejects_Zero()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Money.ValidatePositiveAmountMinor(0));
    }
}
