namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class InstallationPackage
{
    public Guid InstallationId { get; set; }

    public required string PackageId { get; set; }

    public required string Version { get; set; }

    public Installation? Installation { get; set; }
}
