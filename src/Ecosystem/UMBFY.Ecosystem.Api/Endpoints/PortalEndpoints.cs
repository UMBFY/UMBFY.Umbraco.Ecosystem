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

        RouteGroupBuilder auth = portal.MapGroup("/auth");
        auth.MapPost("/register", RegisterAsync);
        auth.MapPost("/login", LoginAsync);
        auth.MapGet("/me", MeAsync).RequireAuthorization(PortalAuthDefaults.Scheme);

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
            || string.IsNullOrWhiteSpace(body.Password))
        {
            return Results.BadRequest(new { error = "email, displayName, and password are required." });
        }

        try
        {
            PortalAuthResult result = await auth.RegisterAsync(
                new PortalRegisterRequest
                {
                    Email = body.Email,
                    DisplayName = body.DisplayName,
                    Password = body.Password,
                    OrganizationName = body.OrganizationName,
                },
                cancellationToken).ConfigureAwait(false);
            return Results.Ok(MapAuth(result));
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
        PortalLoginBody body,
        IPortalAuthService auth,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body.Email) || string.IsNullOrWhiteSpace(body.Password))
        {
            return Results.BadRequest(new { error = "email and password are required." });
        }

        PortalAuthResult? result = await auth.LoginAsync(
            new PortalLoginRequest
            {
                Email = body.Email,
                Password = body.Password,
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
