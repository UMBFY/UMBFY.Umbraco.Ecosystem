namespace UMBFY.Umbraco.EnvironmentManager.Domain.Hosting;

/// <summary>
/// Descriptive hosting classification. Not authorization and not a required cloud dependency.
/// </summary>
public enum HostingProvider
{
    Unknown = 0,
    Azure = 1,
    Aws = 2,
    GoogleCloud = 3,
    Dedicated = 4,
    Vps = 5,
    OnPremises = 6,
    Container = 7,
    SharedHosting = 8,
    Docker = 9,
    Kubernetes = 10,
    Iis = 11,
    Nginx = 12,
}
