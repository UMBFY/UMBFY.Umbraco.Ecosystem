using System.Text.Json;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Application.Services;
using Xunit;

namespace UMBFY.Ecosystem.Domain.Tests;

public sealed class AllowanceRulesTests
{
    [Theory]
    [InlineData("example.com", "example.com")]
    [InlineData("https://www.Example.com:443/en/", "example.com")]
    [InlineData("shop.example.com", "shop.example.com")]
    [InlineData("  ", null)]
    [InlineData(null, null)]
    public void A_domain_is_one_name_however_it_was_typed(string? typed, string? expected) =>
        Assert.Equal(expected, AllowanceRules.NormalizeDomain(typed));

    [Fact]
    public void Limits_are_stored_and_read_back()
    {
        string? json = AllowanceRules.Serialize([new AdminPlanAllowanceDto { Key = " Content-Studio.Pages ", Limit = 5 }]);

        Assert.Equal(5, AllowanceRules.Parse(json)["content-studio.pages"]);
        Assert.Null(AllowanceRules.Serialize([]));
        Assert.Empty(AllowanceRules.Parse(null));
    }

    [Fact]
    public void Unreadable_limits_are_an_error_and_never_no_limit() =>
        Assert.ThrowsAny<JsonException>(() => AllowanceRules.Parse("{broken"));

    [Theory]
    [InlineData("bad key", 5)]
    [InlineData("", 5)]
    [InlineData("pages", -1)]
    public void Wrong_limits_are_refused(string key, int limit) =>
        Assert.Throws<ArgumentException>(() => AllowanceRules.Serialize([new AdminPlanAllowanceDto { Key = key, Limit = limit }]));

    [Fact]
    public void References_are_distinct_and_limited()
    {
        Assert.Equal(["a", "b"], AllowanceRules.ReadReferences(["a", " a ", "b"]).References);
        Assert.NotNull(AllowanceRules.ReadReferences([]).Error);
        Assert.NotNull(AllowanceRules.ReadReferences([" "]).Error);
        Assert.NotNull(AllowanceRules.ReadReferences([new string('x', 101)]).Error);
        Assert.NotNull(AllowanceRules.ReadReferences(Enumerable.Range(0, 51).Select(i => $"{i}").ToList()).Error);
    }
}
