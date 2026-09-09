using UMBFY.Umbraco.ContentGuard.Configuration;
using UMBFY.Umbraco.ContentGuard.SafeDelete;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Hardening;

public sealed class ConfigurationValidationTests
{
    private readonly ContentGuardOptionsValidator _sut = new();

    [Fact]
    public void ValidDefaults_Succeed()
    {
        var result = _sut.Validate(null, new ContentGuardOptions());
        Assert.True(result.Succeeded);
    }

    [Fact]
    public void InvalidSafeDeletePolicy_Fails()
    {
        var options = new ContentGuardOptions
        {
            SafeDelete = new SafeDeleteOptions { Policy = (SafeDeletePolicyMode)99 },
        };
        Assert.False(_sut.Validate(null, options).Succeeded);
    }

    [Fact]
    public void InvalidPublishGuardPolicy_Fails()
    {
        var options = new ContentGuardOptions
        {
            PublishGuard = new PublishGuardOptions { Policy = (SafeDeletePolicyMode)42 },
        };
        Assert.False(_sut.Validate(null, options).Succeeded);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(29)]
    [InlineData(3601)]
    public void InvalidSafeDeleteTtl_Fails(int ttl)
    {
        var options = new ContentGuardOptions
        {
            SafeDelete = new SafeDeleteOptions { ConfirmationTtlSeconds = ttl },
        };
        Assert.False(_sut.Validate(null, options).Succeeded);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void InvalidVisibleTake_Fails(int take)
    {
        var options = new ContentGuardOptions
        {
            SafeDelete = new SafeDeleteOptions { VisibleTake = take },
        };
        Assert.False(_sut.Validate(null, options).Succeeded);
    }

    [Fact]
    public void NullMultilingualSection_Fails()
    {
        var options = new ContentGuardOptions { MultilingualValidation = null! };
        Assert.False(_sut.Validate(null, options).Succeeded);
    }

    [Fact]
    public void FeatureSwitches_RemainIndependent()
    {
        var options = new ContentGuardOptions
        {
            Enabled = true,
            SafeDelete = new SafeDeleteOptions { Enabled = false, Policy = SafeDeletePolicyMode.Block },
            PublishGuard = new PublishGuardOptions { Enabled = true, Policy = SafeDeletePolicyMode.Warn },
            MultilingualValidation = new MultilingualValidationOptions { Enabled = false },
        };
        Assert.True(_sut.Validate(null, options).Succeeded);
        Assert.False(options.SafeDelete.Enabled);
        Assert.True(options.PublishGuard.Enabled);
        Assert.False(options.MultilingualValidation.Enabled);
    }
}
