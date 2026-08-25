using UMBFY.Umbraco.Shared;
using Xunit;

namespace UMBFY.Umbraco.Architecture.Tests;

public sealed class SharedFoundationTests
{
    [Fact]
    public void OperationResult_DistinguishesSuccessFromFailure()
    {
        OperationResult<int> ok = OperationResult<int>.Ok(17);
        OperationResult<int> fail = OperationResult<int>.Fail("unavailable");

        Assert.True(ok.IsSuccess);
        Assert.Equal(17, ok.Value);
        Assert.False(fail.IsSuccess);
        Assert.Equal("unavailable", fail.Error);
    }

    [Fact]
    public void Ensure_NotEmpty_RejectsWhitespace()
    {
        Assert.Equal("media", Ensure.NotEmpty("media", nameof(Ensure)));
        Assert.Throws<ArgumentException>(() => Ensure.NotEmpty("  ", "name"));
    }
}
