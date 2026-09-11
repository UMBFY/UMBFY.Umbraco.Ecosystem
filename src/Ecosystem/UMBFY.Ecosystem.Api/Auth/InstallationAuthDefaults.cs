namespace UMBFY.Ecosystem.Api.Auth;

public static class InstallationAuthDefaults
{
    public const string InstallationKeyHeader = "X-UMBFY-Installation-Key";
    public const string InstallationCredentialHeader = "X-UMBFY-Installation-Credential";
    public const string BootstrapTokenHeader = "X-UMBFY-Bootstrap-Token";
    public const string InstallationSchemePrefix = "Installation ";
    public const string HttpContextInstallationIdItem = "UmbfyInstallationId";
    public const string HttpContextInstallationKeyItem = "UmbfyInstallationKey";
}
