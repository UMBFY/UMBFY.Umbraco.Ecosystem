namespace UMBFY.Umbraco.Shared.Licensing;

/// <summary>
/// Package license usability states for Hub-connected packages.
/// </summary>
public enum UmbfyLicenseState
{
    /// <summary>No evaluation has completed yet.</summary>
    Unknown = 0,

    /// <summary>No license is assigned for the package.</summary>
    Unlicensed = 1,

    /// <summary>Trial license within validity.</summary>
    Trial = 2,

    /// <summary>Paid/active license within validity.</summary>
    Active = 3,

    /// <summary>Grace period after payment failure or renewal lag.</summary>
    Grace = 4,

    /// <summary>Validity window ended.</summary>
    Expired = 5,

    /// <summary>Temporarily suspended (e.g. dunning).</summary>
    Suspended = 6,

    /// <summary>Permanently revoked.</summary>
    Revoked = 7,

    /// <summary>
    /// Ecosystem could not be reached and no usable offline cache remains.
    /// Umbraco must still boot; premium features should degrade gracefully.
    /// </summary>
    Unavailable = 8,
}
