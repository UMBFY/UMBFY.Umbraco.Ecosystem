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
    [InlineData("1.9.0", "1.10.0", -1)]
    [InlineData("2.0.0-preview.1", "2.0.0", -1)]
    [InlineData("1.2.3", "1.2.3-preview.1", 1)]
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
        Assert.True(PackageVersionComparer.IsGreaterThan("1.10.0", "1.9.0"));
    }

    [Theory]
    [InlineData("not-a-version")]
    [InlineData("")]
    [InlineData(null)]
    public void TryParse_Rejects_Invalid(string? value)
    {
        Assert.False(PackageVersionComparer.TryParse(value, out _));
    }
}

public sealed class PackageVersionRangeTests
{
    [Theory]
    [InlineData("[17.0.0,18.0.0)", "17.4.0", true)]
    [InlineData("[17.0.0,18.0.0)", "18.0.0", false)]
    [InlineData("[18.0.0,19.0.0)", "18.1.0", true)]
    [InlineData("[17.0.0,19.0.0)", "18.0.0", true)]
    public void Umbraco_Range_Evaluation(string range, string version, bool expected)
    {
        Assert.Equal(expected, PackageVersionRange.IsSatisfiedBy(range, version));
    }

    [Fact]
    public void Empty_Range_Is_Unrestricted()
    {
        Assert.True(PackageVersionRange.IsSatisfiedBy(null, "17.0.0"));
        Assert.True(PackageVersionRange.IsSatisfiedBy("", "99.0.0"));
    }

    [Fact]
    public void Hub_Minimum_Unrestricted_When_Null()
    {
        Assert.True(PackageVersionRange.MeetsMinimum(null, "0.0.1"));
        Assert.True(PackageVersionRange.MeetsMinimum("1.0.0", "1.0.0"));
        Assert.False(PackageVersionRange.MeetsMinimum("2.0.0", "1.9.0"));
    }
}

public sealed class ReleaseNotesSanitizerTests
{
    [Fact]
    public void Strips_Html_Tags()
    {
        string? cleaned = ReleaseNotesSanitizer.StripHtml("<script>alert(1)</script>Safe notes");
        Assert.Equal("alert(1)Safe notes", cleaned);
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
