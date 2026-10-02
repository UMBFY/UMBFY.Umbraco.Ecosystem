using UMBFY.Umbraco.EnvironmentManager.Contracts;

namespace UMBFY.Umbraco.EnvironmentManager.Safety;

/// <summary>
/// Deny-by-default remote mutation gate. ENV-01 remote communication is read-only.
/// There is no architectural shortcut from Compare to Mutate Production.
/// </summary>
public sealed class DenyRemoteMutationGateway : IRemoteMutationGateway
{
    public bool IsRemoteMutationEnabled => false;

    public string DenialReason =>
        "ENV-01 remote communication is read-only. Compare → Plan → Approve → Execute → Verify is required before any future remote change.";
}
