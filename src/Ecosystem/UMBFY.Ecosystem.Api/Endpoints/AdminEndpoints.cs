using System.Security.Claims;
using UMBFY.Ecosystem.Api.Auth;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
namespace UMBFY.Ecosystem.Api.Endpoints;

public static class AdminEndpoints
{
    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder admin = app.MapGroup("/api/admin/v1").RequireRateLimiting("api");

        RouteGroupBuilder auth = admin.MapGroup("/auth").RequireRateLimiting("admin-auth");
        auth.MapPost("/login", LoginAsync);
        auth.MapPost("/refresh", RefreshAsync);
        auth.MapPost("/logout", LogoutAsync).RequireAuthorization(AdminAuthDefaults.AdminRead);
        auth.MapGet("/me", MeAsync).RequireAuthorization(AdminAuthDefaults.AdminRead);

        RouteGroupBuilder read = admin.MapGroup(string.Empty).RequireAuthorization(AdminAuthDefaults.AdminRead);
        read.MapGet("/dashboard", GetDashboardAsync);
        read.MapGet("/search", SearchAsync);
        read.MapGet("/organizations", ListOrganizationsAsync);
        read.MapGet("/organizations/{id:guid}", GetOrganizationAsync);
        read.MapGet("/installations", ListInstallationsAsync);
        read.MapGet("/installations/{id:guid}", GetInstallationAsync);
        read.MapGet("/usage", GetUsageAsync);
        read.MapGet("/usage/connected", GetConnectedUsageAsync);
        read.MapGet("/subscriptions", ListSubscriptionsAsync);
        read.MapGet("/subscriptions/{id:guid}", GetSubscriptionAsync);
        read.MapGet("/licenses", ListLicensesAsync);
        read.MapGet("/licenses/{id:guid}", GetLicenseAsync);
        read.MapGet("/releases", ListReleasesAsync);
        read.MapGet("/support", ListSupportAsync);
        read.MapGet("/support/{id:guid}", GetSupportAsync);
        read.MapGet("/operators", ListOperatorsAsync);
        read.MapGet("/packages", ListCatalogPackagesAsync);
        read.MapGet("/feedback", ListFeedbackAsync);
        read.MapGet("/ratings", ListRatingsAsync);
        read.MapGet("/products", ListProductsAsync);
        read.MapGet("/products/{id:guid}", GetProductAsync);
        read.MapGet("/plans/{id:guid}", GetPlanAsync);
        read.MapGet("/plans/{id:guid}/bundle", GetBundleAsync);
        read.MapGet("/payment-providers/{provider}/status", GetPaymentProviderStatusAsync);
        read.MapGet("/payment-providers/events", ListPaymentEventsAsync);
        read.MapGet("/operations/jobs", ListJobsAsync);
        read.MapGet("/operations/database", GetDatabaseStatusAsync);
        read.MapGet("/operations/status", GetOperationsStatusAsync);
        read.MapGet("/operations/outbox", ListOutboxAsync);
        read.MapGet("/operations/backups", GetBackupStatusAsync);
        read.MapGet("/notes", ListNotesAsync);
        read.MapGet("/audit", QueryAuditAsync);
        read.MapGet("/notifications", ListNotificationsAsync);
        read.MapGet("/notifications/{id:guid}", GetNotificationAsync);

        RouteGroupBuilder support = admin.MapGroup(string.Empty).RequireAuthorization(AdminAuthDefaults.AdminSupport);
        support.MapPost("/support/{id:guid}/status", SetSupportStatusAsync);
        support.MapPost("/support/{id:guid}/assign", AssignSupportAsync);
        support.MapPost("/support/{id:guid}/public-replies", AddSupportPublicReplyAsync);
        support.MapPost("/notes", AddNoteAsync);

        RouteGroupBuilder finance = admin.MapGroup(string.Empty).RequireAuthorization(AdminAuthDefaults.AdminFinance);
        finance.MapPost("/catalog/quick-setup", QuickSetupProductAsync);
        finance.MapPost("/catalog/sync-packages", SyncPackagesAsync);
        finance.MapPost("/products", CreateProductAsync);
        finance.MapPut("/products/{id:guid}", UpdateProductAsync);
        finance.MapPost("/products/{id:guid}/activate", ActivateProductAsync);
        finance.MapPost("/products/{id:guid}/retire", RetireProductAsync);
        finance.MapPost("/products/{id:guid}/plans", CreatePlanAsync);
        finance.MapPut("/plans/{id:guid}", UpdatePlanAsync);
        finance.MapPut("/plans/{id:guid}/capabilities", UpdatePlanCapabilitiesAsync);
        finance.MapPut("/plans/{id:guid}/allowances", UpdatePlanAllowancesAsync);
        finance.MapPost("/plans/{id:guid}/bundle/items", AddBundleItemAsync);
        finance.MapDelete("/plans/{id:guid}/bundle/items/{includedPlanId:guid}", RemoveBundleItemAsync);
        finance.MapPost("/plans/{id:guid}/activate", ActivatePlanAsync);
        finance.MapPost("/plans/{id:guid}/retire", RetirePlanAsync);
        finance.MapPost("/plans/{id:guid}/prices", CreatePriceAsync);
        finance.MapPost("/prices/{id:guid}/publish", PublishPriceAsync);
        finance.MapPost("/prices/{id:guid}/retire", RetirePriceAsync);
        finance.MapPost("/prices/{id:guid}/sync", SyncPriceAsync);
        finance.MapPost("/entitlements/grant", GrantEntitlementAsync);
        finance.MapPost("/payment-providers/{provider}/test", TestPaymentProviderAsync);
        finance.MapGet("/licence-keys", GetLicenceKeysAsync);
        finance.MapPost("/licence-keys", IssueLicenceKeyAsync);
        finance.MapPost("/subscriptions/reconcile", ReconcileSubscriptionsAsync);
        finance.MapPost("/licenses/{id:guid}/reconcile", ReconcileLicenseAsync);
        finance.MapGet("/finance/overview", GetFinanceOverviewAsync);
        finance.MapGet("/finance/purchases", ListFinancePurchasesAsync);
        finance.MapGet("/finance/purchases/{id:guid}", GetFinancePurchaseAsync);
        finance.MapGet("/finance/invoices", ListFinanceInvoicesAsync);
        finance.MapGet("/finance/invoices/{id:guid}", GetFinanceInvoiceAsync);
        finance.MapGet("/finance/payments", ListFinancePaymentsAsync);
        finance.MapGet("/finance/dunning", ListFinanceDunningAsync);
        finance.MapGet("/finance/dunning/{id:guid}", GetFinanceDunningAsync);
        finance.MapPost("/finance/dunning/{id:guid}/close", CloseFinanceDunningAsync);
        finance.MapPost("/finance/dunning/{id:guid}/suspend", SuspendFinanceDunningAsync);
        finance.MapPost("/finance/dunning/{id:guid}/restore", RestoreFinanceDunningAsync);
        finance.MapGet("/finance/credit-notes", ListFinanceCreditNotesAsync);
        finance.MapPost("/finance/payments/{paymentId:guid}/refunds", CreateFinanceRefundAsync);
        finance.MapGet("/finance/refunds", ListFinanceRefundsAsync);
        finance.MapPost("/finance/reconciliation/run", RunFinanceReconciliationAsync);

        RouteGroupBuilder licenseOps = admin.MapGroup(string.Empty).RequireAuthorization(AdminAuthDefaults.AdminOperations);
        licenseOps.MapPost("/licenses/{id:guid}/revoke", RevokeLicenseAsync);
        licenseOps.MapPost("/licenses/{id:guid}/suspend", SuspendLicenseAsync);
        licenseOps.MapPost("/licenses/{id:guid}/resume", ResumeLicenseAsync);
        licenseOps.MapPost("/operations/outbox/retry", RetryOutboxAsync);
        licenseOps.MapPost("/operations/reconciliation/retry", RetryReconciliationAsync);
        licenseOps.MapPost("/notifications/{id:guid}/retry", RetryNotificationAsync);
        licenseOps.MapPost("/operations/outbox/{messageId:guid}/acknowledge", AcknowledgeOutboxAsync);
        licenseOps.MapPost("/operations/backups/run", TriggerBackupAsync);
        licenseOps.MapPost("/operations/backups/verify", VerifyBackupAsync);

        RouteGroupBuilder releases = admin.MapGroup(string.Empty).RequireAuthorization(AdminAuthDefaults.AdminReleaseManager);
        releases.MapPost("/releases", UpsertReleaseAsync);
        releases.MapPost("/releases/{id:guid}/publish", PublishReleaseAsync);
        releases.MapPost("/releases/{id:guid}/deprecate", DeprecateReleaseAsync);
        releases.MapPost("/releases/{id:guid}/withdraw", WithdrawReleaseAsync);

        return app;
    }

    private static async Task<IResult> LoginAsync(
        HttpContext httpContext,
        AdminLoginBody body,
        IAdminAuthService auth,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body.Email) || string.IsNullOrWhiteSpace(body.Password))
        {
            return Results.BadRequest(new { error = "email and password are required." });
        }

        AdminAuthResponseDto? result = await auth
            .LoginAsync(
                body.Email,
                body.Password,
                httpContext.Connection.RemoteIpAddress?.ToString(),
                httpContext.Request.Headers.UserAgent.ToString(),
                cancellationToken)
            .ConfigureAwait(false);

        return result is null
            ? Results.Json(new { error = "Invalid email or password." }, statusCode: StatusCodes.Status401Unauthorized)
            : Results.Ok(result);
    }

    private static async Task<IResult> RefreshAsync(
        AdminRefreshBody body,
        IAdminAuthService auth,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body.RefreshToken))
        {
            return Results.BadRequest(new { error = "refreshToken is required." });
        }

        AdminAuthResponseDto? result = await auth
            .RefreshAsync(body.RefreshToken, cancellationToken)
            .ConfigureAwait(false);

        return result is null
            ? Results.Json(new { error = "Invalid or expired refresh token." }, statusCode: StatusCodes.Status401Unauthorized)
            : Results.Ok(result);
    }

    private static async Task<IResult> LogoutAsync(
        HttpContext httpContext,
        AdminSessionBody body,
        IAdminAuthService auth,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetAdminOperatorId(out Guid operatorId))
        {
            return Results.Unauthorized();
        }

        Guid sessionId = body.SessionId != Guid.Empty ? body.SessionId : body.CurrentSessionId;
        if (sessionId != Guid.Empty)
        {
            await auth.LogoutAsync(sessionId, operatorId, cancellationToken).ConfigureAwait(false);
        }

        return Results.Ok(new { loggedOut = true });
    }

    private static async Task<IResult> MeAsync(
        HttpContext httpContext,
        IAdminAuthService auth,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetAdminOperatorId(out Guid operatorId))
        {
            return Results.Unauthorized();
        }

        AdminOperatorDto? me = await auth.GetMeAsync(operatorId, cancellationToken).ConfigureAwait(false);
        return me is null ? Results.Unauthorized() : Results.Ok(me);
    }

    private static async Task<IResult> GetDashboardAsync(
        IAdminDashboardService dashboard,
        CancellationToken cancellationToken)
    {
        AdminDashboardDto dto = await dashboard.GetAsync(cancellationToken).ConfigureAwait(false);
        return Results.Ok(dto);
    }

    private static async Task<IResult> SearchAsync(
        string? q,
        IAdminSearchService search,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(q))
        {
            return Results.Ok(Array.Empty<AdminSearchResultDto>());
        }

        IReadOnlyList<AdminSearchResultDto> results = await search
            .SearchAsync(q, 20, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(results);
    }

    private static async Task<IResult> ListOrganizationsAsync(
        string? query,
        int? skip,
        int? take,
        IAdminOrganizationQueryService orgs,
        CancellationToken cancellationToken)
    {
        AdminPagedResultDto<AdminOrganizationSummaryDto> page = await orgs
            .SearchAsync(query, ClampSkip(skip), ClampTake(take), cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(page);
    }

    private static async Task<IResult> GetOrganizationAsync(
        Guid id,
        IAdminOrganizationQueryService orgs,
        CancellationToken cancellationToken)
    {
        AdminOrganizationDetailDto? dto = await orgs.GetAsync(id, cancellationToken).ConfigureAwait(false);
        return dto is null ? Results.NotFound() : Results.Ok(dto);
    }

    private static async Task<IResult> ListInstallationsAsync(
        string? health,
        string? environment,
        string? query,
        string? license,
        string? packageId,
        int? skip,
        int? take,
        IAdminInstallationQueryService installations,
        CancellationToken cancellationToken)
    {
        AdminPagedResultDto<AdminInstallationSummaryDto> page = await installations
            .ListAsync(health, environment, query, license, packageId, ClampSkip(skip), ClampTake(take), cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(page);
    }

    private static async Task<IResult> GetConnectedUsageAsync(
        int? days,
        IAllowanceService allowances,
        CancellationToken cancellationToken) =>
        Results.Ok(await allowances.SummarizeAsync(days ?? 30, cancellationToken).ConfigureAwait(false));

    private static async Task<IResult> GetUsageAsync(
        int? days,
        IAnonymousUsageService usage,
        CancellationToken cancellationToken) =>
        Results.Ok(await usage.SummarizeAsync(days ?? 30, cancellationToken).ConfigureAwait(false));

    private static async Task<IResult> GetInstallationAsync(
        Guid id,
        IAdminInstallationQueryService installations,
        CancellationToken cancellationToken)
    {
        AdminInstallationDetailDto? dto = await installations.GetAsync(id, cancellationToken).ConfigureAwait(false);
        return dto is null ? Results.NotFound() : Results.Ok(dto);
    }

    private static async Task<IResult> ListSubscriptionsAsync(
        string? status,
        int? skip,
        int? take,
        IAdminCommerceQueryService commerce,
        CancellationToken cancellationToken)
    {
        AdminPagedResultDto<AdminSubscriptionSummaryDto> page = await commerce
            .ListSubscriptionsAsync(status, ClampSkip(skip), ClampTake(take), cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(page);
    }

    private static async Task<IResult> GetSubscriptionAsync(
        Guid id,
        IAdminCommerceQueryService commerce,
        CancellationToken cancellationToken)
    {
        AdminSubscriptionSummaryDto? dto = await commerce
            .GetSubscriptionAsync(id, cancellationToken)
            .ConfigureAwait(false);
        return dto is null ? Results.NotFound() : Results.Ok(dto);
    }

    private static async Task<IResult> ReconcileSubscriptionsAsync(
        HttpContext httpContext,
        AdminReconcileBody body,
        IAdminCommerceQueryService commerce,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        await commerce
            .RetryReconciliationAsync(operatorId, email, body.SubscriptionId, body.Reason, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(new { reconciled = true });
    }

    private static async Task<IResult> ListLicensesAsync(
        string? status,
        int? skip,
        int? take,
        IAdminLicenseOpsService licenses,
        CancellationToken cancellationToken)
    {
        AdminPagedResultDto<AdminLicenseSummaryDto> page = await licenses
            .ListAsync(status, ClampSkip(skip), ClampTake(take), cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(page);
    }

    private static async Task<IResult> GetLicenseAsync(
        Guid id,
        IAdminLicenseOpsService licenses,
        CancellationToken cancellationToken)
    {
        AdminLicenseSummaryDto? dto = await licenses.GetAsync(id, cancellationToken).ConfigureAwait(false);
        return dto is null ? Results.NotFound() : Results.Ok(dto);
    }

    private static async Task<IResult> RevokeLicenseAsync(
        Guid id,
        HttpContext httpContext,
        AdminReasonBody body,
        IAdminLicenseOpsService licenses,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(body.Reason))
        {
            return Results.BadRequest(new { error = "reason is required." });
        }

        try
        {
            await licenses.RevokeAsync(operatorId, email, id, body.Reason, cancellationToken).ConfigureAwait(false);
            return Results.Ok(new { revoked = true });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> SuspendLicenseAsync(
        Guid id,
        HttpContext httpContext,
        AdminReasonBody body,
        IAdminLicenseOpsService licenses,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(body.Reason))
        {
            return Results.BadRequest(new { error = "reason is required." });
        }

        try
        {
            await licenses.SuspendAsync(operatorId, email, id, body.Reason, cancellationToken).ConfigureAwait(false);
            return Results.Ok(new { suspended = true });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> ResumeLicenseAsync(
        Guid id,
        HttpContext httpContext,
        AdminReasonBody body,
        IAdminLicenseOpsService licenses,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(body.Reason))
        {
            return Results.BadRequest(new { error = "reason is required." });
        }

        try
        {
            await licenses.ResumeAsync(operatorId, email, id, body.Reason, cancellationToken).ConfigureAwait(false);
            return Results.Ok(new { resumed = true });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> ReconcileLicenseAsync(
        Guid id,
        HttpContext httpContext,
        AdminReasonBody body,
        IAdminLicenseOpsService licenses,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        await licenses.ReconcileAsync(operatorId, email, id, body.Reason, cancellationToken).ConfigureAwait(false);
        return Results.Ok(new { reconciled = true });
    }

    private static async Task<IResult> ListReleasesAsync(
        string? packageId,
        string? status,
        int? skip,
        int? take,
        IAdminReleaseOpsService releases,
        CancellationToken cancellationToken)
    {
        AdminPagedResultDto<AdminReleaseSummaryDto> page = await releases
            .ListAsync(packageId, status, ClampSkip(skip), ClampTake(take), cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(page);
    }

    private static async Task<IResult> UpsertReleaseAsync(
        HttpContext httpContext,
        PublishPackageReleaseRequest body,
        IAdminReleaseOpsService releases,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            AdminReleaseSummaryDto dto = await releases
                .UpsertDraftOrPublishAsync(operatorId, email, body, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(dto);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> PublishReleaseAsync(
        Guid id,
        HttpContext httpContext,
        IAdminReleaseOpsService releases,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            await releases.PublishAsync(operatorId, email, id, cancellationToken).ConfigureAwait(false);
            return Results.Ok(new { published = true });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> DeprecateReleaseAsync(
        Guid id,
        HttpContext httpContext,
        AdminReasonBody body,
        IAdminReleaseOpsService releases,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            await releases.DeprecateAsync(operatorId, email, id, body.Reason, cancellationToken).ConfigureAwait(false);
            return Results.Ok(new { deprecated = true });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> WithdrawReleaseAsync(
        Guid id,
        HttpContext httpContext,
        AdminReasonBody body,
        IAdminReleaseOpsService releases,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(body.Reason))
        {
            return Results.BadRequest(new { error = "reason is required." });
        }

        try
        {
            await releases.WithdrawAsync(operatorId, email, id, body.Reason, cancellationToken).ConfigureAwait(false);
            return Results.Ok(new { withdrawn = true });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> ListSupportAsync(
        string? status,
        int? skip,
        int? take,
        IAdminSupportOpsService support,
        CancellationToken cancellationToken)
    {
        AdminPagedResultDto<AdminSupportSummaryDto> page = await support
            .ListAsync(status, ClampSkip(skip), ClampTake(take), cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(page);
    }

    private static async Task<IResult> GetSupportAsync(
        Guid id,
        IAdminSupportOpsService support,
        CancellationToken cancellationToken)
    {
        AdminSupportDetailDto? dto = await support.GetAsync(id, cancellationToken).ConfigureAwait(false);
        return dto is null ? Results.NotFound() : Results.Ok(dto);
    }

    // So a ticket is given to a person chosen from a list, rather than to a pasted identifier.
    private static async Task<IResult> ListOperatorsAsync(
        IAdminSupportOpsService support,
        CancellationToken cancellationToken) =>
        Results.Ok(await support.ListOperatorsAsync(cancellationToken).ConfigureAwait(false));

    private static async Task<IResult> SetSupportStatusAsync(
        Guid id,
        HttpContext httpContext,
        AdminStatusBody body,
        IAdminSupportOpsService support,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(body.Status))
        {
            return Results.BadRequest(new { error = "status is required." });
        }

        try
        {
            await support.SetStatusAsync(operatorId, email, id, body.Status, cancellationToken).ConfigureAwait(false);
            return Results.Ok(new { updated = true });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> AssignSupportAsync(
        Guid id,
        HttpContext httpContext,
        AdminAssignBody body,
        IAdminSupportOpsService support,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        if (body.OperatorId == Guid.Empty)
        {
            return Results.BadRequest(new { error = "operatorId is required." });
        }

        try
        {
            await support.AssignAsync(operatorId, email, id, body.OperatorId, cancellationToken).ConfigureAwait(false);
            return Results.Ok(new { assigned = true });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> AddSupportPublicReplyAsync(
        Guid id,
        HttpContext httpContext,
        AdminPublicReplyBody body,
        IAdminSupportOpsService support,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(body.Body))
        {
            return Results.BadRequest(new { error = "body is required." });
        }

        try
        {
            SupportPublicReplyDto reply = await support
                .AddPublicReplyAsync(operatorId, email, id, body.Body, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(reply);
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> ListNotificationsAsync(
        string? status,
        string? eventType,
        int? skip,
        int? take,
        IAdminNotificationQueryService notifications,
        CancellationToken cancellationToken)
    {
        (IReadOnlyList<AdminNotificationListItemDto> items, int total) = await notifications
            .ListAsync(status, eventType, ClampSkip(skip), ClampTake(take), cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(new AdminPagedResultDto<AdminNotificationListItemDto>
        {
            Items = items,
            Total = total,
            Skip = ClampSkip(skip),
            Take = ClampTake(take),
        });
    }

    private static async Task<IResult> GetNotificationAsync(
        Guid id,
        IAdminNotificationQueryService notifications,
        CancellationToken cancellationToken)
    {
        NotificationEventDto? dto = await notifications.GetAsync(id, cancellationToken).ConfigureAwait(false);
        return dto is null ? Results.NotFound() : Results.Ok(dto);
    }

    private static async Task<IResult> RetryNotificationAsync(
        Guid id,
        HttpContext httpContext,
        IAdminNotificationQueryService notifications,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        bool ok = await notifications.RetryAsync(id, operatorId, email, cancellationToken).ConfigureAwait(false);
        return ok ? Results.Ok(new { retried = true }) : Results.NotFound();
    }

    private static async Task<IResult> ListFeedbackAsync(
        int? skip,
        int? take,
        IAdminFeedbackQueryService feedback,
        CancellationToken cancellationToken)
    {
        AdminPagedResultDto<AdminFeedbackSummaryDto> page = await feedback
            .ListAsync(ClampSkip(skip), ClampTake(take), cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(page);
    }

    private static async Task<IResult> ListRatingsAsync(
        IAdminFeedbackQueryService feedback,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<AdminRatingSummaryDto> ratings = await feedback
            .RatingsAsync(cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(ratings);
    }

    private static async Task<IResult> ListProductsAsync(
        IAdminCatalogManagementService catalog,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<AdminProductSummaryDto> products = await catalog
            .ListProductsAsync(cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(products);
    }

    private static async Task<IResult> GetProductAsync(
        Guid id,
        IAdminCatalogManagementService catalog,
        CancellationToken cancellationToken)
    {
        AdminProductDetailDto? product = await catalog.GetProductAsync(id, cancellationToken)
            .ConfigureAwait(false);
        return product is null ? Results.NotFound() : Results.Ok(product);
    }

    private static async Task<IResult> CreateProductAsync(
        HttpContext httpContext,
        CreateAdminProductRequest body,
        IAdminCatalogManagementService catalog,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            AdminProductDetailDto product = await catalog
                .CreateProductAsync(operatorId, email, body, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(product);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    // The packages a product can license, so the id is chosen from what exists rather than typed.
    private static async Task<IResult> ListCatalogPackagesAsync(
        IAdminCatalogManagementService catalog,
        CancellationToken cancellationToken) =>
        Results.Ok(await catalog.ListCatalogPackagesAsync(cancellationToken).ConfigureAwait(false));

    // Asks the package feed what is published and brings the catalogue in line. Runs on a timer as
    // well; this is for an operator who has just pushed a release and does not want to wait.
    private static async Task<IResult> SyncPackagesAsync(
        HttpContext httpContext,
        IPackageCatalogSyncService sync,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            PackageCatalogSyncResult result = await sync
                .SyncAsync(operatorId, email, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(new AdminPackageSyncResultDto
            {
                Discovered = result.Discovered,
                PackagesAdded = result.PackagesAdded,
                PackagesUpdated = result.PackagesUpdated,
                DraftProductsCreated = result.DraftProductsCreated,
                Skipped = result.Skipped,
            });
        }
        catch (HttpRequestException ex)
        {
            // The feed is someone else's service. Say so plainly rather than returning a 500 that
            // looks like the platform broke.
            return Results.Problem(
                detail: "The package feed could not be reached: " + ex.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    // Creates product, plan and price together, already active. The per-step endpoints each refuse
    // until the step before it is done, which an operator has to learn from errors; this applies the
    // ordering itself and leaves the price Draft, since publishing it needs a payment provider and
    // licensing does not.
    private static async Task<IResult> QuickSetupProductAsync(
        AdminQuickSetupProductRequest body,
        HttpContext httpContext,
        IAdminCatalogManagementService catalog,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            AdminQuickSetupResultDto result = await catalog
                .QuickSetupProductAsync(operatorId, email, body, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(result);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Results.Conflict(new { error = ex.Message });
        }
    }

    private static async Task<IResult> UpdateProductAsync(
        Guid id,
        HttpContext httpContext,
        UpdateAdminProductRequest body,
        IAdminCatalogManagementService catalog,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            AdminProductDetailDto product = await catalog
                .UpdateProductAsync(operatorId, email, id, body, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(product);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    // Grants an organization an entitlement with no payment provider involved. Checkout always
    // resolves a provider, and the only implemented ones are Stripe and Test — the latter refused in
    // Production — so without this an organization cannot hold an entitlement unless Stripe is live.
    private static async Task<IResult> GrantEntitlementAsync(
        AdminGrantEntitlementRequest body,
        HttpContext httpContext,
        IAdminEntitlementGrantService grants,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            AdminGrantedEntitlementDto granted = await grants
                .GrantAsync(operatorId, email, body, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(granted);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Results.Conflict(new { error = ex.Message });
        }
    }

    private static async Task<IResult> ActivateProductAsync(
        Guid id,
        HttpContext httpContext,
        IAdminCatalogManagementService catalog,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            await catalog.ActivateProductAsync(operatorId, email, id, cancellationToken).ConfigureAwait(false);
            return Results.Ok(new { activated = true });
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> RetireProductAsync(
        Guid id,
        HttpContext httpContext,
        IAdminCatalogManagementService catalog,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            await catalog.RetireProductAsync(operatorId, email, id, cancellationToken).ConfigureAwait(false);
            return Results.Ok(new { retired = true });
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> GetPlanAsync(
        Guid id,
        IAdminCatalogManagementService catalog,
        CancellationToken cancellationToken)
    {
        AdminPlanDetailDto? plan = await catalog.GetPlanAsync(id, cancellationToken).ConfigureAwait(false);
        return plan is null ? Results.NotFound() : Results.Ok(plan);
    }

    private static async Task<IResult> CreatePlanAsync(
        Guid id,
        HttpContext httpContext,
        CreateAdminPlanRequest body,
        IAdminCatalogManagementService catalog,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            AdminPlanDetailDto plan = await catalog
                .CreatePlanAsync(operatorId, email, id, body, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(plan);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> UpdatePlanAsync(
        Guid id,
        HttpContext httpContext,
        UpdateAdminPlanRequest body,
        IAdminCatalogManagementService catalog,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            AdminPlanDetailDto plan = await catalog
                .UpdatePlanAsync(operatorId, email, id, body, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(plan);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> UpdatePlanCapabilitiesAsync(
        Guid id,
        HttpContext httpContext,
        UpdateAdminPlanCapabilitiesRequest body,
        IAdminCatalogManagementService catalog,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            AdminPlanDetailDto plan = await catalog
                .UpdatePlanCapabilitiesAsync(operatorId, email, id, body, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(plan);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> UpdatePlanAllowancesAsync(
        Guid id,
        HttpContext httpContext,
        UpdateAdminPlanAllowancesRequest body,
        IAdminCatalogManagementService catalog,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            AdminPlanDetailDto plan = await catalog
                .UpdatePlanAllowancesAsync(operatorId, email, id, body, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(plan);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> GetLicenceKeysAsync(
        IAdminLicenceKeyService licenceKeys,
        CancellationToken cancellationToken) =>
        Results.Ok(await licenceKeys.GetAsync(cancellationToken).ConfigureAwait(false));

    private static async Task<IResult> IssueLicenceKeyAsync(
        HttpContext httpContext,
        IssueAdminLicenceKeyRequest body,
        IAdminLicenceKeyService licenceKeys,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            AdminIssuedLicenceKeyDto issued = await licenceKeys
                .IssueAsync(operatorId, email, body, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(issued);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    // A bundle is a plan that includes other plans, so one purchase licenses several packages. The
    // packages stay independent on NuGet and each still finds its own licence by its own package id.
    private static async Task<IResult> GetBundleAsync(
        Guid id,
        IPlanBundleService bundles,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<AdminBundleItemDto> contents = await bundles.GetContentsAsync(id, cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyList<AdminBundleCandidateDto> candidates = await bundles
            .GetCandidatesAsync(id, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(new AdminPlanBundleDto { Contents = contents, Candidates = candidates });
    }

    private static async Task<IResult> AddBundleItemAsync(
        Guid id,
        AdminBundleItemRequest body,
        HttpContext httpContext,
        IPlanBundleService bundles,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            await bundles.AddAsync(operatorId, email, id, body.IncludedPlanId, cancellationToken)
                .ConfigureAwait(false);
            return Results.NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> RemoveBundleItemAsync(
        Guid id,
        Guid includedPlanId,
        HttpContext httpContext,
        IPlanBundleService bundles,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        await bundles.RemoveAsync(operatorId, email, id, includedPlanId, cancellationToken)
            .ConfigureAwait(false);
        return Results.NoContent();
    }

    private static async Task<IResult> ActivatePlanAsync(
        Guid id,
        HttpContext httpContext,
        IAdminCatalogManagementService catalog,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            await catalog.ActivatePlanAsync(operatorId, email, id, cancellationToken).ConfigureAwait(false);
            return Results.Ok(new { activated = true });
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> RetirePlanAsync(
        Guid id,
        HttpContext httpContext,
        IAdminCatalogManagementService catalog,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            await catalog.RetirePlanAsync(operatorId, email, id, cancellationToken).ConfigureAwait(false);
            return Results.Ok(new { retired = true });
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> CreatePriceAsync(
        Guid id,
        HttpContext httpContext,
        CreateAdminPriceRequest body,
        IAdminCatalogManagementService catalog,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            AdminPriceSummaryDto price = await catalog
                .CreatePriceAsync(operatorId, email, id, body, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(price);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> PublishPriceAsync(
        Guid id,
        HttpContext httpContext,
        IAdminCatalogManagementService catalog,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            AdminPriceSummaryDto price = await catalog
                .PublishPriceAsync(operatorId, email, id, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(price);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> RetirePriceAsync(
        Guid id,
        HttpContext httpContext,
        IAdminCatalogManagementService catalog,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            await catalog.RetirePriceAsync(operatorId, email, id, cancellationToken).ConfigureAwait(false);
            return Results.Ok(new { retired = true });
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> SyncPriceAsync(
        Guid id,
        HttpContext httpContext,
        IAdminCatalogManagementService catalog,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            AdminPriceSummaryDto price = await catalog
                .SyncPriceAsync(operatorId, email, id, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(price);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> GetPaymentProviderStatusAsync(
        string provider,
        IAdminCatalogManagementService catalog,
        CancellationToken cancellationToken)
    {
        try
        {
            AdminPaymentProviderStatusDto status = await catalog
                .GetPaymentProviderStatusAsync(provider, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(status);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> TestPaymentProviderAsync(
        string provider,
        HttpContext httpContext,
        IAdminCatalogManagementService catalog,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            AdminPaymentProviderTestResultDto result = await catalog
                .TestPaymentProviderAsync(operatorId, email, provider, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(result);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> ListPaymentEventsAsync(
        int? take,
        IAdminCatalogManagementService catalog,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<AdminPaymentEventDto> events = await catalog
            .ListPaymentEventsAsync(take ?? 50, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(events);
    }

    private static async Task<IResult> ListJobsAsync(
        IAdminOperationsService operations,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<AdminOperationJobDto> jobs = await operations
            .ListJobsAsync(cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(jobs);
    }

    private static async Task<IResult> GetDatabaseStatusAsync(
        IAdminOperationsService operations,
        CancellationToken cancellationToken)
    {
        AdminDatabaseStatusDto status = await operations
            .GetDatabaseStatusAsync(cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(status);
    }

    private static async Task<IResult> GetOperationsStatusAsync(
        IAdminOperationsService operations,
        CancellationToken cancellationToken)
    {
        AdminOperationalStatusDto status = await operations
            .GetStatusAsync(cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(status);
    }

    private static async Task<IResult> ListOutboxAsync(
        int? take,
        IAdminOperationsService operations,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<AdminOutboxMessageDto> messages = await operations
            .ListOutboxAsync(take ?? 50, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(messages);
    }

    private static async Task<IResult> GetBackupStatusAsync(
        IAdminOperationsService operations,
        CancellationToken cancellationToken)
    {
        AdminBackupStatusDto status = await operations
            .GetBackupStatusAsync(cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(status);
    }

    private static async Task<IResult> RetryOutboxAsync(
        HttpContext httpContext,
        IAdminOperationsService operations,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        await operations.RetryOutboxAsync(operatorId, email, cancellationToken).ConfigureAwait(false);
        return Results.Ok(new { retried = true });
    }

    private static async Task<IResult> RetryReconciliationAsync(
        HttpContext httpContext,
        IAdminOperationsService operations,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        await operations.RetryReconciliationAsync(operatorId, email, cancellationToken).ConfigureAwait(false);
        return Results.Ok(new { retried = true });
    }

    private static async Task<IResult> AcknowledgeOutboxAsync(
        Guid messageId,
        HttpContext httpContext,
        IAdminOperationsService operations,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        await operations.AcknowledgeOutboxAsync(messageId, operatorId, email, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(new { acknowledged = true });
    }

    private static async Task<IResult> TriggerBackupAsync(
        HttpContext httpContext,
        IAdminOperationsService operations,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        await operations.TriggerBackupAsync(operatorId, email, cancellationToken).ConfigureAwait(false);
        return Results.Ok(new { triggered = true });
    }

    private static async Task<IResult> VerifyBackupAsync(
        HttpContext httpContext,
        IAdminOperationsService operations,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        await operations.VerifyBackupAsync(operatorId, email, cancellationToken).ConfigureAwait(false);
        return Results.Ok(new { verified = true });
    }

    private static async Task<IResult> ListNotesAsync(
        string? targetType,
        string? targetId,
        IAdminInternalNoteService notes,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(targetType) || string.IsNullOrWhiteSpace(targetId))
        {
            return Results.BadRequest(new { error = "targetType and targetId are required." });
        }

        IReadOnlyList<AdminInternalNoteDto> list = await notes
            .ListAsync(targetType, targetId, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(list);
    }

    private static async Task<IResult> AddNoteAsync(
        HttpContext httpContext,
        AdminNoteBody body,
        IAdminInternalNoteService notes,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(body.TargetType)
            || string.IsNullOrWhiteSpace(body.TargetId)
            || string.IsNullOrWhiteSpace(body.Body))
        {
            return Results.BadRequest(new { error = "targetType, targetId, and body are required." });
        }

        AdminInternalNoteDto note = await notes
            .AddAsync(operatorId, email, body.TargetType, body.TargetId, body.Body, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(note);
    }

    private static async Task<IResult> QueryAuditAsync(
        string? operatorEmail,
        string? action,
        string? targetType,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        int? skip,
        int? take,
        IAdminAuditService audit,
        CancellationToken cancellationToken)
    {
        AdminPagedResultDto<AdminAuditEventDto> page = await audit
            .QueryAsync(operatorEmail, action, targetType, fromUtc, toUtc, ClampSkip(skip), ClampTake(take), cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(page);
    }

    private static async Task<IResult> GetFinanceOverviewAsync(
        IAdminFinanceService finance,
        CancellationToken cancellationToken)
    {
        AdminFinanceOverviewDto dto = await finance.GetOverviewAsync(cancellationToken).ConfigureAwait(false);
        return Results.Ok(dto);
    }

    private static async Task<IResult> ListFinancePurchasesAsync(
        int? skip, int? take, IPurchaseReadService purchases, CancellationToken cancellationToken)
    {
        PurchasePageDto page = await purchases.ListForFinanceAsync(skip ?? 0, take ?? 50, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(page);
    }

    private static async Task<IResult> GetFinancePurchaseAsync(
        Guid id, IPurchaseReadService purchases, CancellationToken cancellationToken)
    {
        AdminPurchaseDetailDto? dto = await purchases.GetForFinanceAsync(id, cancellationToken).ConfigureAwait(false);
        return dto is null ? Results.NotFound() : Results.Ok(dto);
    }

    private static async Task<IResult> ListFinanceInvoicesAsync(
        string? status,
        int? skip,
        int? take,
        IAdminFinanceService finance,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<AdminInvoiceSummaryDto> list = await finance
            .ListInvoicesAsync(status, ClampSkip(skip), ClampTake(take), cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(list);
    }

    private static async Task<IResult> GetFinanceInvoiceAsync(
        Guid id,
        IAdminFinanceService finance,
        CancellationToken cancellationToken)
    {
        AdminInvoiceDetailDto? dto = await finance.GetInvoiceAsync(id, cancellationToken).ConfigureAwait(false);
        return dto is null ? Results.NotFound() : Results.Ok(dto);
    }

    private static async Task<IResult> ListFinancePaymentsAsync(
        int? skip,
        int? take,
        IAdminFinanceService finance,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<AdminPaymentSummaryDto> list = await finance
            .ListPaymentsAsync(ClampSkip(skip), ClampTake(take), cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(list);
    }

    private static async Task<IResult> ListFinanceDunningAsync(
        string? status,
        int? skip,
        int? take,
        IAdminFinanceService finance,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<AdminDunningSummaryDto> list = await finance
            .ListDunningAsync(status, ClampSkip(skip), ClampTake(take), cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(list);
    }

    private static async Task<IResult> GetFinanceDunningAsync(
        Guid id,
        IAdminFinanceService finance,
        CancellationToken cancellationToken)
    {
        AdminDunningSummaryDto? dto = await finance.GetDunningAsync(id, cancellationToken).ConfigureAwait(false);
        return dto is null ? Results.NotFound() : Results.Ok(dto);
    }

    private static async Task<IResult> CloseFinanceDunningAsync(
        Guid id,
        AdminReasonBody body,
        HttpContext httpContext,
        IAdminFinanceService finance,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            await finance.CloseDunningAsync(operatorId, email, id, body.Reason, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(new { closed = true });
        }
        catch (InvalidOperationException ex)
        {
            return Results.NotFound(new { error = ex.Message });
        }
    }


    private static async Task<IResult> SuspendFinanceDunningAsync(
        Guid id,
        HttpContext httpContext,
        IAdminFinanceService finance,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            await finance.SuspendEntitlementForDunningAsync(operatorId, email, id, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(new { suspended = true });
        }
        catch (InvalidOperationException ex)
        {
            return Results.NotFound(new { error = ex.Message });
        }
    }

    private static async Task<IResult> RestoreFinanceDunningAsync(
        Guid id,
        HttpContext httpContext,
        IAdminFinanceService finance,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            await finance.RestoreEntitlementForDunningAsync(operatorId, email, id, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(new { restored = true });
        }
        catch (InvalidOperationException ex)
        {
            return Results.NotFound(new { error = ex.Message });
        }
    }

    private static async Task<IResult> ListFinanceCreditNotesAsync(
        int? skip,
        int? take,
        IAdminFinanceService finance,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<CreditNoteSummaryDto> list = await finance
            .ListCreditNotesAsync(ClampSkip(skip), ClampTake(take), cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(list);
    }

    private static async Task<IResult> CreateFinanceRefundAsync(
        Guid paymentId,
        CreateRefundRequest body,
        HttpContext httpContext,
        IAdminFinanceService finance,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        try
        {
            AdminRefundSummaryDto refund = await finance
                .CreateRefundAsync(operatorId, email, paymentId, body, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(refund);
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> ListFinanceRefundsAsync(
        int? skip,
        int? take,
        IAdminFinanceService finance,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<AdminRefundSummaryDto> list = await finance
            .ListRefundsAsync(ClampSkip(skip), ClampTake(take), cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(list);
    }

    private static async Task<IResult> RunFinanceReconciliationAsync(
        HttpContext httpContext,
        IAdminFinanceService finance,
        CancellationToken cancellationToken)
    {
        if (!TryGetOperator(httpContext, out Guid operatorId, out string email))
        {
            return Results.Unauthorized();
        }

        BillingReconciliationReportDto report = await finance
            .RunReconciliationAsync(operatorId, email, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(report);
    }

    private static bool TryGetOperator(HttpContext httpContext, out Guid operatorId, out string email)
    {
        email = httpContext.GetAdminOperatorEmail() ?? string.Empty;
        if (!httpContext.TryGetAdminOperatorId(out operatorId) || string.IsNullOrWhiteSpace(email))
        {
            // Fall back to role claim email if missing — still require operator id.
            if (operatorId != Guid.Empty && string.IsNullOrWhiteSpace(email))
            {
                email = httpContext.User.FindFirstValue(ClaimTypes.Email)
                    ?? httpContext.User.Identity?.Name
                    ?? string.Empty;
            }
        }

        return operatorId != Guid.Empty && !string.IsNullOrWhiteSpace(email);
    }

    private static int ClampSkip(int? skip) => Math.Max(0, skip ?? 0);

    private static int ClampTake(int? take) => Math.Clamp(take ?? 50, 1, 200);

    private sealed class AdminLoginBody
    {
        public string? Email { get; set; }

        public string? Password { get; set; }
    }

    private sealed class AdminRefreshBody
    {
        public string? RefreshToken { get; set; }
    }

    private sealed class AdminSessionBody
    {
        public Guid SessionId { get; set; }

        public Guid CurrentSessionId { get; set; }
    }

    private sealed class AdminReasonBody
    {
        public string? Reason { get; set; }
    }

    private sealed class AdminReconcileBody
    {
        public Guid? SubscriptionId { get; set; }

        public string? Reason { get; set; }
    }

    private sealed class AdminStatusBody
    {
        public string? Status { get; set; }
    }

    private sealed class AdminAssignBody
    {
        public Guid OperatorId { get; set; }
    }

    private sealed class AdminPublicReplyBody
    {
        public string? Body { get; set; }
    }

    private sealed class AdminNoteBody
    {
        public string? TargetType { get; set; }

        public string? TargetId { get; set; }

        public string? Body { get; set; }
    }
}
