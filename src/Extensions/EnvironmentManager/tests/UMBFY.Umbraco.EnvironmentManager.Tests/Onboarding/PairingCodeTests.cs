using UMBFY.Umbraco.EnvironmentManager.Domain.Onboarding;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Onboarding;

public sealed class PairingCodeTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 19, 12, 0, 0, TimeSpan.Zero);

    private static PairingPayload Payload(DateTimeOffset? expires = null) => new()
    {
        BaseUrl = "https://staging.example.com",
        Identity = "ACME-STAGING",
        Name = "Staging (ACME-STAGING)",
        EnvironmentType = "Staging",
        ApiKey = "test-key-value",
        ProtocolVersion = 1,
        PackageVersion = "1.0.0",
        ExpiresUnixSeconds = (expires ?? Now.AddMinutes(30)).ToUnixTimeSeconds(),
    };

    [Fact]
    public void Roundtrips_Payload()
    {
        string code = PairingCode.Encode(Payload());

        PairingCodeDecodeResult result = PairingCode.TryDecode(code, Now);

        Assert.True(result.IsValid);
        Assert.Equal("https://staging.example.com", result.Payload!.BaseUrl);
        Assert.Equal("ACME-STAGING", result.Payload.Identity);
        Assert.Equal("test-key-value", result.Payload.ApiKey);
        Assert.Equal("Staging", result.Payload.EnvironmentType);
    }

    [Fact]
    public void Tolerates_Whitespace_From_Copy_Paste()
    {
        string code = PairingCode.Encode(Payload());
        string pasted = $"  {code[..20]}\n{code[20..]}  ";

        Assert.True(PairingCode.TryDecode(pasted, Now).IsValid);
    }

    [Fact]
    public void Rejects_Expired_Code_With_Actionable_Message()
    {
        string code = PairingCode.Encode(Payload(Now.AddMinutes(-1)));

        PairingCodeDecodeResult result = PairingCode.TryDecode(code, Now);

        Assert.False(result.IsValid);
        Assert.Equal("PairingCodeExpired", result.ErrorCode);
        Assert.Contains("Generate a new one", result.Error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Rejects_Missing_Code(string? code)
    {
        PairingCodeDecodeResult result = PairingCode.TryDecode(code, Now);

        Assert.False(result.IsValid);
        Assert.Equal("PairingCodeMissing", result.ErrorCode);
    }

    [Fact]
    public void Rejects_Foreign_Token()
    {
        PairingCodeDecodeResult result = PairingCode.TryDecode("eyJmb28iOiJiYXIifQ", Now);

        Assert.False(result.IsValid);
        Assert.Equal("PairingCodeMalformed", result.ErrorCode);
        Assert.Contains(PairingCode.Prefix, result.Error);
    }

    [Fact]
    public void Rejects_Truncated_Code()
    {
        string code = PairingCode.Encode(Payload());

        PairingCodeDecodeResult result = PairingCode.TryDecode(code[..(code.Length - 12)], Now);

        Assert.False(result.IsValid);
        Assert.Equal("PairingCodeMalformed", result.ErrorCode);
    }

    [Fact]
    public void Rejects_Future_Payload_Version()
    {
        string code = PairingCode.Encode(Payload() with { Version = PairingCode.CurrentVersion + 1 });

        PairingCodeDecodeResult result = PairingCode.TryDecode(code, Now);

        Assert.False(result.IsValid);
        Assert.Equal("PairingCodeVersionMismatch", result.ErrorCode);
    }

    [Fact]
    public void Rejects_Payload_Without_Key()
    {
        string code = PairingCode.Encode(Payload() with { ApiKey = string.Empty });

        PairingCodeDecodeResult result = PairingCode.TryDecode(code, Now);

        Assert.False(result.IsValid);
        Assert.Equal("PairingCodeIncomplete", result.ErrorCode);
    }

    [Fact]
    public void GeneratedKeys_Are_Unique_And_Url_Safe()
    {
        string first = PairingCode.GenerateApiKey();
        string second = PairingCode.GenerateApiKey();

        Assert.NotEqual(first, second);
        Assert.True(first.Length >= 40);
        Assert.DoesNotContain('+', first);
        Assert.DoesNotContain('/', first);
        Assert.DoesNotContain('=', first);
    }

    [Fact]
    public void Fingerprint_Is_Stable_And_Does_Not_Leak_The_Code()
    {
        string code = PairingCode.Encode(Payload());

        string fingerprint = PairingCode.Fingerprint(code);

        Assert.Equal(PairingCode.Fingerprint(code), fingerprint);
        Assert.Equal(8, fingerprint.Length);
        Assert.DoesNotContain(fingerprint, code);
    }
}
