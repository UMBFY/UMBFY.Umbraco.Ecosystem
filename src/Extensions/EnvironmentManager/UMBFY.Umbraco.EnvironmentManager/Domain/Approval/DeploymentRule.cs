namespace UMBFY.Umbraco.EnvironmentManager.Domain.Approval;

/// <summary>What has to happen before a deployment to an environment runs.</summary>
public enum DeploymentRule
{
    /// <summary>A second pair of eyes: someone with the approve permission has to say yes. The default when unknown.</summary>
    Approval = 0,

    /// <summary>The person deploying confirms once.</summary>
    Confirm = 1,

    /// <summary>Deploys without asking, unless the change is destructive or critical.</summary>
    Direct = 2,
}
