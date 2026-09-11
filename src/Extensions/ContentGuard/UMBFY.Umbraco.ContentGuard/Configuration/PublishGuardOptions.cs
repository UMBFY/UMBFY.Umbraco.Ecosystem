using System.ComponentModel.DataAnnotations;
using UMBFY.Umbraco.ContentGuard.SafeDelete;

namespace UMBFY.Umbraco.ContentGuard.Configuration;

public sealed class PublishGuardOptions
{
    public bool Enabled { get; set; } = true;

    [EnumDataType(typeof(SafeDeletePolicyMode))]
    public SafeDeletePolicyMode Policy { get; set; } = SafeDeletePolicyMode.RequireConfirmation;

    [Range(30, 3600)]
    public int ConfirmationTtlSeconds { get; set; } = 300;

    [Range(1, 100)]
    public int VisibleTake { get; set; } = 25;
}
