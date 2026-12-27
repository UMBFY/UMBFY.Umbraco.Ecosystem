using System.ComponentModel.DataAnnotations;
using UMBFY.Umbraco.EnvironmentManager.Domain.Approval;
using UMBFY.Umbraco.EnvironmentManager.Domain.Hosting;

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
    /// Optional stable instance identifier for this application node (distinct from <see cref="LocalIdentity"/>).
    /// When unset, machine/container environment variables or a process-scoped value is used.
    /// </summary>
    [MaxLength(128)]
    public string? NodeInstanceIdentity { get; set; }

    /// <summary>Descriptive hosting classification — not authorization.</summary>
    public HostingProvider HostingProvider { get; set; } = HostingProvider.Unknown;

    /// <summary>
    /// Incoming API key accepted by the remote protocol API. It reads, and deploys here while
    /// <see cref="AllowInboundDeployments"/> is on.
    /// Supply via configuration / user-secrets / environment variables — never store in package tables as plaintext.
    /// </summary>
    public string? RemoteApiKey { get; set; }

    /// <summary>
    /// Whether other sites may change this one. Off by default: a site is read-only to its peers until someone
    /// here decides otherwise, whatever key they hold.
    /// </summary>
    public bool AllowInboundDeployments { get; set; }

    /// <summary>When true, localhost HTTP endpoints are permitted for development only.</summary>
    public bool AllowHttpForLocalhost { get; set; } = true;

    /// <summary>
    /// When true, administrators may register private-network HTTP(S) targets (10/8, 172.16/12, 192.168/16, ULA).
    /// Default false — fail closed against SSRF to private ranges unless explicitly enabled.
    /// </summary>
    public bool AllowPrivateNetworkEndpoints { get; set; }

    /// <summary>Outbound connection timeout in seconds (bounded).</summary>
    [Range(1, 60)]
    public int ConnectionTimeoutSeconds { get; set; } = 15;

    /// <summary>
    /// When true, licences signed with the repository test key (<c>env14-test-2026</c>) are accepted outside Development.
    /// Its private key is in source control, so it is never trusted in Production, whatever this says.
    /// </summary>
    public bool TrustTestLicenseKey { get; set; }

    /// <summary>
    /// Additional trusted licence signing keys, as public PEM.
    ///
    /// The package ships a production public key when one is embedded. This list lets an
    /// installation trust a new key without waiting for a package release, which is what makes
    /// key rotation possible: publish the next key here, re-sign, then retire the old one.
    ///
    /// Public halves only. A private key here would be a private key in configuration.
    /// </summary>
    public IList<LicenseSigningKeyOptions> LicenseSigningKeys { get; set; } = [];

    /// <summary>When true, remote protocol GET endpoints accept requests without an API key (development only).</summary>
    public bool AllowUnauthenticatedRemoteReads { get; set; }

    /// <summary>
    /// Maximum successful snapshots retained per environment. 0 disables automatic pruning.
    /// Latest successful snapshot is always retained.
    /// </summary>
    [Range(0, 1000)]
    public int SnapshotRetentionCount { get; set; } = EnvironmentManagerConstants.DefaultSnapshotRetentionCount;

    /// <summary>
    /// When true (default), multi-node environments with only Partial topology confidence block promotion.
    /// </summary>
    public bool RequireConfirmedClusterTopologyForMutation { get; set; } = true;

    /// <summary>What has to happen before a deployment runs, per type of target.</summary>
    public DeploymentRuleOptions DeploymentRules { get; set; } = new();

    /// <summary>
    /// How promotion plans are approved. Defaults keep the existing behaviour: one approval, and the
    /// person who requested it cannot give it.
    /// </summary>
    public ApprovalOptions Approval { get; set; } = new();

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

    /// <summary>
    /// Optional path to an RS256 private PEM used only by live-validation licensing proofs.
    /// Must never be set in production. Ignored unless <see cref="Enabled"/> is true.
    /// </summary>
    [MaxLength(1024)]
    public string? TestLicensePrivateKeyPath { get; set; }
}

/// <summary>A trusted licence signing key supplied through configuration.</summary>
public sealed class LicenseSigningKeyOptions
{
    /// <summary>The key id a licence envelope names, e.g. <c>env14-2026</c>.</summary>
    [Required]
    public string KeyId { get; set; } = string.Empty;

    /// <summary>The PUBLIC key, PEM encoded. Never a private key.</summary>
    [Required]
    public string PublicKeyPem { get; set; } = string.Empty;
}

/// <summary>
/// Approval rules for promotion plans.
/// </summary>
/// <remarks>
/// These were fixed in code: the evaluator always fell back to its default policy, nothing ever
/// supplied another, and the default forbids approving your own plan. On a site with one operator —
/// a solo developer or a small agency, which is most of them — that made every promotion permanently
/// unapprovable: the request could be raised and then nobody existed who could approve it.
///
/// The defaults here are the previous behaviour exactly, so a team sees no change and only someone
/// who needs to opt out has to know this section exists.
/// </remarks>
public sealed class ApprovalOptions
{
    /// <summary>Configuration key of <see cref="RequesterCanApproveOwnPlan"/>, relative to the options section.</summary>
    internal const string RequesterCanApproveOwnPlanKey =
        nameof(EnvironmentManagerOptions.Approval) + ":" + nameof(RequesterCanApproveOwnPlan);

    /// <summary>
    /// Whether the person who requested a promotion may also approve it.
    /// </summary>
    /// <remarks>
    /// Off by default. Turning it on is a deliberate choice to trade the second pair of eyes for
    /// being able to ship alone; the audit trail still records that the same person did both.
    /// </remarks>
    public bool RequesterCanApproveOwnPlan { get; set; }

    /// <summary>Approvals needed for a change with no elevated risk.</summary>
    public int StandardRequiredApprovals { get; set; } = 1;

    /// <summary>Approvals needed for a high-risk change.</summary>
    public int HighRiskRequiredApprovals { get; set; } = 1;

    /// <summary>Approvals needed for a destructive change.</summary>
    public int DestructiveRequiredApprovals { get; set; } = 1;

    /// <summary>
    /// Builds the policy the governance evaluator runs on.
    /// </summary>
    /// <remarks>
    /// The mapping lives here rather than in the composer so that it can be tested: the composer
    /// needs an Umbraco builder to construct, and the bug this replaced was precisely that nothing
    /// carried configuration into the policy — the evaluator fell back to its own default, which
    /// forbids self-approval, so a single-operator site could never approve anything it requested.
    /// </remarks>
    public ApprovalPolicy ToPolicy() => new(
        ApprovalPolicyVersion.CurrentLabel,
        standardRequiredApprovals: StandardRequiredApprovals,
        highRiskRequiredApprovals: HighRiskRequiredApprovals,
        destructiveRequiredApprovals: DestructiveRequiredApprovals,
        requesterCanApproveOwnPlan: RequesterCanApproveOwnPlan);
}
