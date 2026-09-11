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

        RouteGroupBuilder orgs = portal.MapGroup("/organizations").RequireAuthorization(PortalAuthDefaults.Scheme);
        orgs.MapGet("/", ListOrganizationsAsync);
        orgs.MapGet("/{orgId:guid}", GetOrganizationAsync);
        orgs.MapGet("/{orgId:guid}/members", ListMembersAsync);
        orgs.MapGet("/{orgId:guid}/dashboard", GetDashboardAsync);
        orgs.MapGet("/{orgId:guid}/installations", ListInstallationsAsync);
        orgs.MapGet("/{orgId:guid}/installations/{installationId:guid}", GetInstallationAsync);
        orgs.MapGet("/{orgId:guid}/packages", ListPackagesAsync);
        orgs.MapGet("/{orgId:guid}/packages/{packageId}", GetPackageAsync);
        orgs.MapGet("/{orgId:guid}/licenses", ListLicensesAsync);
        orgs.MapGet("/{orgId:guid}/support", ListSupportAsync);
        orgs.MapGet("/{orgId:guid}/support/{submissionId:guid}", GetSupportAsync);
        orgs.MapPost("/{orgId:guid}/support", CreateSupportAsync);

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
            PortalLoginFailureReason.Suspended =>
                Results.Json(new { error = "Account suspended.", code = "Suspended" }, statusCode: StatusCodes.Status403Forbidden),
            PortalLoginFailureReason.Disabled =>
                Results.Json(new { error = "Account disabled.", code = "Disabled" }, statusCode: StatusCodes.Status403Forbidden),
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
}
