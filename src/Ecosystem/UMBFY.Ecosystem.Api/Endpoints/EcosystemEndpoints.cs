using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Api.Auth;
using UMBFY.Ecosystem.Api.Models;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Application.Services;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Services;

namespace UMBFY.Ecosystem.Api.Endpoints;

public static class EcosystemEndpoints
{
    public static IEndpointRouteBuilder MapEcosystemEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder v1 = app.MapGroup("/api/v1").RequireRateLimiting("api");

        v1.MapPost("/installations/register", RegisterAsync);
        v1.MapPost("/installations/{id:guid}/heartbeat", HeartbeatAsync);
        v1.MapPost("/installations/activation/start", StartActivationAsync);
        v1.MapGet("/installations/activation/status", GetActivationStatusAsync);
        v1.MapGet("/packages", ListPackagesAsync);
        v1.MapGet("/packages/{packageId}", GetPackageAsync);
        v1.MapPost("/support/submissions", CreateSupportAsync);

        // Reports from websites that are not connected to UMBFY: anonymous, one report per call, rate limited per IP.
        app.MapPost("/api/v1/public/support-reports", CreatePublicReportAsync)
            .RequireRateLimiting("public-report")
            .WithMetadata(new RequestSizeLimitAttribute(64 * 1024));

        // Anonymous usage statistics from websites that opted in: no credential, no domain; rate limited per IP.
        app.MapPost("/api/v1/public/usage", RecordUsageAsync)
            .RequireRateLimiting("public-usage")
            .WithMetadata(new RequestSizeLimitAttribute(16 * 1024));
        v1.MapGet("/support/submissions/{id:guid}", GetSupportAsync);
        v1.MapPut("/ratings/{packageId}", UpsertRatingAsync);
        v1.MapGet("/ratings/{packageId}", GetRatingAsync);
        v1.MapGet("/ratings/{packageId}/aggregate", GetRatingAggregateAsync);

        v1.MapGet("/installations/{id:guid}/licenses", ListInstallationLicensesAsync);
        v1.MapGet("/installations/{id:guid}/updates", GetInstallationUpdatesAsync);

        // What a website has used of its plan's lifetime totals (e.g. created pages). Only ids and counts are sent.
        const string Allowances = "/installations/{id:guid}/packages/{packageId}/allowances";
        v1.MapGet(Allowances, GetAllowancesAsync);
        v1.MapPost(Allowances + "/{key}/reserve", ReserveAllowanceAsync).WithMetadata(new RequestSizeLimitAttribute(16 * 1024));
        v1.MapPost(Allowances + "/{key}/confirm", ConfirmAllowanceAsync).WithMetadata(new RequestSizeLimitAttribute(16 * 1024));
        v1.MapPost(Allowances + "/{key}/release", ReleaseAllowanceAsync).WithMetadata(new RequestSizeLimitAttribute(16 * 1024));

        app.MapPost("/api/ecosystem/v1/payments/webhook", PaymentWebhookAsync)
            .RequireRateLimiting("api")
            .AllowAnonymous();

        RouteGroupBuilder ecosystem = app.MapGroup("/api/ecosystem/v1").RequireRateLimiting("api");
        ecosystem.MapGet("/packages/{packageId}/releases", ListPackageReleasesAsync);
        ecosystem.MapGet("/packages/{packageId}/releases/latest", GetLatestPackageReleaseAsync);
        ecosystem.MapGet("/installations/{installationId:guid}/updates", GetEcosystemInstallationUpdatesAsync);
        ecosystem.MapPost("/releases", PublishReleaseAsync).AllowAnonymous();

        return app;
    }

    private static async Task<IResult> RegisterAsync(
        RegisterInstallationBody body,
        IInstallationService installations,
        IOptions<EcosystemDbOptions> options,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        string? bootstrap = options.Value.BootstrapToken;
        if (!string.IsNullOrWhiteSpace(bootstrap))
        {
            if (!httpContext.Request.Headers.TryGetValue(InstallationAuthDefaults.BootstrapTokenHeader, out var provided)
                || !string.Equals(provided.ToString(), bootstrap, StringComparison.Ordinal))
            {
                return Results.Unauthorized();
            }
        }

        var request = new InstallationRegistrationRequest
        {
            InstallationKey = body.InstallationKey,
            OrganizationName = body.OrganizationName,
            UmbracoVersion = body.UmbracoVersion,
            HubVersion = body.HubVersion,
            Environment = body.Environment,
            Packages = (body.Packages ?? [])
                .Where(p => !string.IsNullOrWhiteSpace(p.PackageId) && !string.IsNullOrWhiteSpace(p.Version))
                .Select(p => new InstallationPackageDto
                {
                    PackageId = p.PackageId!,
                    Version = p.Version!,
                })
                .ToArray(),
        };

        InstallationRegistrationResult result = await installations
            .RegisterAsync(request, cancellationToken)
            .ConfigureAwait(false);

        return Results.Ok(new
        {
            installationId = result.InstallationId,
            installationKey = result.InstallationKey,
            credential = result.Credential,
            organizationId = result.OrganizationId,
        });
    }

    private static async Task<IResult> HeartbeatAsync(
        Guid id,
        HeartbeatBody body,
        IInstallationService installations,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Guid authenticatedId = httpContext.GetInstallationId();
        if (authenticatedId != id)
        {
            return Results.Json(new { error = "Installation mismatch." }, statusCode: StatusCodes.Status403Forbidden);
        }

        await installations.HeartbeatAsync(
            id,
            new InstallationHeartbeatRequest
            {
                UmbracoVersion = body.UmbracoVersion,
                HubVersion = body.HubVersion,
                Environment = body.Environment,
                Packages = (body.Packages ?? [])
                    .Where(p => !string.IsNullOrWhiteSpace(p.PackageId) && !string.IsNullOrWhiteSpace(p.Version))
                    .Select(p => new InstallationPackageDto
                    {
                        PackageId = p.PackageId!,
                        Version = p.Version!,
                    })
                    .ToArray(),
            },
            cancellationToken).ConfigureAwait(false);

        return Results.NoContent();
    }

    private static async Task<IResult> StartActivationAsync(
        StartActivationBody? body,
        IInstallationActivationService activation,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Guid installationId = httpContext.GetInstallationId();
        try
        {
            InstallationActivationStartResult result = await activation
                .StartActivationAsync(
                    installationId,
                    new InstallationActivationStartRequest
                    {
                        DisplayName = body?.DisplayName,
                        Domain = body?.Domain,
                    },
                    cancellationToken)
                .ConfigureAwait(false);

            return Results.Ok(new
            {
                activationRequestId = result.ActivationRequestId,
                activationUrl = result.ActivationUrl,
                expiresUtc = result.ExpiresUtc,
                status = result.Status,
            });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
    }

    private static async Task<IResult> GetActivationStatusAsync(
        IInstallationActivationService activation,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Guid installationId = httpContext.GetInstallationId();
        InstallationActivationStatusDto status = await activation
            .PollActivationStatusAsync(installationId, cancellationToken)
            .ConfigureAwait(false);

        return Results.Ok(new
        {
            installationId = status.InstallationId,
            organizationId = status.OrganizationId,
            isConnected = status.IsConnected,
            status = status.Status,
            pendingExpiresUtc = status.PendingExpiresUtc,
        });
    }

    private static async Task<IResult> ListPackagesAsync(
        IPackageCatalogService catalog,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<CatalogPackage> packages = await catalog.ListAsync(cancellationToken).ConfigureAwait(false);
        return Results.Ok(packages.Select(MapPackage));
    }

    private static async Task<IResult> GetPackageAsync(
        string packageId,
        IPackageCatalogService catalog,
        CancellationToken cancellationToken)
    {
        CatalogPackage? package = await catalog.GetAsync(packageId, cancellationToken).ConfigureAwait(false);
        return package is null ? Results.NotFound() : Results.Ok(MapPackage(package));
    }

    private static async Task<IResult> CreateSupportAsync(
        SupportSubmissionBody body,
        ISupportSubmissionService support,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (body.ClientSubmissionId == Guid.Empty
            || string.IsNullOrWhiteSpace(body.Title)
            || string.IsNullOrWhiteSpace(body.Description))
        {
            return Results.BadRequest(new { error = "clientSubmissionId, title, and description are required." });
        }

        Guid installationId = httpContext.GetInstallationId();
        SupportSubmission submission = await support.CreateAsync(
            installationId,
            new SupportSubmissionCreateRequest
            {
                ClientSubmissionId = body.ClientSubmissionId,
                PackageId = body.PackageId,
                PackageVersion = body.PackageVersion,
                Type = body.Type,
                Title = body.Title,
                Description = body.Description,
                Severity = body.Severity,
                DiagnosticsIncluded = body.DiagnosticsIncluded,
                DiagnosticsJson = body.DiagnosticsJson,
            },
            cancellationToken).ConfigureAwait(false);

        return Results.Ok(new
        {
            id = submission.Id,
            clientSubmissionId = submission.ClientSubmissionId,
            status = submission.Status.ToString(),
            createdUtc = submission.CreatedUtc,
        });
    }

    private static async Task<IResult> RecordUsageAsync(
        AnonymousUsageBody body,
        IAnonymousUsageService usage,
        CancellationToken cancellationToken)
    {
        AnonymousUsageReportRequest request = new()
        {
            AnonymousId = body.AnonymousId,
            UmbracoVersion = body.UmbracoVersion,
            HubVersion = body.HubVersion,
            Environment = body.Environment,
            Packages = body.Packages?
                .Select(p => new AnonymousUsagePackage(p.Id ?? string.Empty, p.Version ?? string.Empty))
                .ToArray(),
        };

        IReadOnlyList<string> errors = AnonymousUsageRules.Validate(request);
        if (errors.Count > 0)
        {
            return Results.BadRequest(new { error = string.Join(" ", errors), errors });
        }

        await usage.RecordAsync(request, cancellationToken).ConfigureAwait(false);
        return Results.NoContent();
    }

    private static async Task<IResult> CreatePublicReportAsync(
        PublicSupportReportBody body,
        IPublicSupportReportService reports,
        CancellationToken cancellationToken)
    {
        PublicSupportReportRequest request = new()
        {
            ClientSubmissionId = body.ClientSubmissionId,
            Type = body.Type,
            Title = body.Title,
            Description = body.Description,
            Severity = body.Severity,
            PackageId = body.PackageId,
            PackageVersion = body.PackageVersion,
            UmbracoVersion = body.UmbracoVersion,
            HubVersion = body.HubVersion,
            InstalledPackages = body.InstalledPackages,
            ContactEmail = body.ContactEmail,
            DiagnosticsIncluded = body.DiagnosticsIncluded,
            DiagnosticsJson = body.DiagnosticsJson,
        };

        IReadOnlyList<string> errors = PublicSupportReportRules.Validate(request);
        if (errors.Count > 0)
        {
            return Results.BadRequest(new { error = string.Join(" ", errors), errors });
        }

        SupportSubmission submission = await reports.CreateAsync(request, cancellationToken).ConfigureAwait(false);
        return Results.Ok(new
        {
            id = submission.Id,
            clientSubmissionId = submission.ClientSubmissionId,
            status = submission.Status.ToString(),
            createdUtc = submission.CreatedUtc,
        });
    }

    private static async Task<IResult> GetSupportAsync(
        Guid id,
        ISupportSubmissionService support,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        SupportSubmission? submission = await support.GetAsync(id, cancellationToken).ConfigureAwait(false);
        if (submission is null)
        {
            return Results.NotFound();
        }

        if (submission.InstallationId != httpContext.GetInstallationId())
        {
            return Results.Json(new { error = "Submission belongs to another installation." }, statusCode: StatusCodes.Status403Forbidden);
        }

        return Results.Ok(new
        {
            id = submission.Id,
            clientSubmissionId = submission.ClientSubmissionId,
            packageId = submission.PackageId,
            type = submission.Type.ToString(),
            title = submission.Title,
            description = submission.Description,
            status = submission.Status.ToString(),
            createdUtc = submission.CreatedUtc,
            updatedUtc = submission.UpdatedUtc,
        });
    }

    private static async Task<IResult> UpsertRatingAsync(
        string packageId,
        RatingBody body,
        IRatingService ratings,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body.UserKeyHash) || body.Score is < 1 or > 5)
        {
            return Results.BadRequest(new { error = "userKeyHash and score (1-5) are required." });
        }

        Rating rating = await ratings.UpsertAsync(
            httpContext.GetInstallationId(),
            packageId,
            new RatingUpsertRequest
            {
                UserKeyHash = body.UserKeyHash,
                Score = body.Score,
                Comment = body.Comment,
            },
            cancellationToken).ConfigureAwait(false);

        return Results.Ok(new
        {
            id = rating.Id,
            packageId = rating.PackageId,
            score = rating.Score,
            comment = rating.Comment,
            updatedUtc = rating.UpdatedUtc,
        });
    }

    private static async Task<IResult> GetRatingAsync(
        string packageId,
        [FromQuery] string userKeyHash,
        IRatingService ratings,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userKeyHash))
        {
            return Results.BadRequest(new { error = "userKeyHash is required." });
        }

        Rating? rating = await ratings
            .GetAsync(httpContext.GetInstallationId(), packageId, userKeyHash, cancellationToken)
            .ConfigureAwait(false);
        return rating is null
            ? Results.NotFound()
            : Results.Ok(new
            {
                id = rating.Id,
                packageId = rating.PackageId,
                score = rating.Score,
                comment = rating.Comment,
                updatedUtc = rating.UpdatedUtc,
            });
    }

    private static async Task<IResult> GetRatingAggregateAsync(
        string packageId,
        IRatingService ratings,
        CancellationToken cancellationToken)
    {
        RatingAggregate aggregate = await ratings.GetAggregateAsync(packageId, cancellationToken).ConfigureAwait(false);
        return Results.Ok(new
        {
            packageId = aggregate.PackageId,
            count = aggregate.Count,
            averageScore = aggregate.AverageScore,
            distribution = new
            {
                score1 = aggregate.Distribution.ElementAtOrDefault(1),
                score2 = aggregate.Distribution.ElementAtOrDefault(2),
                score3 = aggregate.Distribution.ElementAtOrDefault(3),
                score4 = aggregate.Distribution.ElementAtOrDefault(4),
                score5 = aggregate.Distribution.ElementAtOrDefault(5),
            },
        });
    }

    private static async Task<IResult> ListInstallationLicensesAsync(
        Guid id,
        HttpContext httpContext,
        IInstallationLicenseQueryService licenses,
        CancellationToken cancellationToken)
    {
        Guid authenticatedId = httpContext.GetInstallationId();
        if (authenticatedId != id)
        {
            return Results.Json(new { error = "Installation mismatch." }, statusCode: StatusCodes.Status403Forbidden);
        }

        IReadOnlyList<InstallationLicenseDto> items = await licenses
            .ListForInstallationAsync(id, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(items);
    }

    private static async Task<IResult> GetAllowancesAsync(
        Guid id,
        string packageId,
        HttpContext httpContext,
        IAllowanceService allowances,
        CancellationToken cancellationToken) =>
        httpContext.GetInstallationId() != id
            ? InstallationMismatch()
            : Results.Ok(await allowances.GetAsync(id, packageId.Trim(), cancellationToken).ConfigureAwait(false));

    private static Task<IResult> ReserveAllowanceAsync(
        Guid id,
        string packageId,
        string key,
        AllowanceReferencesRequest body,
        HttpContext httpContext,
        IAllowanceService allowances,
        CancellationToken cancellationToken) =>
        WithReferencesAsync(id, key, body, httpContext, async (allowanceKey, references) =>
            Results.Ok(await allowances
                .ReserveAsync(id, packageId.Trim(), allowanceKey, references, cancellationToken)
                .ConfigureAwait(false)));

    private static Task<IResult> ConfirmAllowanceAsync(
        Guid id,
        string packageId,
        string key,
        AllowanceReferencesRequest body,
        HttpContext httpContext,
        IAllowanceService allowances,
        CancellationToken cancellationToken) =>
        WithReferencesAsync(id, key, body, httpContext, async (allowanceKey, references) =>
        {
            await allowances.ConfirmAsync(id, packageId.Trim(), allowanceKey, references, cancellationToken).ConfigureAwait(false);
            return Results.NoContent();
        });

    private static Task<IResult> ReleaseAllowanceAsync(
        Guid id,
        string packageId,
        string key,
        AllowanceReferencesRequest body,
        HttpContext httpContext,
        IAllowanceService allowances,
        CancellationToken cancellationToken) =>
        WithReferencesAsync(id, key, body, httpContext, async (allowanceKey, references) =>
        {
            await allowances.ReleaseAsync(id, packageId.Trim(), allowanceKey, references, cancellationToken).ConfigureAwait(false);
            return Results.NoContent();
        });

    private static async Task<IResult> WithReferencesAsync(
        Guid id,
        string key,
        AllowanceReferencesRequest body,
        HttpContext httpContext,
        Func<string, IReadOnlyList<string>, Task<IResult>> work)
    {
        if (httpContext.GetInstallationId() != id)
        {
            return InstallationMismatch();
        }

        string? allowanceKey = AllowanceRules.NormalizeKey(key);
        (IReadOnlyList<string> references, string? error) = AllowanceRules.ReadReferences(body.References);
        return allowanceKey is null || error is not null
            ? Results.BadRequest(new { error = error ?? "Unknown allowance key." })
            : await work(allowanceKey, references).ConfigureAwait(false);
    }

    private static IResult InstallationMismatch() =>
        Results.Json(new { error = "Installation mismatch." }, statusCode: StatusCodes.Status403Forbidden);

    private static async Task<IResult> GetInstallationUpdatesAsync(
        Guid id,
        HttpContext httpContext,
        IPackageUpdateEvaluator evaluator,
        CancellationToken cancellationToken)
    {
        Guid authenticatedId = httpContext.GetInstallationId();
        if (authenticatedId != id)
        {
            return Results.Json(new { error = "Installation mismatch." }, statusCode: StatusCodes.Status403Forbidden);
        }

        InstallationUpdatesDto result = await evaluator
            .EvaluateInstallationAsync(id, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(result);
    }

    private static async Task<IResult> ListPackageReleasesAsync(
        string packageId,
        IPackageReleaseCatalog catalog,
        string? channel,
        CancellationToken cancellationToken)
    {
        Domain.Enums.ReleaseChannel? parsed = null;
        if (!string.IsNullOrWhiteSpace(channel)
            && Enum.TryParse(channel, ignoreCase: true, out Domain.Enums.ReleaseChannel value))
        {
            parsed = value;
        }

        IReadOnlyList<PackageReleaseDto> releases = await catalog
            .ListPublishedAsync(packageId, parsed, cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(releases);
    }

    private static async Task<IResult> GetLatestPackageReleaseAsync(
        string packageId,
        IPackageReleaseCatalog catalog,
        string? umbracoVersion,
        string? hubVersion,
        string? channel,
        CancellationToken cancellationToken)
    {
        Domain.Enums.ReleaseChannel preferred = Domain.Enums.ReleaseChannel.Stable;
        if (!string.IsNullOrWhiteSpace(channel)
            && Enum.TryParse(channel, ignoreCase: true, out Domain.Enums.ReleaseChannel value))
        {
            preferred = value;
        }

        PackageReleaseDto? latest = await catalog
            .GetLatestCompatibleAsync(packageId, umbracoVersion, hubVersion, preferred, cancellationToken)
            .ConfigureAwait(false);
        return latest is null ? Results.NotFound() : Results.Ok(latest);
    }

    private static async Task<IResult> GetEcosystemInstallationUpdatesAsync(
        Guid installationId,
        HttpContext httpContext,
        IPackageUpdateEvaluator evaluator,
        CancellationToken cancellationToken)
    {
        // Installation-authenticated callers may only query themselves.
        if (httpContext.Items.ContainsKey(InstallationAuthDefaults.HttpContextInstallationIdItem))
        {
            Guid authenticatedId = httpContext.GetInstallationId();
            if (authenticatedId != installationId)
            {
                return Results.Json(new { error = "Installation mismatch." }, statusCode: StatusCodes.Status403Forbidden);
            }
        }
        else
        {
            return Results.Unauthorized();
        }

        InstallationUpdatesDto result = await evaluator
            .EvaluateInstallationAsync(installationId, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(result);
    }

    private static async Task<IResult> PublishReleaseAsync(
        PublishPackageReleaseRequest body,
        HttpContext httpContext,
        IPackageReleasePublisher publisher,
        IOptions<EcosystemReleaseOptions> options,
        CancellationToken cancellationToken)
    {
        string? configured = options.Value.PublishToken;
        if (string.IsNullOrWhiteSpace(configured))
        {
            return Results.Json(new { error = "Release publishing is not configured." }, statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        if (!httpContext.Request.Headers.TryGetValue("X-UMBFY-Release-Token", out var provided)
            || !string.Equals(provided.ToString(), configured, StringComparison.Ordinal))
        {
            return Results.Unauthorized();
        }

        try
        {
            PackageReleaseDto release = await publisher
                .UpsertDraftOrPublishAsync(body, cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(release);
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

    private static async Task<IResult> PaymentWebhookAsync(
        HttpContext httpContext,
        IPaymentWebhookService webhooks,
        CancellationToken cancellationToken)
    {
        httpContext.Request.EnableBuffering();
        using var memory = new MemoryStream();
        await httpContext.Request.Body.CopyToAsync(memory, cancellationToken).ConfigureAwait(false);
        if (memory.Length > 256 * 1024)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        string? signature = httpContext.Request.Headers["X-UMBFY-Test-Signature"].FirstOrDefault()
            ?? httpContext.Request.Headers["Stripe-Signature"].FirstOrDefault();

        var headers = httpContext.Request.Headers
            .ToDictionary(x => x.Key, x => x.Value.ToString(), StringComparer.OrdinalIgnoreCase);

        try
        {
            await webhooks.HandleAsync(
                    new PaymentWebhookRequest
                    {
                        Body = memory.ToArray(),
                        SignatureHeader = signature,
                        Headers = headers,
                    },
                    cancellationToken)
                .ConfigureAwait(false);
            return Results.Ok(new { received = true });
        }
        catch (InvalidOperationException)
        {
            return Results.Unauthorized();
        }
    }

    private static object MapPackage(CatalogPackage package) => new
    {
        packageId = package.PackageId,
        name = package.Name,
        description = package.Description,
        latestStableVersion = package.LatestStableVersion,
        documentationUrl = package.DocumentationUrl,
        status = package.Status.ToString(),
        supportedUmbracoVersions = package.SupportedUmbracoVersions,
    };
}
