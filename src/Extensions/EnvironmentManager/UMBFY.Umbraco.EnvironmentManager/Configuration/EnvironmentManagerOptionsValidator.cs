using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;

namespace UMBFY.Umbraco.EnvironmentManager.Configuration;

public sealed class EnvironmentManagerOptionsValidator : IValidateOptions<EnvironmentManagerOptions>
{
    public ValidateOptionsResult Validate(string? name, EnvironmentManagerOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.LocalIdentity))
        {
            return ValidateOptionsResult.Fail("UMBFY:EnvironmentManager:LocalIdentity is required.");
        }

        if (options.LocalIdentity.Trim().Length > 128)
        {
            return ValidateOptionsResult.Fail("UMBFY:EnvironmentManager:LocalIdentity must be 128 characters or fewer.");
        }

        if (!Enum.TryParse<EnvironmentType>(options.LocalEnvironmentType, ignoreCase: true, out _))
        {
            return ValidateOptionsResult.Fail(
                "UMBFY:EnvironmentManager:LocalEnvironmentType must be a valid EnvironmentType value.");
        }

        if (options.ConnectionTimeoutSeconds is < 1 or > 60)
        {
            return ValidateOptionsResult.Fail(
                "UMBFY:EnvironmentManager:ConnectionTimeoutSeconds must be between 1 and 60.");
        }

        foreach (EnvironmentType type in Enum.GetValues<EnvironmentType>())
        {
            if (!Enum.IsDefined(options.DeploymentRules.For(type)))
            {
                return ValidateOptionsResult.Fail(
                    $"UMBFY:EnvironmentManager:{DeploymentRuleOptions.KeyFor(type)} must be Direct, Confirm or Approval.");
            }
        }

        return ValidateOptionsResult.Success;
    }
}
