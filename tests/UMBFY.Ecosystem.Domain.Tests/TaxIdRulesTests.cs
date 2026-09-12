using UMBFY.Ecosystem.Domain.Commerce;
using UMBFY.Ecosystem.Domain.Enums;
using Xunit;

namespace UMBFY.Ecosystem.Domain.Tests;

public sealed class TaxIdRulesTests
{
    [Theory]
    [InlineData("GB", "GB123456789", TaxIdVerificationStatus.Verified)]
    [InlineData("IE", "IE1234567T", TaxIdVerificationStatus.Verified)]
    [InlineData("US", "12-3456789", TaxIdVerificationStatus.Verified)]
    [InlineData("GB", "INVALID", TaxIdVerificationStatus.Failed)]
    [InlineData("DE", "FR12345678901", TaxIdVerificationStatus.Failed)]
    public void Evaluate_Format_Rules(string country, string taxId, TaxIdVerificationStatus expected)
    {
        Assert.Equal(expected, TaxIdRules.Evaluate(country, taxId, taxExempt: false));
    }

    [Fact]
    public void Evaluate_TaxExempt_Without_Id_Is_Verified()
    {
        Assert.Equal(TaxIdVerificationStatus.Verified, TaxIdRules.Evaluate("GB", null, taxExempt: true));
    }

    [Fact]
    public void Evaluate_Empty_Is_Unverified()
    {
        Assert.Equal(TaxIdVerificationStatus.Unverified, TaxIdRules.Evaluate("GB", "  ", taxExempt: false));
    }
}
