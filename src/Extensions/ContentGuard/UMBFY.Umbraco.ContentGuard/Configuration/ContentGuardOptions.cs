using System.ComponentModel.DataAnnotations;

namespace UMBFY.Umbraco.ContentGuard.Configuration;

public sealed class ContentGuardOptions
{
    public const string SectionName = ContentGuardConstants.OptionsSectionName;

    public bool Enabled { get; init; } = true;

    [Required]
    public SafeDeleteOptions SafeDelete { get; init; } = new();

    [Required]
    public PublishGuardOptions PublishGuard { get; init; } = new();

    [Required]
    public MultilingualValidationOptions MultilingualValidation { get; init; } = new();
}
