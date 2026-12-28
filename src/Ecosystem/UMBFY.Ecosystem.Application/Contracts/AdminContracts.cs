namespace UMBFY.Ecosystem.Application.Contracts;

public sealed class AdminAuthResponseDto
{
    public required Guid OperatorId { get; init; }
    public required string Email { get; init; }
    public required string DisplayName { get; init; }
    public required string Role { get; init; }
    public required string AccessToken { get; init; }
    public required string RefreshToken { get; init; }
    public DateTimeOffset AccessTokenExpiresUtc { get; init; }
    public Guid SessionId { get; init; }
}

public sealed class AdminOperatorDto
{
    public required Guid Id { get; init; }
    public required string Email { get; init; }
    public required string DisplayName { get; init; }
    public required string Role { get; init; }
    public required string Status { get; init; }
    public DateTimeOffset? LastLoginUtc { get; init; }
}

public sealed class AdminAttentionItemDto
{
    public required string Kind { get; init; }
    public required string Message { get; init; }
    public required string Severity { get; init; }
    public string? TargetType { get; init; }
    public string? TargetId { get; init; }
    public int Count { get; init; }
}

public sealed class AdminDashboardDto
{
    public required IReadOnlyList<AdminAttentionItemDto> NeedsAttention { get; init; }
    public int ActiveOrganizations { get; init; }
    public int ActiveInstallations { get; init; }
    public int ActiveSubscriptions { get; init; }
    public int ActiveLicenses { get; init; }
    public int OpenSupportRequests { get; init; }
    public int PublishedPackages { get; init; }
    public required IReadOnlyList<AdminAuditEventDto> RecentEvents { get; init; }
    public DateTimeOffset GeneratedUtc { get; init; }
}

public sealed class AdminPagedResultDto<T>
{
    public required IReadOnlyList<T> Items { get; init; }
    public int Total { get; init; }
    public int Skip { get; init; }
    public int Take { get; init; }
}

public sealed class AdminOrganizationSummaryDto
{
    public required Guid Id { get; init; }
    public required string Name { get; init; }
    public required string Status { get; init; }
    public DateTimeOffset CreatedUtc { get; init; }
    public int MemberCount { get; init; }
    public int InstallationCount { get; init; }
    public int OpenSupportCount { get; init; }
    public int ActiveSubscriptionCount { get; init; }
    public int ActiveLicenseCount { get; init; }
}

public sealed class AdminOrganizationDetailDto
{
    public required AdminOrganizationSummaryDto Summary { get; init; }
    public required IReadOnlyList<AdminMemberDto> Members { get; init; }
    public required IReadOnlyList<AdminInstallationSummaryDto> Installations { get; init; }
    public required IReadOnlyList<AdminSubscriptionSummaryDto> Subscriptions { get; init; }
    public required IReadOnlyList<AdminLicenseSummaryDto> Licenses { get; init; }
    public required IReadOnlyList<AdminSupportSummaryDto> Support { get; init; }
    public required IReadOnlyList<AdminInternalNoteDto> InternalNotes { get; init; }
    public required IReadOnlyList<string> Warnings { get; init; }

    /// <summary>Projected first-run onboarding checklist for support visibility.</summary>
    public OnboardingStatusDto? Onboarding { get; init; }
}

public sealed class AdminMemberDto
{
    public Guid UserId { get; init; }
    public required string Email { get; init; }
    public string? DisplayName { get; init; }
    public required string Role { get; init; }
    public required string Status { get; init; }
    public bool EmailVerified { get; init; }
    public DateTimeOffset? LastLoginUtc { get; init; }
}

public sealed class AdminInstallationSummaryDto
{
    public Guid Id { get; init; }
    public Guid OrganizationId { get; init; }
    public string? OrganizationName { get; init; }
    public string? DisplayName { get; init; }
    public string? Domain { get; init; }
    public required string Environment { get; init; }
    public string? UmbracoVersion { get; init; }
    public string? HubVersion { get; init; }
    public required string Status { get; init; }
    public required string Health { get; init; }
    public DateTimeOffset? LastSeenUtc { get; init; }
    public int PackageCount { get; init; }

    /// <summary><c>Licensed</c>, <c>Trial</c>, <c>Grace</c>, <c>Expired</c> or <c>None</c> (no licence covers it).</summary>
    public string LicenseState { get; init; } = "None";

    /// <summary>Packages that usable licences (licensed, trial, grace) cover for this installation.</summary>
    public IReadOnlyList<string> LicensedPackageIds { get; init; } = [];

    /// <summary>Package id and installed version, as last reported by the Hub.</summary>
    public IReadOnlyList<AdminInstallationPackageVersionDto> Packages { get; init; } = [];
}

public sealed class AdminInstallationPackageVersionDto
{
    public required string PackageId { get; init; }
    public required string Version { get; init; }
}

public sealed class AdminInstallationDetailDto
{
    public required AdminInstallationSummaryDto Summary { get; init; }
    public required IReadOnlyList<AdminInstallationPackageDto> Packages { get; init; }
    public required IReadOnlyList<AdminLicenseSummaryDto> Licenses { get; init; }
    public required IReadOnlyList<AdminPackageUpdateEvaluationDto> Updates { get; init; }
    public required IReadOnlyList<AdminInternalNoteDto> InternalNotes { get; init; }
}

public sealed class AdminInstallationPackageDto
{
    public required string PackageId { get; init; }
    public string? PackageName { get; init; }
    public required string InstalledVersion { get; init; }
    public string? LatestCompatibleVersion { get; init; }
    public required string ReportingStatus { get; init; }
    public required string UpdateStatus { get; init; }
}

public sealed class AdminPackageUpdateEvaluationDto
{
    public required string PackageId { get; init; }
    public string? PackageName { get; init; }
    public required string Status { get; init; }
    public string? InstalledVersion { get; init; }
    public string? LatestCompatibleVersion { get; init; }
    public required string Reason { get; init; }
    public bool SecurityUpdateAvailable { get; init; }
    public bool CriticalUpdateAvailable { get; init; }
}

public sealed class AdminSubscriptionSummaryDto
{
    public Guid Id { get; init; }
    public Guid OrganizationId { get; init; }
    public string? OrganizationName { get; init; }
    public string? ProductName { get; init; }
    public string? PlanName { get; init; }
    public required string Status { get; init; }
    public required string Provider { get; init; }
    public DateTimeOffset? CurrentPeriodEndUtc { get; init; }
    public string? EntitlementStatus { get; init; }
    public bool ReconciliationRequired { get; init; }
    public string? ReconciliationHint { get; init; }
}

public sealed class AdminLicenseSummaryDto
{
    public Guid Id { get; init; }
    public Guid OrganizationId { get; init; }
    public string? OrganizationName { get; init; }
    public string? ProductName { get; init; }
    public string? PackageId { get; init; }
    public Guid? InstallationId { get; init; }
    public required string Status { get; init; }
    public string? EntitlementStatus { get; init; }
    public DateTimeOffset? ValidToUtc { get; init; }
    public DateTimeOffset? GraceUntilUtc { get; init; }
}

public sealed class AdminSupportSummaryDto
{
    public Guid Id { get; init; }
    public Guid? OrganizationId { get; init; }
    public string? OrganizationName { get; init; }
    public string? PackageId { get; init; }
    public Guid? InstallationId { get; init; }
    public required string Type { get; init; }
    public required string Title { get; init; }
    public required string Status { get; init; }
    public string? Severity { get; init; }
    public Guid? AssignedOperatorId { get; init; }
    public string? AssignedOperatorEmail { get; init; }

    /// <summary>Who it is assigned to, as a person rather than an identifier.</summary>
    public string? AssignedOperatorName { get; init; }

    /// <summary>Their role, so it is clear whether the right kind of person has it.</summary>
    public string? AssignedOperatorRole { get; init; }
    public DateTimeOffset CreatedUtc { get; init; }
    public DateTimeOffset UpdatedUtc { get; init; }
}

public sealed class AdminSupportDetailDto
{
    public required AdminSupportSummaryDto Summary { get; init; }
    public required string Description { get; init; }
    public bool DiagnosticsIncluded { get; init; }
    public required IReadOnlyList<AdminInternalNoteDto> InternalNotes { get; init; }
    public IReadOnlyList<SupportPublicReplyDto> PublicReplies { get; init; } = [];
}

public sealed class SupportPublicReplyDto
{
    public Guid Id { get; init; }
    public Guid SupportSubmissionId { get; init; }
    public required string Body { get; init; }
    public Guid? AuthorOperatorId { get; init; }
    public string? AuthorOperatorEmail { get; init; }
    public DateTimeOffset CreatedUtc { get; init; }
}

public sealed class AdminInternalNoteDto
{
    public Guid Id { get; init; }
    public required string TargetType { get; init; }
    public required string TargetId { get; init; }
    public required string AuthorEmail { get; init; }
    public required string Body { get; init; }
    public DateTimeOffset CreatedUtc { get; init; }
}

public sealed class AdminAuditEventDto
{
    public Guid Id { get; init; }
    public DateTimeOffset TimestampUtc { get; init; }
    public Guid? OperatorId { get; init; }
    public string? OperatorEmail { get; init; }
    public required string Action { get; init; }
    public required string TargetType { get; init; }
    public string? TargetId { get; init; }
    public required string Outcome { get; init; }
    public string? Reason { get; init; }
    public string? CorrelationId { get; init; }
}

public sealed class AdminReleaseSummaryDto
{
    public Guid Id { get; init; }
    public required string PackageId { get; init; }
    public required string Version { get; init; }
    public required string Channel { get; init; }
    public required string Status { get; init; }
    public required string SupportStatus { get; init; }
    public required string SupportedUmbracoRange { get; init; }
    public DateTimeOffset? ReleasedUtc { get; init; }
    public bool IsSecurityUpdate { get; init; }
    public bool IsCritical { get; init; }
    public bool IsBreakingChange { get; init; }
}

public sealed class AdminProductSummaryDto
{
    public Guid Id { get; init; }
    public required string Name { get; init; }
    public required string Sku { get; init; }
    public string? PackageId { get; init; }
    public required string Status { get; init; }
    public int PlanCount { get; init; }
}

public sealed class AdminOperationJobDto
{
    public required string JobType { get; init; }
    public required string Status { get; init; }
    public DateTimeOffset? LastRunUtc { get; init; }
    public int PendingCount { get; init; }
    public int FailedCount { get; init; }
    public int DeadLetterCount { get; init; }
    public string? LastErrorCategory { get; init; }
    public bool CanRetry { get; init; }
}

public sealed class AdminDatabaseStatusDto
{
    public required string Provider { get; init; }
    public required string Status { get; init; }
    public required string BackupMode { get; init; }
    public bool SupportsAppInitiatedBackup { get; init; }
    public bool SupportsManagedPointInTimeRestore { get; init; }
    public string? Notes { get; init; }
    public DateTimeOffset? LastSuccessfulBackupUtc { get; init; }
    public DateTimeOffset? LastFailedBackupUtc { get; init; }
    public string? LastBackupFileName { get; init; }
    public DateTimeOffset? LastBackupVerificationUtc { get; init; }
    public bool? LastBackupVerificationSucceeded { get; init; }
}

public sealed class AdminOperationalStatusDto
{
    public required string ApiStatus { get; init; }
    public required string DatabaseStatus { get; init; }
    public required string OutboxStatus { get; init; }
    public int OutboxPending { get; init; }
    public int OutboxDeadLetter { get; init; }
    public double OutboxOldestPendingSeconds { get; init; }
    public required string BackupStatus { get; init; }
    public required string BackupMode { get; init; }
    public required string DatabaseProvider { get; init; }
    public DateTimeOffset? LastSuccessfulBackupUtc { get; init; }
    public DateTimeOffset? LastRestoreVerificationUtc { get; init; }
    public bool? LastRestoreVerificationSucceeded { get; init; }
    public IReadOnlyList<AdminOperationalAlertDto> ActiveAlerts { get; init; } = [];
}

public sealed class AdminOperationalAlertDto
{
    public required string DedupeKey { get; init; }
    public required string Title { get; init; }
    public required string Severity { get; init; }
    public required string Category { get; init; }
    public int Count { get; init; }
    public DateTimeOffset LastSeenUtc { get; init; }
}

public sealed class AdminOutboxMessageDto
{
    public Guid Id { get; init; }
    public required string Type { get; init; }
    public required string Status { get; init; }
    public int Attempts { get; init; }
    public DateTimeOffset CreatedUtc { get; init; }
    public DateTimeOffset? LastAttemptUtc { get; init; }
    public string? ErrorCategory { get; init; }
    public string? CorrelationId { get; init; }
    public string? TargetReference { get; init; }
    public bool CanRetry { get; init; }
    public bool CanAcknowledge { get; init; }
}

public sealed class AdminBackupStatusDto
{
    public required string Provider { get; init; }
    public required string BackupMode { get; init; }
    public required string Status { get; init; }
    public bool SupportsAppInitiatedBackup { get; init; }
    public bool SupportsManagedPointInTimeRestore { get; init; }
    public DateTimeOffset? LastSuccessfulBackupUtc { get; init; }
    public DateTimeOffset? LastFailedBackupUtc { get; init; }
    public string? LastBackupFileName { get; init; }
    public DateTimeOffset? LastRestoreVerificationUtc { get; init; }
    public bool? LastRestoreVerificationSucceeded { get; init; }
    public int RetentionDays { get; init; }
    public required string ProviderHint { get; init; }
    public string? Notes { get; init; }
}

public sealed class AdminFeedbackSummaryDto
{
    public Guid Id { get; init; }
    public required string Type { get; init; }
    public required string Title { get; init; }
    public required string Status { get; init; }
    public string? PackageId { get; init; }
    public Guid? OrganizationId { get; init; }
    public DateTimeOffset CreatedUtc { get; init; }
}

public sealed class AdminRatingSummaryDto
{
    public required string PackageId { get; init; }
    public double AverageScore { get; init; }
    public int ResponseCount { get; init; }
}

public sealed class AdminSearchResultDto
{
    public required string Type { get; init; }
    public required string Id { get; init; }
    public required string Title { get; init; }
    public string? Subtitle { get; init; }
}


/// <summary>An operator, for pickers and for showing who did what.</summary>
public sealed class AdminOperatorSummaryDto
{
    public required Guid Id { get; init; }

    public required string DisplayName { get; init; }

    public required string Email { get; init; }

    public required string Role { get; init; }

    public required string Status { get; init; }

    /// <summary>False for a disabled or locked account, which should not be given new work.</summary>
    public required bool Assignable { get; init; }
}
