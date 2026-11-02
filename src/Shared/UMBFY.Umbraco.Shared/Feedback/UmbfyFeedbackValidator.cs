using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.Shared.Feedback;

/// <summary>Static validation helpers for Hub feedback submissions.</summary>
public static class UmbfyFeedbackValidator
{
    public const int MaxTitleLength = 200;
    public const int MaxDescriptionLength = 8000;
    public const int MaxStepsLength = 4000;
    public const int MaxBehaviorLength = 2000;
    public const int MaxSuggestedCorrectionLength = 4000;
    public const int MaxProblemUseCaseLength = 4000;
    public const int MaxProposedImprovementLength = 4000;
    public const int MaxExpectedBenefitLength = 2000;

    public static IReadOnlyList<string> Validate(UmbfyFeedbackSubmission submission)
    {
        ArgumentNullException.ThrowIfNull(submission);
        var errors = new List<string>();

        if (!Enum.IsDefined(submission.Type))
        {
            errors.Add("Type is invalid.");
        }

        if (string.IsNullOrWhiteSpace(submission.Title))
        {
            errors.Add("Title is required.");
        }
        else if (submission.Title.Length > MaxTitleLength)
        {
            errors.Add($"Title must be at most {MaxTitleLength} characters.");
        }

        if (string.IsNullOrWhiteSpace(submission.Description))
        {
            errors.Add("Description is required.");
        }
        else if (submission.Description.Length > MaxDescriptionLength)
        {
            errors.Add($"Description must be at most {MaxDescriptionLength} characters.");
        }

        if (submission.PackageId is not null && !UmbfyPackageId.IsValid(submission.PackageId))
        {
            errors.Add("PackageId is invalid.");
        }

        if (submission.Severity is { } severity && !Enum.IsDefined(severity))
        {
            errors.Add("Severity is invalid.");
        }

        if (submission.Category is { } category && !Enum.IsDefined(category))
        {
            errors.Add("Category is invalid.");
        }

        if (submission.OptionalRatingStars is { } stars && (stars < 1 || stars > 5))
        {
            errors.Add("OptionalRatingStars must be between 1 and 5.");
        }

        ValidateLength(errors, submission.StepsToReproduce, MaxStepsLength, nameof(submission.StepsToReproduce));
        ValidateLength(errors, submission.ExpectedBehavior, MaxBehaviorLength, nameof(submission.ExpectedBehavior));
        ValidateLength(errors, submission.ActualBehavior, MaxBehaviorLength, nameof(submission.ActualBehavior));
        ValidateLength(errors, submission.SuggestedCorrection, MaxSuggestedCorrectionLength, nameof(submission.SuggestedCorrection));
        ValidateLength(errors, submission.ProblemUseCase, MaxProblemUseCaseLength, nameof(submission.ProblemUseCase));
        ValidateLength(errors, submission.ProposedImprovement, MaxProposedImprovementLength, nameof(submission.ProposedImprovement));
        ValidateLength(errors, submission.ExpectedBenefit, MaxExpectedBenefitLength, nameof(submission.ExpectedBenefit));

        if (!string.IsNullOrWhiteSpace(submission.DocumentationUrl))
        {
            string? normalized = UmbfyExternalUrl.NormalizeOrNull(submission.DocumentationUrl);
            if (normalized is null)
            {
                errors.Add("DocumentationUrl must be an absolute http or https URL.");
            }
        }

        switch (submission.Type)
        {
            case UmbfyFeedbackType.Bug:
                if (string.IsNullOrWhiteSpace(submission.StepsToReproduce))
                {
                    errors.Add("StepsToReproduce is required for bugs.");
                }

                if (submission.Severity is null)
                {
                    errors.Add("Severity is required for bugs.");
                }

                break;

            case UmbfyFeedbackType.FeatureRequest:
                if (string.IsNullOrWhiteSpace(submission.ProblemUseCase))
                {
                    errors.Add("ProblemUseCase is required for feature requests.");
                }

                if (string.IsNullOrWhiteSpace(submission.ProposedImprovement))
                {
                    errors.Add("ProposedImprovement is required for feature requests.");
                }

                break;

            case UmbfyFeedbackType.DocumentationIssue:
                if (string.IsNullOrWhiteSpace(submission.DocumentationUrl)
                    || UmbfyExternalUrl.NormalizeOrNull(submission.DocumentationUrl) is null)
                {
                    errors.Add("DocumentationUrl is required for documentation issues.");
                }

                break;

            case UmbfyFeedbackType.GeneralFeedback:
                break;
        }

        return errors;
    }

    private static void ValidateLength(List<string> errors, string? value, int max, string name)
    {
        if (value is not null && value.Length > max)
        {
            errors.Add($"{name} must be at most {max} characters.");
        }
    }
}
