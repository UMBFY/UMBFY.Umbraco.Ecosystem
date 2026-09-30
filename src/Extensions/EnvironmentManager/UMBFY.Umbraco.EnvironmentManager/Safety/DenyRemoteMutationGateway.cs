using UMBFY.Umbraco.EnvironmentManager.Contracts;

namespace UMBFY.Umbraco.EnvironmentManager.Safety;

/// <summary>
/// ENV-00 safety gate: remote mutation is permanently denied. There is no architectural
/// shortcut from Compare to Mutate Production.
/// </summary>
public sealed class DenyRemoteMutationGateway : IRemoteMutationGateway
{
    public bool IsRemoteMutationEnabled => false;

    public string DenialReason =>
        "ENV-00 denies remote mutation by default. Compare → Plan → Approve → Execute → Verify is required before any future remote change.";
}
