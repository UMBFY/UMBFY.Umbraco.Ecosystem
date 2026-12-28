using UMBFY.Ecosystem.Application.Services;
using UMBFY.Ecosystem.Domain.Enums;
using Xunit;

namespace UMBFY.Ecosystem.Domain.Tests;

/// <summary>Public reports from websites that are not connected to UMBFY: what is accepted and what is stored.</summary>
public sealed class PublicSupportReportRulesTests
{
    private static PublicSupportReportRequest Valid() => new()
    {
        ClientSubmissionId = Guid.NewGuid(),
        Type = SupportSubmissionType.Bug,
        Title = "Hero video does not play",
        Description = "The Hero video stays black on Safari 18.",
        PackageId = "UMBFY.Umbraco.StarterKit",
        PackageVersion = "0.103.0",
        UmbracoVersion = "18.0.1",
        HubVersion = "1.0.0",
        InstalledPackages = ["UMBFY.Umbraco.StarterKit@0.103.0", "UMBFY.Umbraco.Hub@1.0.0"],
    };

    [Fact]
    public void ValidReport_HasNoErrors() => Assert.Empty(PublicSupportReportRules.Validate(Valid()));

    [Fact]
    public void Null_IsRejected() => Assert.NotEmpty(PublicSupportReportRules.Validate(null));

    [Theory]
    [InlineData("", "description long enough")]
    [InlineData("ok title", "short")]
    public void TitleAndDescription_HaveMinimumLengths(string title, string description) =>
        Assert.NotEmpty(PublicSupportReportRules.Validate(new PublicSupportReportRequest
        {
            ClientSubmissionId = Guid.NewGuid(),
            Title = title,
            Description = description,
        }));

    [Fact]
    public void Limits_AreEnforced()
    {
        PublicSupportReportRequest r = Valid();
        Assert.NotEmpty(PublicSupportReportRules.Validate(new PublicSupportReportRequest { ClientSubmissionId = Guid.Empty, Title = r.Title, Description = r.Description }));
        Assert.NotEmpty(PublicSupportReportRules.Validate(new PublicSupportReportRequest { ClientSubmissionId = Guid.NewGuid(), Title = new string('a', 201), Description = r.Description }));
        Assert.NotEmpty(PublicSupportReportRules.Validate(new PublicSupportReportRequest { ClientSubmissionId = Guid.NewGuid(), Title = r.Title, Description = new string('a', 6001) }));
        Assert.NotEmpty(PublicSupportReportRules.Validate(new PublicSupportReportRequest { ClientSubmissionId = Guid.NewGuid(), Title = r.Title, Description = r.Description, InstalledPackages = Enumerable.Range(0, 41).Select(i => $"p{i}@1").ToArray() }));
        Assert.NotEmpty(PublicSupportReportRules.Validate(new PublicSupportReportRequest { ClientSubmissionId = Guid.NewGuid(), Title = r.Title, Description = r.Description, DiagnosticsIncluded = true, DiagnosticsJson = new string('x', 32_001) }));
        Assert.NotEmpty(PublicSupportReportRules.Validate(new PublicSupportReportRequest { ClientSubmissionId = Guid.NewGuid(), Title = r.Title, Description = r.Description, Type = (SupportSubmissionType)99 }));
    }

    [Theory]
    [InlineData("editor@example.com", true)]
    [InlineData("Editor Name <editor@example.com>", false)]
    [InlineData("not-an-email", false)]
    [InlineData("a@b.c\nBcc: x@y.z", false)]
    public void ContactEmail_MustBeAPlainAddress(string email, bool ok)
    {
        PublicSupportReportRequest r = Valid();
        IReadOnlyList<string> errors = PublicSupportReportRules.Validate(new PublicSupportReportRequest
        {
            ClientSubmissionId = Guid.NewGuid(),
            Title = r.Title,
            Description = r.Description,
            ContactEmail = email,
        });
        Assert.Equal(ok, errors.Count == 0);
    }

    [Fact]
    public void Description_IsMarkedPublic_AndCarriesContext()
    {
        string composed = PublicSupportReportRules.ComposeDescription(new PublicSupportReportRequest
        {
            ClientSubmissionId = Guid.NewGuid(),
            Title = "t",
            Description = "  The text.  ",
            UmbracoVersion = "18.0.1",
            HubVersion = "1.0.0",
            InstalledPackages = ["UMBFY.Umbraco.StarterKit@0.103.0"],
            ContactEmail = "editor@example.com",
        });

        Assert.StartsWith("Source: public report", composed);
        Assert.Contains("Reply to: editor@example.com", composed);
        Assert.Contains("Umbraco 18.0.1 · Hub 1.0.0", composed);
        Assert.Contains("Packages: UMBFY.Umbraco.StarterKit@0.103.0", composed);
        Assert.EndsWith("\n\nThe text.", composed);
    }

    [Fact]
    public void Description_HasNoContactLine_WhenNoneGiven() =>
        Assert.DoesNotContain("Reply to", PublicSupportReportRules.ComposeDescription(Valid()));
}
