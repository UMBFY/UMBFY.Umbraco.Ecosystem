namespace UMBFY.Ecosystem.Domain.Enums;

public enum AllowanceUseStatus
{
    /// <summary>Held for work that has started. Stops counting when it expires.</summary>
    Reserved = 0,

    /// <summary>The work finished; it counts for good.</summary>
    Used = 1,

    /// <summary>The work failed or was discarded; it does not count.</summary>
    Released = 2,
}
