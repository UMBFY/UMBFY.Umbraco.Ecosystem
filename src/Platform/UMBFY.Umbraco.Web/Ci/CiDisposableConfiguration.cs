namespace UMBFY.Umbraco.Web;

/// <summary>
/// Applies disposable CI settings after channel JSON so a test process can override
/// the validation host without changing normal local runs.
/// </summary>
internal static class CiDisposableConfiguration
{
    public const string EnvironmentVariable = "UMBFY_CI_DISPOSABLE";

    public static bool IsEnabled =>
        string.Equals(Environment.GetEnvironmentVariable(EnvironmentVariable), "true", StringComparison.OrdinalIgnoreCase);

    public static void Apply(WebApplicationBuilder builder)
    {
        if (!IsEnabled)
        {
            return;
        }

        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        AddIfPresent(values, "ConnectionStrings:umbracoDbDSN", Environment.GetEnvironmentVariable("ConnectionStrings__umbracoDbDSN"));
        AddIfPresent(values, "ConnectionStrings:umbracoDbDSN_ProviderName", Environment.GetEnvironmentVariable("ConnectionStrings__umbracoDbDSN_ProviderName"));
        AddIfPresent(values, "Umbraco:CMS:WebRouting:UmbracoApplicationUrl", Environment.GetEnvironmentVariable("UMBFY_CI_PUBLIC_URL"));
        AddIfPresent(values, "Umbraco:CMS:Unattended:UnattendedUserEmail", Environment.GetEnvironmentVariable("UMBFY_CI_ADMIN_EMAIL"));
        AddIfPresent(values, "Umbraco:CMS:Unattended:UnattendedUserName", Environment.GetEnvironmentVariable("UMBFY_CI_ADMIN_EMAIL"));
        AddIfPresent(values, "Umbraco:CMS:Unattended:UnattendedUserPassword", Environment.GetEnvironmentVariable("UMBFY_CI_ADMIN_PASSWORD"));
        values["Umbraco:CMS:Unattended:InstallUnattended"] = "true";
        values["Umbraco:CMS:Unattended:UpgradeUnattended"] = "true";
        values["Umbraco:CMS:Unattended:UnattendedTelemetryLevel"] = "Minimal";
        values["Umbraco:CMS:Global:InstallMissingDatabase"] = "true";
        values["Umbraco:CMS:Global:HideTopLevelNodeFromPath"] = "true";
        values["Umbraco:CMS:Global:UseHttps"] = "false";
        values["Umbraco:CMS:ModelsBuilder:ModelsMode"] = "Nothing";
        // A fresh database has no trusted Content Guard index. Publish Guard fail-closes that
        // state, which cancels the synthetic seed. The dashboard scenario still opens the package.
        values["UMBFY:ContentGuard:PublishGuard:Enabled"] = "false";
        builder.Configuration.AddInMemoryCollection(values);
        Console.WriteLine("[UMBFY] Disposable CI host overlay applied. Publish Guard is disabled for this process. Credentials are not logged.");
    }

    private static void AddIfPresent(IDictionary<string, string?> values, string key, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            values[key] = value;
        }
    }
}
