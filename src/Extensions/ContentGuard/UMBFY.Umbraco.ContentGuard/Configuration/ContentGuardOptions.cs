using System.ComponentModel.DataAnnotations;

namespace UMBFY.Umbraco.ContentGuard.Configuration;

public sealed class ContentGuardOptions
{
    public const string SectionName = ContentGuardConstants.OptionsSectionName;

    public bool Enabled { get; set; } = true;

    [Required]
    public SafeDeleteOptions SafeDelete { get; set; } = new();

    [Required]
    public PublishGuardOptions PublishGuard { get; set; } = new();

    [Required]
    public MultilingualValidationOptions MultilingualValidation { get; set; } = new();
}
