namespace UMBFY.Ecosystem.Infrastructure.Options;

public sealed class EcosystemDbOptions
{
    public const string SectionName = "Ecosystem";

    public string? BootstrapToken { get; set; }

    public string AttachmentsPath { get; set; } = "Data/attachments";
}
