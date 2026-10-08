namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>
/// Gate for any future remote mutation capability. ENV-00/ENV-01 keep mutation denied.
/// </summary>
public interface IRemoteMutationGateway
{
    bool IsRemoteMutationEnabled { get; }

    string DenialReason { get; }
}
