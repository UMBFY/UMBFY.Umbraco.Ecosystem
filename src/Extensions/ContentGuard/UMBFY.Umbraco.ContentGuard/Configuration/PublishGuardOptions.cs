using System.ComponentModel.DataAnnotations;
using UMBFY.Umbraco.ContentGuard.SafeDelete;

namespace UMBFY.Umbraco.ContentGuard.Configuration;

public sealed class PublishGuardOptions
{
    public bool Enabled { get; init; } = true;

    [EnumDataType(typeof(SafeDeletePolicyMode))]
    public SafeDeletePolicyMode Policy { get; init; } = SafeDeletePolicyMode.RequireConfirmation;

    [Range(30, 3600)]
    public int ConfirmationTtlSeconds { get; init; } = 300;

    [Range(1, 100)]
    public int VisibleTake { get; init; } = 25;
}
