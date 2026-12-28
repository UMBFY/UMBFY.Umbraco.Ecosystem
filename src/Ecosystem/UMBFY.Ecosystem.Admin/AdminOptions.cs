namespace UMBFY.Ecosystem.Admin;

public sealed class AdminOptions
{
    public const string SectionName = "UMBFY:Admin";

    public string ApiBaseUrl { get; set; } = "http://localhost:5088/";

    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Directory for the data-protection key ring, relative to the content root (or absolute).
    /// Required on IIS and any host that recycles the process: without a persisted key ring the
    /// auth cookie keys are regenerated on recycle and every signed-in user is logged out.
    /// </summary>
    public string DataProtectionKeysPath { get; set; } = "App_Data/keys";
}
