using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentGuard.SafeDelete;

namespace UMBFY.Umbraco.ContentGuard.Configuration;

public sealed class ContentGuardOptionsValidator : IValidateOptions<ContentGuardOptions>
{
    public ValidateOptionsResult Validate(string? name, ContentGuardOptions options)
    {
        if (options.SafeDelete is null)
            return ValidateOptionsResult.Fail("UMBFY:ContentGuard:SafeDelete is required.");

        if (!Enum.IsDefined(typeof(SafeDeletePolicyMode), options.SafeDelete.Policy))
            return ValidateOptionsResult.Fail("UMBFY:ContentGuard:SafeDelete:Policy must be Warn, RequireConfirmation, or Block.");

        if (options.SafeDelete.ConfirmationTtlSeconds is < 30 or > 3600)
            return ValidateOptionsResult.Fail("UMBFY:ContentGuard:SafeDelete:ConfirmationTtlSeconds must be between 30 and 3600.");

        if (options.SafeDelete.VisibleTake is < 1 or > 100)
            return ValidateOptionsResult.Fail("UMBFY:ContentGuard:SafeDelete:VisibleTake must be between 1 and 100.");

        if (options.PublishGuard is null)
            return ValidateOptionsResult.Fail("UMBFY:ContentGuard:PublishGuard is required.");

        if (!Enum.IsDefined(typeof(SafeDeletePolicyMode), options.PublishGuard.Policy))
            return ValidateOptionsResult.Fail("UMBFY:ContentGuard:PublishGuard:Policy must be Warn, RequireConfirmation, or Block.");

        if (options.PublishGuard.ConfirmationTtlSeconds is < 30 or > 3600)
            return ValidateOptionsResult.Fail("UMBFY:ContentGuard:PublishGuard:ConfirmationTtlSeconds must be between 30 and 3600.");

        if (options.PublishGuard.IndexInitializationWaitSeconds is < 0 or > 600)
            return ValidateOptionsResult.Fail("UMBFY:ContentGuard:PublishGuard:IndexInitializationWaitSeconds must be between 0 and 600.");

        if (options.PublishGuard.VisibleTake is < 1 or > 100)
            return ValidateOptionsResult.Fail("UMBFY:ContentGuard:PublishGuard:VisibleTake must be between 1 and 100.");

        if (options.MultilingualValidation is null)
            return ValidateOptionsResult.Fail("UMBFY:ContentGuard:MultilingualValidation is required.");

        return ValidateOptionsResult.Success;
    }
}
