using UMBFY.Umbraco.EnvironmentManager.Domain.Approval;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;

namespace UMBFY.Umbraco.EnvironmentManager.Configuration;

/// <summary>The rule for deploying to each type of environment.</summary>
public sealed class DeploymentRuleOptions
{
    public DeploymentRule Local { get; set; } = DeploymentRule.Direct;

    public DeploymentRule Development { get; set; } = DeploymentRule.Direct;

    public DeploymentRule Testing { get; set; } = DeploymentRule.Confirm;

    public DeploymentRule Staging { get; set; } = DeploymentRule.Confirm;

    public DeploymentRule Production { get; set; } = DeploymentRule.Approval;

    public DeploymentRule Custom { get; set; } = DeploymentRule.Approval;

    public DeploymentRule For(EnvironmentType type) => type switch
    {
        EnvironmentType.Local => Local,
        EnvironmentType.Development => Development,
        EnvironmentType.Testing => Testing,
        EnvironmentType.Staging => Staging,
        EnvironmentType.Production => Production,
        EnvironmentType.Custom => Custom,
        _ => DeploymentRule.Approval,
    };

    public void Set(EnvironmentType type, DeploymentRule rule)
    {
        switch (type)
        {
            case EnvironmentType.Local: Local = rule; break;
            case EnvironmentType.Development: Development = rule; break;
            case EnvironmentType.Testing: Testing = rule; break;
            case EnvironmentType.Staging: Staging = rule; break;
            case EnvironmentType.Production: Production = rule; break;
            case EnvironmentType.Custom: Custom = rule; break;
        }
    }

    /// <summary>Configuration key of one rule, relative to the options section.</summary>
    public static string KeyFor(EnvironmentType type) => $"{nameof(EnvironmentManagerOptions.DeploymentRules)}:{type}";
}
