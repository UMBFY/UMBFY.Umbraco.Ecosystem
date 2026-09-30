namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>
/// Explicit deny-by-default boundary for any future remote mutation. ENV-00 exposes no
/// implementations capable of changing another environment.
/// </summary>
public interface IRemoteMutationGateway
{
    /// <summary>Always false in ENV-00. Later phases may enable after Plan → Approve.</summary>
    bool IsRemoteMutationEnabled { get; }

    /// <summary>Describes why remote mutation is unavailable.</summary>
    string DenialReason { get; }
}
