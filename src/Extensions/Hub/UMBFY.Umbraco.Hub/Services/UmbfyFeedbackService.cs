using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Hub.Ecosystem;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Feedback;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Umbraco.Cms.Core.Configuration;

namespace UMBFY.Umbraco.Hub.Services;

/// <summary>Validates, enriches, persists, and optionally remotely submits Hub feedback.</summary>
public sealed class UmbfyFeedbackService
{
    private readonly IUmbfyFeedbackStore _store;
    private readonly IUmbfyPackageRegistry _registry;
    private readonly UmbfyDiagnosticsAggregator _diagnostics;
    private readonly IUmbfyEcosystemClient _ecosystemClient;
    private readonly IOptions<UmbfyEcosystemOptions> _ecosystemOptions;
    private readonly IUmbracoVersion? _umbracoVersion;
    private readonly ILogger<UmbfyFeedbackService> _logger;
    private readonly IUmbfyPublicReportClient? _publicReports;

    public UmbfyFeedbackService(
        IUmbfyFeedbackStore store,
        IUmbfyPackageRegistry registry,
        UmbfyDiagnosticsAggregator diagnostics,
        IUmbfyEcosystemClient ecosystemClient,
        IOptions<UmbfyEcosystemOptions> ecosystemOptions,
        ILogger<UmbfyFeedbackService> logger,
        IServiceProvider services,
        IUmbfyPublicReportClient? publicReports = null)
    {
        _publicReports = publicReports;
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
        _ecosystemClient = ecosystemClient ?? throw new ArgumentNullException(nameof(ecosystemClient));
        _ecosystemOptions = ecosystemOptions ?? throw new ArgumentNullException(nameof(ecosystemOptions));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        ArgumentNullException.ThrowIfNull(services);
        _umbracoVersion = services.GetService<IUmbracoVersion>();
    }

    public async Task<UmbfyFeedbackSubmitResult> SubmitAsync(
        UmbfyFeedbackSubmitRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        string? packageId = null;
        string? packageVersion = null;
        if (!string.IsNullOrWhiteSpace(request.PackageId))
        {
            if (!UmbfyPackageId.IsValid(request.PackageId))
            {
                return UmbfyFeedbackSubmitResult.Invalid(["PackageId is invalid."]);
            }

            UmbfyPackageInfo? package = _registry.GetById(request.PackageId);
            if (package is null)
            {
                return UmbfyFeedbackSubmitResult.Invalid(["PackageId is not registered."]);
            }

            packageId = package.Id;
            packageVersion = package.Version;
        }

        string? documentationUrl = string.IsNullOrWhiteSpace(request.DocumentationUrl)
            ? null
            : UmbfyExternalUrl.NormalizeOrNull(request.DocumentationUrl);

        string? diagnosticsJson = null;
        if (request.IncludeDiagnostics)
        {
            diagnosticsJson = await _diagnostics
                .SerializeForPackageAsync(packageId, cancellationToken)
                .ConfigureAwait(false);
        }

        bool remoteEnabled = HttpUmbfyEcosystemClient.IsConnected(_ecosystemOptions.Value);
        var submission = new UmbfyFeedbackSubmission
        {
            Id = Guid.NewGuid(),
            Type = request.Type,
            PackageId = packageId,
            PackageVersion = packageVersion,
            Title = request.Title?.Trim() ?? string.Empty,
            Description = request.Description?.Trim() ?? string.Empty,
            StepsToReproduce = TrimOrNull(request.StepsToReproduce),
            ExpectedBehavior = TrimOrNull(request.ExpectedBehavior),
            ActualBehavior = TrimOrNull(request.ActualBehavior),
            Severity = request.Severity,
            Category = request.Category,
            DocumentationUrl = documentationUrl,
            SuggestedCorrection = TrimOrNull(request.SuggestedCorrection),
            ProblemUseCase = TrimOrNull(request.ProblemUseCase),
            ProposedImprovement = TrimOrNull(request.ProposedImprovement),
            ExpectedBenefit = TrimOrNull(request.ExpectedBenefit),
            CreatedUtc = DateTimeOffset.UtcNow,
            Status = remoteEnabled ? UmbfyFeedbackStatus.Queued : UmbfyFeedbackStatus.SubmittedLocally,
            LocalUserKey = request.LocalUserKey,
            IncludeDiagnostics = request.IncludeDiagnostics,
            DiagnosticsSnapshotJson = diagnosticsJson,
            Environment = BuildEnvironment(),
            Attachments = [],
            OptionalRatingStars = request.OptionalRatingStars,
            RetryCount = 0,
            NextRetryUtc = remoteEnabled ? DateTimeOffset.UtcNow : null,
        };

        IReadOnlyList<string> errors = UmbfyFeedbackValidator.Validate(submission);
        if (errors.Count > 0)
        {
            return UmbfyFeedbackSubmitResult.Invalid(errors);
        }

        if (request.SendToUmbfy && !string.IsNullOrWhiteSpace(request.ContactEmail) && !IsPlainEmail(request.ContactEmail))
        {
            return UmbfyFeedbackSubmitResult.Invalid(["The reply e-mail address is not valid."]);
        }

        await _store.AddAsync(submission, cancellationToken).ConfigureAwait(false);

        if (!remoteEnabled)
        {
            if (request.SendToUmbfy && CanSendPublicReport)
            {
                return await SendPublicReportAsync(submission, request.ContactEmail, cancellationToken).ConfigureAwait(false);
            }

            return UmbfyFeedbackSubmitResult.Ok(submission, UmbfySubmissionResult.LocalOnly());
        }

        UmbfySubmissionResult remote = await TryRemoteAsync(submission, cancellationToken).ConfigureAwait(false);
        UmbfyFeedbackSubmission final = submission;

        if (remote.Mode == UmbfySubmissionMode.RemoteSubmitted)
        {
            Guid? remoteId = Guid.TryParse(remote.RemoteReference, out Guid parsed) ? parsed : null;
            final = submission.WithSyncState(
                UmbfyFeedbackStatus.Sent,
                remoteId,
                lastSyncError: null,
                retryCount: submission.RetryCount,
                nextRetryUtc: null);
            await _store.UpdateAsync(final, cancellationToken).ConfigureAwait(false);
        }
        else if (remote.IsPermanentFailure)
        {
            final = submission.WithSyncState(
                UmbfyFeedbackStatus.Failed,
                remoteSubmissionId: null,
                remote.Message,
                retryCount: submission.RetryCount,
                nextRetryUtc: null);
            await _store.UpdateAsync(final, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            // Keep Queued for outbox retry; local persist already succeeded.
            final = submission.WithSyncState(
                UmbfyFeedbackStatus.Queued,
                remoteSubmissionId: null,
                remote.Message,
                retryCount: submission.RetryCount,
                nextRetryUtc: DateTimeOffset.UtcNow.AddMinutes(1));
            await _store.UpdateAsync(final, cancellationToken).ConfigureAwait(false);
            _logger.LogInformation(
                "Feedback {FeedbackId} queued for Ecosystem sync: {Message}",
                submission.Id,
                remote.Message);
        }

        return UmbfyFeedbackSubmitResult.Ok(final, remote);
    }

    /// <summary>
    /// Whether "Also send this report to UMBFY" can be offered: the site is not connected (connected sites send every
    /// report anyway) and the option is on.
    /// </summary>
    public bool CanSendPublicReport =>
        !HttpUmbfyEcosystemClient.IsConnected(_ecosystemOptions.Value) && _publicReports?.IsAvailable == true;

    private async Task<UmbfyFeedbackSubmitResult> SendPublicReportAsync(
        UmbfyFeedbackSubmission submission,
        string? contactEmail,
        CancellationToken cancellationToken)
    {
        UmbfySubmissionResult remote;
        try
        {
            remote = await _publicReports!.SendAsync(submission, contactEmail, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Public report client threw unexpectedly.");
            remote = UmbfySubmissionResult.RemoteUnavailable("UMBFY is not reachable right now.");
        }

        // Sent: marked Sent with UMBFY's id. Not sent: the report stays saved here, with the reason; nothing retries,
        // because the editor agreed to one send, not to a background queue.
        UmbfyFeedbackSubmission final = remote.Mode == UmbfySubmissionMode.RemoteSubmitted
            ? submission.WithSyncState(
                UmbfyFeedbackStatus.Sent,
                Guid.TryParse(remote.RemoteReference, out Guid remoteId) ? remoteId : null,
                lastSyncError: null,
                retryCount: 0,
                nextRetryUtc: null)
            : submission.WithSyncState(
                UmbfyFeedbackStatus.SubmittedLocally,
                remoteSubmissionId: null,
                remote.Message,
                retryCount: 0,
                nextRetryUtc: null);
        await _store.UpdateAsync(final, cancellationToken).ConfigureAwait(false);
        return UmbfyFeedbackSubmitResult.Ok(final, remote);
    }

    internal static bool IsPlainEmail(string value)
    {
        string trimmed = value.Trim();
        return trimmed.Length <= 254
            && !trimmed.Any(char.IsWhiteSpace)
            && System.Net.Mail.MailAddress.TryCreate(trimmed, out System.Net.Mail.MailAddress? address)
            && string.Equals(address.Address, trimmed, StringComparison.OrdinalIgnoreCase);
    }

    public Task<UmbfyFeedbackSubmission?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _store.GetByIdAsync(id, cancellationToken);

    public Task<IReadOnlyList<UmbfyFeedbackSubmission>> ListAsync(
        int skip,
        int take,
        string? packageId,
        UmbfyFeedbackType? type,
        string? localUserKey,
        CancellationToken cancellationToken = default) =>
        _store.ListAsync(skip, take, packageId, type, localUserKey, cancellationToken);

    private async Task<UmbfySubmissionResult> TryRemoteAsync(
        UmbfyFeedbackSubmission submission,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _ecosystemClient.SubmitFeedbackAsync(submission, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Ecosystem feedback client threw unexpectedly.");
            return UmbfySubmissionResult.RemoteUnavailable("Remote Ecosystem client failed.");
        }
    }

    private UmbfyFeedbackEnvironmentMetadata BuildEnvironment()
    {
        IReadOnlyList<UmbfyPackageInfo> packages = _registry.GetAll();
        return new UmbfyFeedbackEnvironmentMetadata
        {
            UmbracoVersion = _umbracoVersion?.SemanticVersion?.ToString()
                ?? typeof(IUmbracoVersion).Assembly.GetName().Version?.ToString(),
            DotnetVersion = Environment.Version.ToString(),
            HubVersion = UmbfyPackageVersion.FromType(typeof(HubUmbfyPackage)),
            OsDescription = RuntimeInformation.OSDescription,
            InstalledPackages = packages.Select(package => $"{package.Id}@{package.Version}").ToArray(),
        };
    }

    private static string? TrimOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed class UmbfyFeedbackSubmitRequest
{
    public UmbfyFeedbackType Type { get; init; }

    public string? PackageId { get; init; }

    public string? Title { get; init; }

    public string? Description { get; init; }

    public string? StepsToReproduce { get; init; }

    public string? ExpectedBehavior { get; init; }

    public string? ActualBehavior { get; init; }

    public UmbfyFeedbackSeverity? Severity { get; init; }

    public UmbfyFeedbackCategory? Category { get; init; }

    public string? DocumentationUrl { get; init; }

    public string? SuggestedCorrection { get; init; }

    public string? ProblemUseCase { get; init; }

    public string? ProposedImprovement { get; init; }

    public string? ExpectedBenefit { get; init; }

    public bool IncludeDiagnostics { get; init; }

    public int? OptionalRatingStars { get; init; }

    public string? LocalUserKey { get; init; }

    /// <summary>
    /// The editor ticked "Also send this report to UMBFY" (only offered when the site is not connected). One send,
    /// for this report only.
    /// </summary>
    public bool SendToUmbfy { get; init; }

    /// <summary>Optional reply address the editor typed for that send. Never stored on the site.</summary>
    public string? ContactEmail { get; init; }
}

public sealed class UmbfyFeedbackSubmitResult
{
    public bool IsValid { get; init; }

    public IReadOnlyList<string> Errors { get; init; } = [];

    public UmbfyFeedbackSubmission? Submission { get; init; }

    public UmbfySubmissionResult? EcosystemResult { get; init; }

    public static UmbfyFeedbackSubmitResult Invalid(IReadOnlyList<string> errors) =>
        new() { IsValid = false, Errors = errors };

    public static UmbfyFeedbackSubmitResult Ok(UmbfyFeedbackSubmission submission, UmbfySubmissionResult ecosystem) =>
        new()
        {
            IsValid = true,
            Submission = submission,
            EcosystemResult = ecosystem,
        };
}
