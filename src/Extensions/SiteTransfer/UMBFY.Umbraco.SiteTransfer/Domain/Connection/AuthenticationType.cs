namespace UMBFY.Umbraco.SiteTransfer.Domain.Connection;

/// <summary>Supported authentication modes for remote Site Transfer connections (ENV-01).</summary>
public enum AuthenticationType
{
    /// <summary>No credential. Only permitted for constrained localhost development scenarios.</summary>
    None = 0,

    /// <summary>Shared API key presented to the remote Site Transfer protocol API.</summary>
    ApiKey = 1,
}
