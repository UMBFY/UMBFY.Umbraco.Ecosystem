using Microsoft.Extensions.Options;
using UMBFY.Umbraco.SiteTransfer.Domain.Environments;

namespace UMBFY.Umbraco.SiteTransfer.Configuration;

public sealed class SiteTransferOptionsValidator : IValidateOptions<SiteTransferOptions>
{
    public ValidateOptionsResult Validate(string? name, SiteTransferOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.LocalIdentity))
        {
            return ValidateOptionsResult.Fail("UMBFY:SiteTransfer:LocalIdentity is required.");
        }

        if (options.LocalIdentity.Trim().Length > 128)
        {
            return ValidateOptionsResult.Fail("UMBFY:SiteTransfer:LocalIdentity must be 128 characters or fewer.");
        }

        if (!Enum.TryParse<EnvironmentType>(options.LocalEnvironmentType, ignoreCase: true, out _))
        {
            return ValidateOptionsResult.Fail(
                "UMBFY:SiteTransfer:LocalEnvironmentType must be a valid EnvironmentType value.");
        }

        if (options.ConnectionTimeoutSeconds is < 1 or > 60)
        {
            return ValidateOptionsResult.Fail(
                "UMBFY:SiteTransfer:ConnectionTimeoutSeconds must be between 1 and 60.");
        }

        foreach (EnvironmentType type in Enum.GetValues<EnvironmentType>())
        {
            if (!Enum.IsDefined(options.DeploymentRules.For(type)))
            {
                return ValidateOptionsResult.Fail(
                    $"UMBFY:SiteTransfer:{DeploymentRuleOptions.KeyFor(type)} must be Direct, Confirm or Approval.");
            }
        }

        return ValidateOptionsResult.Success;
    }
}
