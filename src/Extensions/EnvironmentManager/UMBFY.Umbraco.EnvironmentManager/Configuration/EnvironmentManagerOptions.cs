using System.ComponentModel.DataAnnotations;

namespace UMBFY.Umbraco.EnvironmentManager.Configuration;

public sealed class EnvironmentManagerOptions
{
    public const string SectionName = EnvironmentManagerConstants.OptionsSectionName;

    /// <summary>Master switch for Environment Manager features.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Stable logical identity advertised by this installation to remote Environment Manager peers.
    /// Not derived from the site URL.
    /// </summary>
    [MaxLength(128)]
    public string LocalIdentity { get; set; } = "ENV-LOCAL";

    /// <summary>Configured environment type for this installation (explicit; never inferred from URL).</summary>
    public string LocalEnvironmentType { get; set; } = "Local";

    /// <summary>
    /// Incoming API key accepted by the read-only remote protocol API.
    /// Supply via configuration / user-secrets / environment variables — never store in package tables as plaintext.
    /// </summary>
    public string? RemoteApiKey { get; set; }

    /// <summary>When true, localhost HTTP endpoints are permitted for development only.</summary>
    public bool AllowHttpForLocalhost { get; set; } = true;

    /// <summary>Outbound connection timeout in seconds (bounded).</summary>
    [Range(1, 60)]
    public int ConnectionTimeoutSeconds { get; set; } = 15;

    /// <summary>When true, remote protocol GET endpoints accept requests without an API key (development only).</summary>
    public bool AllowUnauthenticatedRemoteReads { get; set; }

    /// <summary>
    /// Maximum successful snapshots retained per environment. 0 disables automatic pruning.
    /// Latest successful snapshot is always retained.
    /// </summary>
    [Range(0, 1000)]
    public int SnapshotRetentionCount { get; set; } = EnvironmentManagerConstants.DefaultSnapshotRetentionCount;

    /// <summary>
    /// Disposable live-validation fixture controls. Disabled by default.
    /// Mutates only the local Umbraco install when enabled — never remote peers.
    /// </summary>
    public LiveValidationOptions LiveValidation { get; set; } = new();
}

/// <summary>Options for ENV-02.1 disposable validation-host proof automation.</summary>
public sealed class LiveValidationOptions
{
    /// <summary>When false, live-validation endpoints and seeders are inert.</summary>
    public bool Enabled { get; set; }

    /// <summary>Stable GUID used for the local registry row during live capture persistence.</summary>
    public Guid LocalEnvironmentId { get; set; } = Guid.Parse("11111111-1111-4111-8111-111111111111");

    /// <summary>Document type alias used for controlled seed/mutation.</summary>
    [MaxLength(100)]
    public string DocumentTypeAlias { get; set; } = "env02Article";

    /// <summary>Property alias mutated between Snapshot B and C.</summary>
    [MaxLength(100)]
    public string MutatedPropertyAlias { get; set; } = "title";
}
