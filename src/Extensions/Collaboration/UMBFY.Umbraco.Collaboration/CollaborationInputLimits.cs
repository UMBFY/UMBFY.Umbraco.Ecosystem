namespace UMBFY.Umbraco.Collaboration;

/// <summary>
/// Central bounds for Collaboration client-controlled inputs (COL-09).
/// </summary>
public static class CollaborationInputLimits
{
    public const int MaxClaimedUserKeyLength = 128;
    public const int MaxResourceTypeLength = 32;
    public const int MaxResourceIdLength = 64;
    public const int MaxResourceKeyLength = 96;
    public const int MaxClientNonceLength = 128;
    public const int MaxEventIdLength = 64;
    public const int MaxRevisionTokenLength = Domain.ResourceRevision.MaxValueLength;
    public const int MaxDisplayNameLength = 200;
    public const int MaxActivityLength = 32;
}
