using System.ComponentModel.DataAnnotations;
using UMBFY.Umbraco.ContentGuard.SafeDelete;

namespace UMBFY.Umbraco.ContentGuard.Configuration;

public sealed class SafeDeleteOptions
{
    public bool Enabled { get; init; } = true;

    /// <summary>
    /// Default: RequireConfirmation — referenced items need a server-verified confirmation.
    /// </summary>
    [EnumDataType(typeof(SafeDeletePolicyMode))]
    public SafeDeletePolicyMode Policy { get; init; } = SafeDeletePolicyMode.RequireConfirmation;

    /// <summary>
    /// How long a confirmation ticket remains valid (seconds).
    /// </summary>
    [Range(30, 3600)]
    public int ConfirmationTtlSeconds { get; init; } = 300;

    /// <summary>
    /// Max visible dependency rows returned with an evaluation response.
    /// </summary>
    [Range(1, 100)]
    public int VisibleTake { get; init; } = 25;
}
