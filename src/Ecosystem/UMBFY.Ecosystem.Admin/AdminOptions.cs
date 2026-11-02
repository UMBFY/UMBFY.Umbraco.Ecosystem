namespace UMBFY.Ecosystem.Admin;

public sealed class AdminOptions
{
    public const string SectionName = "UMBFY:Admin";

    public string ApiBaseUrl { get; set; } = "http://localhost:5088/";

    public int TimeoutSeconds { get; set; } = 30;
}
