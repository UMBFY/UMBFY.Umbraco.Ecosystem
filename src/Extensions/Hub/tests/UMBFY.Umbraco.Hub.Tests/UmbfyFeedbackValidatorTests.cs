using UMBFY.Umbraco.Shared.Feedback;
using Xunit;

namespace UMBFY.Umbraco.Hub.Tests;

public sealed class UmbfyFeedbackValidatorTests
{
    [Fact]
    public void Valid_Bug_Passes()
    {
        IReadOnlyList<string> errors = UmbfyFeedbackValidator.Validate(CreateBug());
        Assert.Empty(errors);
    }

    [Fact]
    public void Bug_Requires_Steps_And_Severity()
    {
        var submission = new UmbfyFeedbackSubmission
        {
            Id = Guid.NewGuid(),
            Type = UmbfyFeedbackType.Bug,
            Title = "Broken",
            Description = "Details",
            CreatedUtc = DateTimeOffset.UtcNow,
            Status = UmbfyFeedbackStatus.SubmittedLocally,
        };

        IReadOnlyList<string> errors = UmbfyFeedbackValidator.Validate(submission);
        Assert.Contains(errors, error => error.Contains("StepsToReproduce", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.Contains("Severity", StringComparison.Ordinal));
    }

    [Fact]
    public void FeatureRequest_Requires_Problem_And_Proposal()
    {
        var submission = new UmbfyFeedbackSubmission
        {
            Id = Guid.NewGuid(),
            Type = UmbfyFeedbackType.FeatureRequest,
            Title = "Idea",
            Description = "Details",
            CreatedUtc = DateTimeOffset.UtcNow,
            Status = UmbfyFeedbackStatus.SubmittedLocally,
        };

        IReadOnlyList<string> errors = UmbfyFeedbackValidator.Validate(submission);
        Assert.Contains(errors, error => error.Contains("ProblemUseCase", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.Contains("ProposedImprovement", StringComparison.Ordinal));
    }

    [Fact]
    public void DocumentationIssue_Requires_Http_Url()
    {
        var submission = new UmbfyFeedbackSubmission
        {
            Id = Guid.NewGuid(),
            Type = UmbfyFeedbackType.DocumentationIssue,
            Title = "Typo",
            Description = "Fix the typo",
            DocumentationUrl = "javascript:alert(1)",
            CreatedUtc = DateTimeOffset.UtcNow,
            Status = UmbfyFeedbackStatus.SubmittedLocally,
        };

        IReadOnlyList<string> errors = UmbfyFeedbackValidator.Validate(submission);
        Assert.Contains(errors, error => error.Contains("DocumentationUrl", StringComparison.Ordinal));
    }

    [Fact]
    public void Rejects_Invalid_PackageId_And_Overlong_Title()
    {
        var submission = new UmbfyFeedbackSubmission
        {
            Id = Guid.NewGuid(),
            Type = UmbfyFeedbackType.GeneralFeedback,
            PackageId = "../secret",
            Title = new string('x', UmbfyFeedbackValidator.MaxTitleLength + 1),
            Description = "ok",
            CreatedUtc = DateTimeOffset.UtcNow,
            Status = UmbfyFeedbackStatus.SubmittedLocally,
        };

        IReadOnlyList<string> errors = UmbfyFeedbackValidator.Validate(submission);
        Assert.Contains(errors, error => error.Contains("PackageId", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.Contains("Title", StringComparison.Ordinal));
    }

    private static UmbfyFeedbackSubmission CreateBug() =>
        new()
        {
            Id = Guid.NewGuid(),
            Type = UmbfyFeedbackType.Bug,
            Title = "Crash",
            Description = "It crashes",
            StepsToReproduce = "1. Open\n2. Click",
            Severity = UmbfyFeedbackSeverity.High,
            CreatedUtc = DateTimeOffset.UtcNow,
            Status = UmbfyFeedbackStatus.SubmittedLocally,
        };
}
