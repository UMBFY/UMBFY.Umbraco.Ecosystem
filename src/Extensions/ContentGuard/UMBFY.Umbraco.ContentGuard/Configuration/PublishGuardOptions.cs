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

    /// <summary>
    /// How long a publish waits for the dependency index to finish its first build before the guard decides.
    /// On a fresh install the bootstrap rebuild runs in the background after the host starts, so a publish that
    /// arrives first would otherwise meet an index that has never been built and be refused as IndexUnhealthy.
    /// Waiting makes the verdict rest on real dependency data; it never permits a publish the index refuses.
    /// Set to 0 to decide immediately.
    /// </summary>
    [Range(0, 600)]
    public int IndexInitializationWaitSeconds { get; set; } = 60;
}
