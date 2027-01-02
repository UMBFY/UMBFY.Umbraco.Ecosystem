using UMBFY.Ecosystem.Api.Auth;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Api.Endpoints;

public static class PortalEndpoints
{
    public static IEndpointRouteBuilder MapPortalEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder portal = app.MapGroup("/api/portal/v1").RequireRateLimiting("api");

        RouteGroupBuilder auth = portal.MapGroup("/auth").RequireRateLimiting("portal-auth");
        auth.MapPost("/register", RegisterAsync);
        auth.MapPost("/login", LoginAsync);
        auth.MapPost("/verify-email", VerifyEmailAsync);
        auth.MapPost("/resend-verification", ResendVerificationAsync);
        auth.MapPost("/forgot-password", ForgotPasswordAsync);
        auth.MapPost("/reset-password", ResetPasswordAsync);
        auth.MapPost("/refresh", RefreshAsync);
        auth.MapGet("/me", MeAsync).RequireAuthorization(PortalAuthDefaults.Scheme);
        auth.MapPost("/change-password", ChangePasswordAsync).RequireAuthorization(PortalAuthDefaults.Scheme);
        auth.MapGet("/sessions", ListSessionsAsync).RequireAuthorization(PortalAuthDefaults.Scheme);
        auth.MapPost("/sessions/{sessionId:guid}/revoke", RevokeSessionAsync).RequireAuthorization(PortalAuthDefaults.Scheme);
        auth.MapPost("/sessions/revoke-others", RevokeOtherSessionsAsync).RequireAuthorization(PortalAuthDefaults.Scheme);
        auth.MapPost("/logout", LogoutAsync).RequireAuthorization(PortalAuthDefaults.Scheme);

        RouteGroupBuilder me = portal.MapGroup("/me").RequireAuthorization(PortalAuthDefaults.Scheme);
        me.MapGet("/notification-preferences", GetNotificationPreferencesAsync);
        me.MapPut("/notification-preferences", UpdateNotificationPreferencesAsync);
        me.MapGet("/onboarding", GetOnboardingAsync);

        RouteGroupBuilder orgs = portal.MapGroup("/organizations").RequireAuthorization(PortalAuthDefaults.Scheme);
        orgs.MapGet("/", ListOrganizationsAsync);
        orgs.MapGet("/{orgId:guid}", GetOrganizationAsync);
        orgs.MapGet("/{orgId:guid}/members", ListMembersAsync);
        orgs.MapGet("/{orgId:guid}/dashboard", GetDashboardAsync);
        orgs.MapGet("/{orgId:guid}/installations", ListInstallationsAsync);
        orgs.MapGet("/{orgId:guid}/installations/{installationId:guid}", GetInstallationAsync);
        orgs.MapGet("/{orgId:guid}/packages", ListPackagesAsync);
        orgs.MapGet("/{orgId:guid}/packages/{packageId}", GetPackageAsync);
        orgs.MapGet("/{orgId:guid}/packages/{packageId}/releases", ListOrgPackageReleasesAsync);
        orgs.MapGet("/{orgId:guid}/installations/{installationId:guid}/updates", GetOrgInstallationUpdatesAsync);
        orgs.MapGet("/{orgId:guid}/licenses", ListLicensesAsync);
        orgs.MapGet("/{orgId:guid}/support", ListSupportAsync);
        orgs.MapGet("/{orgId:guid}/support/{submissionId:guid}", GetSupportAsync);
        orgs.MapPost("/{orgId:guid}/support", CreateSupportAsync);

        orgs.MapPost("/{orgId:guid}/checkout", CreateCheckoutAsync);
        orgs.MapPost("/{orgId:guid}/checkout/{checkoutSessionId:guid}/complete-test", CompleteTestCheckoutAsync);
        orgs.MapGet("/{orgId:guid}/purchases", ListPurchasesAsync);
        orgs.MapGet("/{orgId:guid}/purchases/{purchaseId:guid}", GetPurchaseAsync);
        orgs.MapGet("/{orgId:guid}/subscriptions", ListSubscriptionsAsync);
        orgs.MapGet("/{orgId:guid}/subscriptions/{subscriptionId:guid}", GetSubscriptionAsync);
        orgs.MapPost("/{orgId:guid}/subscriptions/{subscriptionId:guid}/cancel", CancelSubscriptionAsync);
        orgs.MapGet("/{orgId:guid}/entitlements", ListEntitlementsAsync);
        orgs.MapGet("/{orgId:guid}/entitlements/{entitlementId:guid}", GetEntitlementAsync);
        orgs.MapPost("/{orgId:guid}/entitlements/{entitlementId:guid}/assignments", AssignEntitlementAsync);
        orgs.MapDelete(
            "/{orgId:guid}/entitlements/{entitlementId:guid}/assignments/{assignmentId:guid}",
            UnassignEntitlementAsync);

        orgs.MapGet("/{orgId:guid}/billing/overview", GetBillingOverviewAsync);
        orgs.MapGet("/{orgId:guid}/billing/invoices", ListBillingInvoicesAsync);
        orgs.MapGet("/{orgId:guid}/billing/invoices/{invoiceId:guid}", GetBillingInvoiceAsync);
        orgs.MapGet("/{orgId:guid}/billing/account", GetBillingAccountAsync);
        orgs.MapPut("/{orgId:guid}/billing/account", UpdateBillingAccountAsync);
        orgs.MapPost("/{orgId:guid}/billing/payment-method-session", CreatePaymentMethodSessionAsync);

        RouteGroupBuilder products = portal.MapGroup("/products").RequireAuthorization(PortalAuthDefaults.Scheme);
        products.MapGet("/", ListProductsAsync);
        products.MapGet("/{productId:guid}", GetProductAsync);
        products.MapGet("/{productId:guid}/plans", ListProductPlansAsync);

        RouteGroupBuilder activation = portal.MapGroup("/activation").RequireAuthorization(PortalAuthDefaults.Scheme);
        activation.MapGet("/{code}", GetActivationAsync);
        activation.MapPost("/{code}/confirm", ConfirmActivationAsync);

        return app;
    }

    private static async Task<IResult> RegisterAsync(
        PortalRegisterBody body,
        IPortalAuthService auth,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body.Email)
            || string.IsNullOrWhiteSpace(body.DisplayName)
            || string.IsNullOrWhiteSpace(body.Password)
            || string.IsNullOrWhiteSpace(body.OrganizationName))
        {
            return Results.BadRequest(new { error = "email, displayName, organizationName, and password are required." });
        }

        try
        {
            PortalRegisterResult result = await auth.RegisterAsync(
                new PortalRegisterRequest
                {
                    Email = body.Email,
                    DisplayName = body.DisplayName,
                    Password = body.Password,
                    OrganizationName = body.OrganizationName,
                },
                cancellationToken).ConfigureAwait(false);
            return Results.Ok(new
            {
                userId = result.UserId,
                email = result.Email,
                status = result.Status,
                verificationRequired = result.VerificationRequired,
            });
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

    private static async Task<IResult> LoginAsync(
        HttpContext httpContext,
        PortalLoginBody body,
        IPortalAuthService auth,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body.Email) || string.IsNullOrWhiteSpace(body.Password))
        {
            return Results.BadRequest(new { error = "email and password are required." });
        }

        PortalLoginOutcome outcome = await auth.LoginAsync(
            new PortalLoginRequest
            {
                Email = body.Email,
                Password = body.Password,
                UserAgent = httpContext.Request.Headers.UserAgent.ToString(),
                IpAddress = httpContext.Connection.RemoteIpAddress?.ToString(),
            },
            cancellationToken).ConfigureAwait(false);

        if (outcome.Success is not null)
        {
            return Results.Ok(MapAuth(outcome.Success));
        }

        return outcome.Failure switch
        {
            PortalLoginFailureReason.EmailVerificationRequired =>
                Results.Json(new { error = "Email verification required.", code = "EmailVerificationRequired" }, statusCode: StatusCodes.Status403Forbidden),
            PortalLoginFailureReason.Locked =>
                Results.Json(new { error = "Account temporarily locked.", code = "Locked" }, statusCode: StatusCodes.Status403Forbidden),
            // Suspended/Disabled map to InvalidCredentials for enumeration safety.
            _ => Results.Json(new { error = "Invalid email or password." }, statusCode: StatusCodes.Status401Unauthorized),
        };
    }

    private static async Task<IResult> VerifyEmailAsync(
        PortalTokenBody body,
        IPortalAuthService auth,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body.Email) || string.IsNullOrWhiteSpace(body.Token))
        {
            return Results.BadRequest(new { error = "email and token are required." });
        }

        bool ok = await auth.VerifyEmailAsync(body.Email, body.Token, cancellationToken).ConfigureAwait(false);
        return ok
            ? Results.Ok(new { verified = true })
            : Results.BadRequest(new { error = "Invalid or expired verification token." });
    }

    private static async Task<IResult> ResendVerificationAsync(
        PortalEmailBody body,
        IPortalAuthService auth,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body.Email))
        {
            return Results.BadRequest(new { error = "email is required." });
        }

        await auth.ResendVerificationAsync(body.Email, cancellationToken).ConfigureAwait(false);
        return Results.Ok(new { sent = true });
    }

    private static async Task<IResult> ForgotPasswordAsync(
        PortalEmailBody body,
        IPortalAuthService auth,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body.Email))
        {
            return Results.BadRequest(new { error = "email is required." });
        }

        await auth.RequestPasswordResetAsync(body.Email, cancellationToken).ConfigureAwait(false);
        return Results.Ok(new { sent = true });
    }

    private static async Task<IResult> ResetPasswordAsync(
        PortalResetBody body,
        IPortalAuthService auth,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body.Email)
            || string.IsNullOrWhiteSpace(body.Token)
            || string.IsNullOrWhiteSpace(body.NewPassword))
        {
            return Results.BadRequest(new { error = "email, token, and newPassword are required." });
        }

        try
        {
            bool ok = await auth.ResetPasswordAsync(
                new PortalResetPasswordRequest
                {
                    Email = body.Email,
                    Token = body.Token,
                    NewPassword = body.NewPassword,
                },
                cancellationToken).ConfigureAwait(false);
            return ok
                ? Results.Ok(new { reset = true })
                : Results.BadRequest(new { error = "Invalid or expired reset token." });
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> RefreshAsync(
        HttpContext httpContext,
        PortalRefreshBody body,
        IPortalAuthService auth,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body.RefreshToken))
        {
            return Results.BadRequest(new { error = "refreshToken is required." });
        }

        PortalAuthResult? result = await auth.RefreshAsync(
            new PortalRefreshRequest
            {
                RefreshToken = body.RefreshToken,
                UserAgent = httpContext.Request.Headers.UserAgent.ToString(),
                IpAddress = httpContext.Connection.RemoteIpAddress?.ToString(),
            },
            cancellationToken).ConfigureAwait(false);
        return result is null
            ? Results.Unauthorized()
            : Results.Ok(MapAuth(result));
    }

    private static async Task<IResult> MeAsync(
        HttpContext httpContext,
        IPortalAuthService auth,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        PortalUserDto? user = await auth.GetUserAsync(userId, cancellationToken).ConfigureAwait(false);
        return user is null ? Results.Unauthorized() : Results.Ok(user);
    }

    private static async Task<IResult> GetNotificationPreferencesAsync(
        HttpContext httpContext,
        INotificationPreferenceService preferences,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        IReadOnlyList<NotificationPreferenceDto> list = await preferences
            .GetAsync(userId, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(list);
    }

    private static async Task<IResult> UpdateNotificationPreferencesAsync(
        HttpContext httpContext,
        List<NotificationPreferenceUpdateRequest> body,
        INotificationPreferenceService preferences,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        IReadOnlyList<NotificationPreferenceDto> list = await preferences
            .UpdateAsync(userId, body ?? [], cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(list);
    }

    private static async Task<IResult> GetOnboardingAsync(
        Guid? organizationId,
        HttpContext httpContext,
        IOnboardingStatusService onboarding,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        OnboardingStatusDto status = await onboarding
            .GetAsync(userId, organizationId, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(status);
    }

    private static async Task<IResult> ChangePasswordAsync(
        HttpContext httpContext,
        PortalChangePasswordBody body,
        IPortalAuthService auth,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(body.CurrentPassword) || string.IsNullOrWhiteSpace(body.NewPassword))
        {
            return Results.BadRequest(new { error = "currentPassword and newPassword are required." });
        }

        try
        {
            await auth.ChangePasswordAsync(
                userId,
                new PortalChangePasswordRequest
                {
                    CurrentPassword = body.CurrentPassword,
                    NewPassword = body.NewPassword,
                },
                cancellationToken).ConfigureAwait(false);
            return Results.Ok(new { changed = true });
        }
        catch (UnauthorizedAccessException ex)
        {
            return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status403Forbidden);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> ListSessionsAsync(
        HttpContext httpContext,
        IPortalAuthService auth,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Guid? current = Guid.TryParse(httpContext.Request.Headers["X-UMBFY-Session-Id"], out Guid sid) ? sid : null;
        IReadOnlyList<PortalSessionDto> sessions = await auth
            .ListSessionsAsync(userId, current, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(sessions);
    }

    private static async Task<IResult> RevokeSessionAsync(
        Guid sessionId,
        HttpContext httpContext,
        IPortalAuthService auth,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        await auth.RevokeSessionAsync(userId, sessionId, cancellationToken).ConfigureAwait(false);
        return Results.Ok(new { revoked = true });
    }

    private static async Task<IResult> RevokeOtherSessionsAsync(
        HttpContext httpContext,
        PortalSessionBody body,
        IPortalAuthService auth,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        if (body.CurrentSessionId == Guid.Empty)
        {
            return Results.BadRequest(new { error = "currentSessionId is required." });
        }

        await auth.RevokeOtherSessionsAsync(userId, body.CurrentSessionId, cancellationToken).ConfigureAwait(false);
        return Results.Ok(new { revoked = true });
    }

    private static async Task<IResult> LogoutAsync(
        HttpContext httpContext,
        PortalSessionBody body,
        IPortalAuthService auth,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        if (body.CurrentSessionId != Guid.Empty)
        {
            await auth.RevokeSessionAsync(userId, body.CurrentSessionId, cancellationToken).ConfigureAwait(false);
        }

        return Results.Ok(new { loggedOut = true });
    }

    private static async Task<IResult> ListOrganizationsAsync(
        HttpContext httpContext,
        IPortalOrganizationService organizations,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        IReadOnlyList<PortalOrganizationDto> items = await organizations
            .ListForUserAsync(userId, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(items);
    }

    private static async Task<IResult> GetOrganizationAsync(
        Guid orgId,
        HttpContext httpContext,
        IPortalAuthorizationService authz,
        IPortalOrganizationService organizations,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        if (!await authz.EnsureMembershipAsync(userId, orgId, cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            return Results.Json(new { error = "Not a member of this organization." }, statusCode: StatusCodes.Status403Forbidden);
        }

        PortalOrganizationDto? org = await organizations.GetAsync(userId, orgId, cancellationToken).ConfigureAwait(false);
        return org is null ? Results.NotFound() : Results.Ok(org);
    }

    private static async Task<IResult> ListMembersAsync(
        Guid orgId,
        HttpContext httpContext,
        IPortalAuthorizationService authz,
        IPortalOrganizationService organizations,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        if (!await authz.EnsureMembershipAsync(userId, orgId, cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            return Results.Json(new { error = "Not a member of this organization." }, statusCode: StatusCodes.Status403Forbidden);
        }

        IReadOnlyList<PortalMemberDto> members = await organizations
            .ListMembersAsync(userId, orgId, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(members);
    }

    private static async Task<IResult> GetDashboardAsync(
        Guid orgId,
        HttpContext httpContext,
        IPortalAuthorizationService authz,
        IPortalDashboardService dashboard,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        if (!await authz.EnsureMembershipAsync(userId, orgId, cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            return Results.Json(new { error = "Not a member of this organization." }, statusCode: StatusCodes.Status403Forbidden);
        }

        PortalDashboardDto? result = await dashboard.GetDashboardAsync(userId, orgId, cancellationToken).ConfigureAwait(false);
        return result is null ? Results.NotFound() : Results.Ok(result);
    }

    private static async Task<IResult> ListInstallationsAsync(
        Guid orgId,
        HttpContext httpContext,
        IPortalAuthorizationService authz,
        IPortalInstallationService installations,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        if (!await authz.EnsureMembershipAsync(userId, orgId, cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            return Results.Json(new { error = "Not a member of this organization." }, statusCode: StatusCodes.Status403Forbidden);
        }

        IReadOnlyList<PortalInstallationDto> items = await installations
            .ListByOrgAsync(userId, orgId, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(items);
    }

    private static async Task<IResult> GetInstallationAsync(
        Guid orgId,
        Guid installationId,
        HttpContext httpContext,
        IPortalAuthorizationService authz,
        IPortalInstallationService installations,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        if (!await authz.EnsureMembershipAsync(userId, orgId, cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            return Results.Json(new { error = "Not a member of this organization." }, statusCode: StatusCodes.Status403Forbidden);
        }

        PortalInstallationDto? item = await installations
            .GetAsync(userId, orgId, installationId, cancellationToken)
            .ConfigureAwait(false);
        return item is null ? Results.NotFound() : Results.Ok(item);
    }

    private static async Task<IResult> ListPackagesAsync(
        Guid orgId,
        HttpContext httpContext,
        IPortalAuthorizationService authz,
        IPortalPackageService packages,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        if (!await authz.EnsureMembershipAsync(userId, orgId, cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            return Results.Json(new { error = "Not a member of this organization." }, statusCode: StatusCodes.Status403Forbidden);
        }

        IReadOnlyList<PortalPackageDto> items = await packages
            .ListOrgPackagesAsync(userId, orgId, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(items);
    }

    private static async Task<IResult> GetPackageAsync(
        Guid orgId,
        string packageId,
        HttpContext httpContext,
        IPortalAuthorizationService authz,
        IPortalPackageService packages,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        if (!await authz.EnsureMembershipAsync(userId, orgId, cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            return Results.Json(new { error = "Not a member of this organization." }, statusCode: StatusCodes.Status403Forbidden);
        }

        PortalPackageDto? item = await packages
            .GetOrgPackageAsync(userId, orgId, packageId, cancellationToken)
            .ConfigureAwait(false);
        return item is null ? Results.NotFound() : Results.Ok(item);
    }

    private static async Task<IResult> ListOrgPackageReleasesAsync(
        Guid orgId,
        string packageId,
        HttpContext httpContext,
        IPortalAuthorizationService authz,
        IPackageReleaseCatalog catalog,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        if (!await authz.EnsureMembershipAsync(userId, orgId, cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            return Results.Json(new { error = "Not a member of this organization." }, statusCode: StatusCodes.Status403Forbidden);
        }

        IReadOnlyList<PackageReleaseDto> releases = await catalog
            .ListPublishedAsync(packageId, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(releases);
    }

    private static async Task<IResult> GetOrgInstallationUpdatesAsync(
        Guid orgId,
        Guid installationId,
        HttpContext httpContext,
        IPortalAuthorizationService authz,
        IPortalInstallationService installations,
        IPackageUpdateEvaluator evaluator,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        if (!await authz.EnsureMembershipAsync(userId, orgId, cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            return Results.Json(new { error = "Not a member of this organization." }, statusCode: StatusCodes.Status403Forbidden);
        }

        PortalInstallationDto? installation = await installations
            .GetAsync(userId, orgId, installationId, cancellationToken)
            .ConfigureAwait(false);
        if (installation is null)
        {
            return Results.NotFound();
        }

        InstallationUpdatesDto updates = await evaluator
            .EvaluateInstallationAsync(installationId, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(updates);
    }

    private static async Task<IResult> ListLicensesAsync(
        Guid orgId,
        HttpContext httpContext,
        IPortalAuthorizationService authz,
        IPortalLicenseService licenses,
        string? status,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        if (!await authz.EnsureMembershipAsync(userId, orgId, cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            return Results.Json(new { error = "Not a member of this organization." }, statusCode: StatusCodes.Status403Forbidden);
        }

        IReadOnlyList<PortalLicenseDto> items = await licenses
            .ListByOrgAsync(userId, orgId, status, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(items);
    }

    private static async Task<IResult> ListSupportAsync(
        Guid orgId,
        HttpContext httpContext,
        IPortalAuthorizationService authz,
        IPortalSupportService support,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        if (!await authz.EnsureMembershipAsync(userId, orgId, cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            return Results.Json(new { error = "Not a member of this organization." }, statusCode: StatusCodes.Status403Forbidden);
        }

        IReadOnlyList<PortalSupportDto> items = await support
            .ListByOrgAsync(userId, orgId, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(items);
    }

    private static async Task<IResult> GetSupportAsync(
        Guid orgId,
        Guid submissionId,
        HttpContext httpContext,
        IPortalAuthorizationService authz,
        IPortalSupportService support,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        if (!await authz.EnsureMembershipAsync(userId, orgId, cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            return Results.Json(new { error = "Not a member of this organization." }, statusCode: StatusCodes.Status403Forbidden);
        }

        PortalSupportDto? item = await support
            .GetAsync(userId, orgId, submissionId, cancellationToken)
            .ConfigureAwait(false);
        return item is null ? Results.NotFound() : Results.Ok(item);
    }

    private static async Task<IResult> CreateSupportAsync(
        Guid orgId,
        PortalSupportBody body,
        HttpContext httpContext,
        IPortalAuthorizationService authz,
        IPortalSupportService support,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        if (!await authz.EnsureMembershipAsync(userId, orgId, cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            return Results.Json(new { error = "Not a member of this organization." }, statusCode: StatusCodes.Status403Forbidden);
        }

        if (string.IsNullOrWhiteSpace(body.Title) || string.IsNullOrWhiteSpace(body.Description))
        {
            return Results.BadRequest(new { error = "title and description are required." });
        }

        try
        {
            PortalSupportDto created = await support.CreateAsync(
                userId,
                orgId,
                new PortalSupportCreateRequest
                {
                    Title = body.Title,
                    Description = body.Description,
                    Type = body.Type,
                    Severity = body.Severity,
                    PackageId = body.PackageId,
                    PackageVersion = body.PackageVersion,
                    InstallationId = body.InstallationId,
                },
                cancellationToken).ConfigureAwait(false);
            return Results.Ok(created);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status403Forbidden);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> ListProductsAsync(
        ICatalogService catalog,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<PortalProductDto> products = await catalog
            .ListActiveProductsAsync(cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(products);
    }

    private static async Task<IResult> GetProductAsync(
        Guid productId,
        ICatalogService catalog,
        CancellationToken cancellationToken)
    {
        PortalProductDto? product = await catalog.GetProductAsync(productId, cancellationToken).ConfigureAwait(false);
        return product is null ? Results.NotFound() : Results.Ok(product);
    }

    private static async Task<IResult> ListProductPlansAsync(
        Guid productId,
        ICatalogService catalog,
        CancellationToken cancellationToken)
    {
        PortalProductDto? product = await catalog.GetProductAsync(productId, cancellationToken).ConfigureAwait(false);
        if (product is null || !string.Equals(product.Status, "Active", StringComparison.OrdinalIgnoreCase))
        {
            return Results.NotFound();
        }

        IReadOnlyList<PortalPlanDto> plans = await catalog.ListPlansAsync(productId, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(plans);
    }

    private static async Task<IResult> GetActivationAsync(
        string code,
        IInstallationActivationService activation,
        CancellationToken cancellationToken)
    {
        InstallationActivationPendingDto? pending = await activation
            .GetPendingActivationAsync(code, cancellationToken)
            .ConfigureAwait(false);
        return pending is null
            ? Results.NotFound(new { error = "Activation code is invalid or expired." })
            : Results.Ok(new
            {
                installationId = pending.InstallationId,
                installationKey = pending.InstallationKey,
                displayName = pending.DisplayName,
                domain = pending.Domain,
                environment = pending.Environment,
                umbracoVersion = pending.UmbracoVersion,
                hubVersion = pending.HubVersion,
                expiresUtc = pending.ExpiresUtc,
                status = pending.Status,
            });
    }

    private static async Task<IResult> ConfirmActivationAsync(
        string code,
        PortalConfirmActivationBody body,
        HttpContext httpContext,
        IInstallationActivationService activation,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        if (body.OrganizationId == Guid.Empty)
        {
            return Results.BadRequest(new { error = "organizationId is required." });
        }

        try
        {
            InstallationActivationConfirmResult result = await activation
                .ConfirmActivationAsync(
                    userId,
                    body.OrganizationId,
                    code,
                    new InstallationActivationConfirmRequest
                    {
                        OrganizationId = body.OrganizationId,
                        DisplayName = body.DisplayName,
                        Domain = body.Domain,
                    },
                    cancellationToken)
                .ConfigureAwait(false);

            return Results.Ok(new
            {
                installationId = result.InstallationId,
                organizationId = result.OrganizationId,
                status = result.Status,
            });
        }
        catch (UnauthorizedAccessException ex)
        {
            return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status403Forbidden);
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> CreateCheckoutAsync(
        Guid orgId,
        PortalCheckoutBody body,
        HttpContext httpContext,
        ICheckoutService checkout,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        if (body.PlanId == Guid.Empty || body.PriceId == Guid.Empty)
        {
            return Results.BadRequest(new { error = "planId and priceId are required." });
        }

        string successUrl = string.IsNullOrWhiteSpace(body.SuccessUrl)
            ? "/subscriptions?checkout=success"
            : body.SuccessUrl!;
        string cancelUrl = string.IsNullOrWhiteSpace(body.CancelUrl)
            ? "/products?checkout=canceled"
            : body.CancelUrl!;

        try
        {
            PortalCheckoutResultDto result = await checkout.CreateCheckoutAsync(
                    userId,
                    orgId,
                    body.PlanId,
                    body.PriceId,
                    successUrl,
                    cancelUrl,
                    body.StartTrial,
                    cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(result);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status403Forbidden);
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> CompleteTestCheckoutAsync(
        Guid orgId,
        Guid checkoutSessionId,
        HttpContext httpContext,
        ICheckoutService checkout,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        try
        {
            await checkout
                .CompleteTestCheckoutAsync(userId, orgId, checkoutSessionId, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(new { completed = true });
        }
        catch (UnauthorizedAccessException ex)
        {
            return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status403Forbidden);
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> ListPurchasesAsync(
        Guid orgId, int? skip, int? take, HttpContext httpContext,
        IPurchaseReadService purchases, CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        PurchasePageDto? result = await purchases.ListByOrganizationAsync(userId, orgId,
            skip ?? 0, take ?? 50, cancellationToken).ConfigureAwait(false);
        return result is null ? Results.StatusCode(StatusCodes.Status403Forbidden) : Results.Ok(result);
    }

    private static async Task<IResult> GetPurchaseAsync(
        Guid orgId, Guid purchaseId, HttpContext httpContext,
        IPurchaseReadService purchases, CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        PurchaseDetailDto? result = await purchases.GetByOrganizationAsync(userId, orgId, purchaseId,
            cancellationToken).ConfigureAwait(false);
        return result is null ? Results.NotFound() : Results.Ok(result);
    }

    private static async Task<IResult> ListSubscriptionsAsync(
        Guid orgId,
        HttpContext httpContext,
        ISubscriptionService subscriptions,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        IReadOnlyList<PortalSubscriptionDto> items = await subscriptions
            .ListByOrgAsync(userId, orgId, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(items);
    }

    private static async Task<IResult> GetSubscriptionAsync(
        Guid orgId,
        Guid subscriptionId,
        HttpContext httpContext,
        ISubscriptionService subscriptions,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        PortalSubscriptionDto? item = await subscriptions
            .GetAsync(userId, orgId, subscriptionId, cancellationToken)
            .ConfigureAwait(false);
        return item is null ? Results.NotFound() : Results.Ok(item);
    }

    private static async Task<IResult> CancelSubscriptionAsync(
        Guid orgId,
        Guid subscriptionId,
        PortalCancelSubscriptionBody body,
        HttpContext httpContext,
        ISubscriptionService subscriptions,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        try
        {
            PortalSubscriptionDto result = await subscriptions
                .CancelAsync(userId, orgId, subscriptionId, body.CancelAtPeriodEnd ?? true, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(result);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status403Forbidden);
        }
        catch (InvalidOperationException ex)
        {
            return Results.NotFound(new { error = ex.Message });
        }
    }

    private static async Task<IResult> ListEntitlementsAsync(
        Guid orgId,
        HttpContext httpContext,
        IEntitlementService entitlements,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        IReadOnlyList<PortalEntitlementDto> items = await entitlements
            .ListByOrgAsync(userId, orgId, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(items);
    }

    private static async Task<IResult> GetEntitlementAsync(
        Guid orgId,
        Guid entitlementId,
        HttpContext httpContext,
        IEntitlementService entitlements,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        PortalEntitlementDto? item = await entitlements
            .GetAsync(userId, orgId, entitlementId, cancellationToken)
            .ConfigureAwait(false);
        return item is null ? Results.NotFound() : Results.Ok(item);
    }

    private static async Task<IResult> AssignEntitlementAsync(
        Guid orgId,
        Guid entitlementId,
        PortalAssignBody body,
        HttpContext httpContext,
        IEntitlementService entitlements,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        if (body.InstallationId == Guid.Empty)
        {
            return Results.BadRequest(new { error = "installationId is required." });
        }

        try
        {
            PortalEntitlementAssignmentDto result = await entitlements
                .AssignInstallationAsync(userId, orgId, entitlementId, body.InstallationId, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(result);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status403Forbidden);
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> UnassignEntitlementAsync(
        Guid orgId,
        Guid entitlementId,
        Guid assignmentId,
        HttpContext httpContext,
        IEntitlementService entitlements,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        try
        {
            await entitlements
                .UnassignAsync(userId, orgId, entitlementId, assignmentId, cancellationToken)
                .ConfigureAwait(false);
            return Results.NoContent();
        }
        catch (UnauthorizedAccessException ex)
        {
            return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status403Forbidden);
        }
        catch (InvalidOperationException ex)
        {
            return Results.NotFound(new { error = ex.Message });
        }
    }

    private static async Task<IResult> GetBillingOverviewAsync(
        Guid orgId,
        HttpContext httpContext,
        IPortalBillingService billing,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        try
        {
            PortalBillingOverviewDto dto = await billing
                .GetOverviewAsync(userId, orgId, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(dto);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status403Forbidden);
        }
    }

    private static async Task<IResult> ListBillingInvoicesAsync(
        Guid orgId,
        HttpContext httpContext,
        IPortalBillingService billing,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        try
        {
            IReadOnlyList<PortalInvoiceSummaryDto> invoices = await billing
                .ListInvoicesAsync(userId, orgId, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(invoices);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status403Forbidden);
        }
    }

    private static async Task<IResult> GetBillingInvoiceAsync(
        Guid orgId,
        Guid invoiceId,
        HttpContext httpContext,
        IPortalBillingService billing,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        try
        {
            PortalInvoiceDetailDto? invoice = await billing
                .GetInvoiceAsync(userId, orgId, invoiceId, cancellationToken)
                .ConfigureAwait(false);
            return invoice is null ? Results.NotFound() : Results.Ok(invoice);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status403Forbidden);
        }
    }

    private static async Task<IResult> GetBillingAccountAsync(
        Guid orgId,
        HttpContext httpContext,
        IPortalBillingService billing,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        try
        {
            BillingAccountDto account = await billing
                .GetAccountAsync(userId, orgId, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(account);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status403Forbidden);
        }
    }

    private static async Task<IResult> UpdateBillingAccountAsync(
        Guid orgId,
        UpdateBillingAccountRequest body,
        HttpContext httpContext,
        IPortalBillingService billing,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        try
        {
            BillingAccountDto account = await billing
                .UpdateAccountAsync(userId, orgId, body, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(account);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status403Forbidden);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> CreatePaymentMethodSessionAsync(
        Guid orgId,
        PortalPaymentMethodSessionBody body,
        HttpContext httpContext,
        IPortalBillingService billing,
        CancellationToken cancellationToken)
    {
        if (!httpContext.TryGetPortalUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(body.ReturnUrl))
        {
            return Results.BadRequest(new { error = "returnUrl is required." });
        }

        try
        {
            ProviderPaymentMethodSessionResult session = await billing
                .CreatePaymentMethodSessionAsync(userId, orgId, body.ReturnUrl, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(session);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status403Forbidden);
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static object MapAuth(PortalAuthResult result) => new
    {
        userId = result.UserId,
        email = result.Email,
        displayName = result.DisplayName,
        accessToken = result.AccessToken,
        expiresUtc = result.ExpiresUtc,
        defaultOrganizationId = result.DefaultOrganizationId,
        refreshToken = result.RefreshToken,
        sessionId = result.SessionId,
    };

    private sealed class PortalRegisterBody
    {
        public string? Email { get; set; }

        public string? DisplayName { get; set; }

        public string? Password { get; set; }

        public string? OrganizationName { get; set; }
    }

    private sealed class PortalLoginBody
    {
        public string? Email { get; set; }

        public string? Password { get; set; }
    }

    private sealed class PortalEmailBody
    {
        public string? Email { get; set; }
    }

    private sealed class PortalTokenBody
    {
        public string? Email { get; set; }

        public string? Token { get; set; }
    }

    private sealed class PortalResetBody
    {
        public string? Email { get; set; }

        public string? Token { get; set; }

        public string? NewPassword { get; set; }
    }

    private sealed class PortalRefreshBody
    {
        public string? RefreshToken { get; set; }
    }

    private sealed class PortalChangePasswordBody
    {
        public string? CurrentPassword { get; set; }

        public string? NewPassword { get; set; }
    }

    private sealed class PortalSessionBody
    {
        public Guid CurrentSessionId { get; set; }
    }

    private sealed class PortalSupportBody
    {
        public string? Title { get; set; }

        public string? Description { get; set; }

        public SupportSubmissionType Type { get; set; } = SupportSubmissionType.GeneralFeedback;

        public SupportSeverity? Severity { get; set; }

        public string? PackageId { get; set; }

        public string? PackageVersion { get; set; }

        public Guid? InstallationId { get; set; }
    }

    private sealed class PortalCheckoutBody
    {
        public Guid PlanId { get; set; }

        public Guid PriceId { get; set; }

        public bool StartTrial { get; set; }

        public string? SuccessUrl { get; set; }

        public string? CancelUrl { get; set; }

        // Intentionally ignored — amounts come from catalog prices only.
        public long? Amount { get; set; }
    }

    private sealed class PortalCancelSubscriptionBody
    {
        public bool? CancelAtPeriodEnd { get; set; }
    }

    private sealed class PortalAssignBody
    {
        public Guid InstallationId { get; set; }
    }

    private sealed class PortalConfirmActivationBody
    {
        public Guid OrganizationId { get; set; }

        public string? DisplayName { get; set; }

        public string? Domain { get; set; }
    }

    private sealed class PortalPaymentMethodSessionBody
    {
        public string? ReturnUrl { get; set; }
    }
}
