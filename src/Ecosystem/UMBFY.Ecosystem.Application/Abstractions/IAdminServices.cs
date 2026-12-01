using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IAdminTokenService
{
    string CreateAccessToken(Guid operatorId, string email, OperatorRole role, string securityStamp, out DateTimeOffset expiresUtc);

    bool TryValidateSecurityStamp(string? tokenSecurityStamp, string currentSecurityStamp);
}

public interface IAdminAuthService
{
    Task<AdminAuthResponseDto?> LoginAsync(string email, string password, string? ip, string? userAgent, CancellationToken cancellationToken = default);

    Task<AdminAuthResponseDto?> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default);

    Task LogoutAsync(Guid sessionId, Guid operatorId, CancellationToken cancellationToken = default);

    Task<AdminOperatorDto?> GetMeAsync(Guid operatorId, CancellationToken cancellationToken = default);
}

public interface IAdminAuditService
{
    Task WriteAsync(
        Guid? operatorId,
        string? operatorEmail,
        string action,
        string targetType,
        string? targetId,
        AdminAuditOutcome outcome,
        string? reason = null,
        string? correlationId = null,
        string? detailJson = null,
        CancellationToken cancellationToken = default);

    Task<AdminPagedResultDto<AdminAuditEventDto>> QueryAsync(
        string? operatorEmail,
        string? action,
        string? targetType,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        int skip,
        int take,
        CancellationToken cancellationToken = default);
}

public interface IAdminDashboardService
{
    Task<AdminDashboardDto> GetAsync(CancellationToken cancellationToken = default);
}

public interface IAdminOrganizationQueryService
{
    Task<AdminPagedResultDto<AdminOrganizationSummaryDto>> SearchAsync(string? query, int skip, int take, CancellationToken cancellationToken = default);

    Task<AdminOrganizationDetailDto?> GetAsync(Guid organizationId, CancellationToken cancellationToken = default);
}

public interface IAdminInstallationQueryService
{
    Task<AdminPagedResultDto<AdminInstallationSummaryDto>> ListAsync(
        string? health,
        string? environment,
        string? query,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// As <see cref="ListAsync(string?, string?, string?, int, int, CancellationToken)"/>, also filtered by licence state
    /// (<c>Licensed</c>, <c>Trial</c>, <c>Grace</c>, <c>Expired</c>, <c>None</c>, or <c>Unlicensed</c> for None and Expired) and
    /// by an installed package id.
    /// </summary>
    Task<AdminPagedResultDto<AdminInstallationSummaryDto>> ListAsync(
        string? health,
        string? environment,
        string? query,
        string? license,
        string? packageId,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<AdminInstallationDetailDto?> GetAsync(Guid installationId, CancellationToken cancellationToken = default);
}

public interface IAdminCommerceQueryService
{
    Task<AdminPagedResultDto<AdminSubscriptionSummaryDto>> ListSubscriptionsAsync(string? status, int skip, int take, CancellationToken cancellationToken = default);

    Task<AdminSubscriptionSummaryDto?> GetSubscriptionAsync(Guid subscriptionId, CancellationToken cancellationToken = default);

    Task RetryReconciliationAsync(Guid operatorId, string operatorEmail, Guid? subscriptionId, string? reason, CancellationToken cancellationToken = default);
}

public interface IAdminLicenseOpsService
{
    Task<AdminPagedResultDto<AdminLicenseSummaryDto>> ListAsync(string? status, int skip, int take, CancellationToken cancellationToken = default);

    Task<AdminLicenseSummaryDto?> GetAsync(Guid licenseId, CancellationToken cancellationToken = default);

    Task RevokeAsync(Guid operatorId, string operatorEmail, Guid licenseId, string reason, CancellationToken cancellationToken = default);

    Task SuspendAsync(Guid operatorId, string operatorEmail, Guid licenseId, string reason, CancellationToken cancellationToken = default);

    Task ResumeAsync(Guid operatorId, string operatorEmail, Guid licenseId, string reason, CancellationToken cancellationToken = default);

    Task ReconcileAsync(Guid operatorId, string operatorEmail, Guid licenseId, string? reason, CancellationToken cancellationToken = default);
}

public interface IAdminReleaseOpsService
{
    Task<AdminPagedResultDto<AdminReleaseSummaryDto>> ListAsync(string? packageId, string? status, int skip, int take, CancellationToken cancellationToken = default);

    Task<AdminReleaseSummaryDto> UpsertDraftOrPublishAsync(Guid operatorId, string operatorEmail, PublishPackageReleaseRequest request, CancellationToken cancellationToken = default);

    Task PublishAsync(Guid operatorId, string operatorEmail, Guid releaseId, CancellationToken cancellationToken = default);

    Task DeprecateAsync(Guid operatorId, string operatorEmail, Guid releaseId, string? reason, CancellationToken cancellationToken = default);

    Task WithdrawAsync(Guid operatorId, string operatorEmail, Guid releaseId, string reason, CancellationToken cancellationToken = default);
}

public interface IAdminSupportOpsService
{
    Task<AdminPagedResultDto<AdminSupportSummaryDto>> ListAsync(string? status, int skip, int take, CancellationToken cancellationToken = default);

    /// <summary>
    /// The operators a ticket can be given to, so assigning is a choice from a list rather than a
    /// pasted identifier.
    /// </summary>
    Task<IReadOnlyList<AdminOperatorSummaryDto>> ListOperatorsAsync(CancellationToken cancellationToken = default);

    Task<AdminSupportDetailDto?> GetAsync(Guid submissionId, CancellationToken cancellationToken = default);

    Task SetStatusAsync(Guid operatorId, string operatorEmail, Guid submissionId, string status, CancellationToken cancellationToken = default);

    Task AssignAsync(Guid operatorId, string operatorEmail, Guid submissionId, Guid assigneeOperatorId, CancellationToken cancellationToken = default);

    /// <summary>Creates a customer-visible reply and publishes SupportReplyAdded. Internal notes must not use this path.</summary>
    Task<SupportPublicReplyDto> AddPublicReplyAsync(
        Guid operatorId,
        string operatorEmail,
        Guid submissionId,
        string body,
        CancellationToken cancellationToken = default);
}

public interface IAdminFeedbackQueryService
{
    Task<AdminPagedResultDto<AdminFeedbackSummaryDto>> ListAsync(int skip, int take, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminRatingSummaryDto>> RatingsAsync(CancellationToken cancellationToken = default);
}

public interface IAdminCatalogQueryService
{
    Task<IReadOnlyList<AdminProductSummaryDto>> ListProductsAsync(CancellationToken cancellationToken = default);
}

public interface IAdminOperationsService
{
    Task<IReadOnlyList<AdminOperationJobDto>> ListJobsAsync(CancellationToken cancellationToken = default);

    Task<AdminDatabaseStatusDto> GetDatabaseStatusAsync(CancellationToken cancellationToken = default);

    Task<AdminOperationalStatusDto> GetStatusAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminOutboxMessageDto>> ListOutboxAsync(int take = 50, CancellationToken cancellationToken = default);

    Task AcknowledgeOutboxAsync(Guid messageId, Guid operatorId, string operatorEmail, CancellationToken cancellationToken = default);

    Task RetryOutboxAsync(Guid operatorId, string operatorEmail, CancellationToken cancellationToken = default);

    Task RetryReconciliationAsync(Guid operatorId, string operatorEmail, CancellationToken cancellationToken = default);

    Task<AdminBackupStatusDto> GetBackupStatusAsync(CancellationToken cancellationToken = default);

    Task TriggerBackupAsync(Guid operatorId, string operatorEmail, CancellationToken cancellationToken = default);

    Task VerifyBackupAsync(Guid operatorId, string operatorEmail, CancellationToken cancellationToken = default);
}

public interface IAdminInternalNoteService
{
    Task<IReadOnlyList<AdminInternalNoteDto>> ListAsync(string targetType, string targetId, CancellationToken cancellationToken = default);

    Task<AdminInternalNoteDto> AddAsync(Guid operatorId, string operatorEmail, string targetType, string targetId, string body, CancellationToken cancellationToken = default);
}

public interface IAdminSearchService
{
    Task<IReadOnlyList<AdminSearchResultDto>> SearchAsync(string query, int take = 20, CancellationToken cancellationToken = default);
}
