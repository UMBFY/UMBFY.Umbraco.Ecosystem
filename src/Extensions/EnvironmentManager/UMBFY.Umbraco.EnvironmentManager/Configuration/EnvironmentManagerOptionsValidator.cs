using Microsoft.Extensions.Options;

namespace UMBFY.Umbraco.EnvironmentManager.Configuration;

public sealed class EnvironmentManagerOptionsValidator : IValidateOptions<EnvironmentManagerOptions>
{
    public ValidateOptionsResult Validate(string? name, EnvironmentManagerOptions options)
    {
        // ENV-00 options are intentionally minimal; reserved for future phases.
        return ValidateOptionsResult.Success;
    }
}
