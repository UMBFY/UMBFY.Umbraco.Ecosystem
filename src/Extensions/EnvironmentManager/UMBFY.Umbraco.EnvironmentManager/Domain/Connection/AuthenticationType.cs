namespace UMBFY.Umbraco.EnvironmentManager.Domain.Connection;

/// <summary>Supported authentication modes for remote Environment Manager connections (ENV-01).</summary>
public enum AuthenticationType
{
    /// <summary>No credential. Only permitted for constrained localhost development scenarios.</summary>
    None = 0,

    /// <summary>Shared API key presented to the remote Environment Manager protocol API.</summary>
    ApiKey = 1,
}
