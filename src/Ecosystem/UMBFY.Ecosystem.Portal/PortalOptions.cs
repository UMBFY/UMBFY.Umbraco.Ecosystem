namespace UMBFY.Ecosystem.Portal;

public sealed class PortalOptions
{
    public const string SectionName = "UMBFY:Portal";

    public string ApiBaseUrl { get; set; } = "http://localhost:5088/";

    public int TimeoutSeconds { get; set; } = 30;
}
