using UMBFY.Ecosystem.Application.Services;
using Xunit;

namespace UMBFY.Ecosystem.Domain.Tests;

public sealed class PackageVersionComparerTests
{
    [Theory]
    [InlineData("1.0.0", "1.0.1", -1)]
    [InlineData("2.0.0", "1.9.9", 1)]
    [InlineData("1.0.0-alpha", "1.0.0", -1)]
    [InlineData("1.0.0", "1.0.0", 0)]
    public void Compare_Uses_NuGet_Semantics(string left, string right, int expectedSign)
    {
        int result = PackageVersionComparer.Compare(left, right);
        Assert.Equal(expectedSign, Math.Sign(result));
    }

    [Fact]
    public void IsGreaterThan_Detects_Newer_Stable()
    {
        Assert.True(PackageVersionComparer.IsGreaterThan("1.2.0", "1.1.9"));
        Assert.False(PackageVersionComparer.IsGreaterThan("1.0.0-beta", "1.0.0"));
    }
}

public sealed class SupportAttachmentValidatorTests
{
    [Fact]
    public void Allows_Safe_Image()
    {
        SupportAttachmentValidator.Validate("shot.png", "image/png", 1024);
    }

    [Theory]
    [InlineData("../evil.png", "image/png")]
    [InlineData("payload.exe", "application/octet-stream")]
    [InlineData("notes.txt", "application/x-msdownload")]
    public void Rejects_Unsafe_Attachments(string name, string contentType)
    {
        Assert.Throws<InvalidOperationException>(() =>
            SupportAttachmentValidator.Validate(name, contentType, 10));
    }
}

public sealed class DiagnosticsSanitizerTests
{
    [Fact]
    public void Redacts_Sensitive_Keys_And_Values()
    {
        string? sanitized = DiagnosticsJsonSanitizer.SanitizeOrNull(
            """{"apiKey":"secret","safe":"ok","nested":{"password":"x","note":"fine"}}""");

        Assert.NotNull(sanitized);
        Assert.DoesNotContain("secret", sanitized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password", sanitized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("apiKey", sanitized, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("safe", sanitized, StringComparison.Ordinal);
        Assert.Contains("ok", sanitized, StringComparison.Ordinal);
        Assert.Contains("note", sanitized, StringComparison.Ordinal);
    }
}
