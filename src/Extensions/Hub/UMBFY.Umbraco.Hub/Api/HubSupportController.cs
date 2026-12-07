using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.Hub.Api.Models;
using UMBFY.Umbraco.Hub.Configuration;
using UMBFY.Umbraco.Hub.Persistence;
using UMBFY.Umbraco.Hub.Services;
using UMBFY.Umbraco.Shared.Diagnostics;
using UMBFY.Umbraco.Shared.Feedback;
using UMBFY.Umbraco.Shared.PackageRegistry;
using UMBFY.Umbraco.Shared.Ratings;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.Hub.Api;

/// <summary>Hub support: feedback, ratings, and sanitized diagnostics (local-first).</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/hub")]
[ApiExplorerSettings(GroupName = "UMBFY Hub Support")]
public sealed class HubSupportController : ManagementApiControllerBase
{
    private readonly IUmbfyPackageRegistry _registry;
    private readonly UmbfyFeedbackService _feedbackService;
    private readonly UmbfyRatingService _ratingService;
    private readonly UmbfyDiagnosticsAggregator _diagnostics;
    private readonly FileUmbfyAttachmentStore _attachments;
    private readonly IUmbfyFeedbackStore _feedbackStore;
    private readonly IEnumerable<IUmbfyPackageDiagnosticsProvider> _diagnosticsProviders;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public HubSupportController(
        IUmbfyPackageRegistry registry,
        UmbfyFeedbackService feedbackService,
        UmbfyRatingService ratingService,
        UmbfyDiagnosticsAggregator diagnostics,
        FileUmbfyAttachmentStore attachments,
        IUmbfyFeedbackStore feedbackStore,
        IEnumerable<IUmbfyPackageDiagnosticsProvider> diagnosticsProviders,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _registry = registry;
        _feedbackService = feedbackService;
        _ratingService = ratingService;
        _diagnostics = diagnostics;
        _attachments = attachments;
        _feedbackStore = feedbackStore;
        _diagnosticsProviders = diagnosticsProviders;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    [HttpGet("support/options")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubSupportOptionsResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public IActionResult GetSupportOptions()
    {
        IUser? user = CurrentUser();
        if (!HubAccessEvaluator.CanViewHub(user))
        {
            return Unauthorized();
        }

        if (!HubAccessEvaluator.CanSubmitFeedback(user) && !HubAccessEvaluator.CanViewSubmissions(user))
        {
            return Forbid();
        }

        HashSet<string> diagnosticsIds = _diagnosticsProviders
            .Where(provider => provider.HasDiagnostics)
            .Select(provider => provider.PackageId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return Ok(new HubSupportOptionsResponseModel
        {
            Packages = _registry.GetAll()
                .Select(package => HubSupportPackageOptionResponseModel.From(
                    package,
                    diagnosticsIds.Contains(package.Id)))
                .ToArray(),
            CanSubmitFeedback = HubAccessEvaluator.CanSubmitFeedback(user),
            CanViewSubmissions = HubAccessEvaluator.CanViewSubmissions(user),
            CanIncludeDiagnostics = HubAccessEvaluator.CanIncludeDiagnostics(user),
            CanSendToUmbfy = _feedbackService.CanSendPublicReport,
        });
    }

    [HttpPost("feedback")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubFeedbackResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> SubmitFeedback(
        [FromBody] HubFeedbackSubmitRequestModel request,
        CancellationToken cancellationToken)
    {
        IUser? user = CurrentUser();
        if (!HubAccessEvaluator.CanViewHub(user))
        {
            return Unauthorized();
        }

        if (!HubAccessEvaluator.CanSubmitFeedback(user))
        {
            return Forbid();
        }

        if (request.IncludeDiagnostics && !HubAccessEvaluator.CanIncludeDiagnostics(user))
        {
            return Forbid();
        }

        if (!Enum.TryParse(request.Type, ignoreCase: true, out UmbfyFeedbackType feedbackType))
        {
            return BadRequest(new { errors = new[] { "Type is invalid." } });
        }

        UmbfyFeedbackSeverity? severity = null;
        if (!string.IsNullOrWhiteSpace(request.Severity))
        {
            if (!Enum.TryParse(request.Severity, ignoreCase: true, out UmbfyFeedbackSeverity parsedSeverity))
            {
                return BadRequest(new { errors = new[] { "Severity is invalid." } });
            }

            severity = parsedSeverity;
        }

        UmbfyFeedbackCategory? category = null;
        if (!string.IsNullOrWhiteSpace(request.Category))
        {
            if (!Enum.TryParse(request.Category, ignoreCase: true, out UmbfyFeedbackCategory parsedCategory))
            {
                return BadRequest(new { errors = new[] { "Category is invalid." } });
            }

            category = parsedCategory;
        }

        UmbfyFeedbackSubmitResult result = await _feedbackService.SubmitAsync(
            new UmbfyFeedbackSubmitRequest
            {
                Type = feedbackType,
                PackageId = request.PackageId,
                Title = request.Title,
                Description = request.Description,
                StepsToReproduce = request.StepsToReproduce,
                ExpectedBehavior = request.ExpectedBehavior,
                ActualBehavior = request.ActualBehavior,
                Severity = severity,
                Category = category,
                DocumentationUrl = request.DocumentationUrl,
                SuggestedCorrection = request.SuggestedCorrection,
                ProblemUseCase = request.ProblemUseCase,
                ProposedImprovement = request.ProposedImprovement,
                ExpectedBenefit = request.ExpectedBenefit,
                IncludeDiagnostics = request.IncludeDiagnostics,
                OptionalRatingStars = request.OptionalRatingStars,
                LocalUserKey = HubAccessEvaluator.GetLocalUserKey(user),
                SendToUmbfy = request.SendToUmbfy,
                ContactEmail = request.ContactEmail,
            },
            cancellationToken);

        if (!result.IsValid || result.Submission is null)
        {
            return BadRequest(new { errors = result.Errors });
        }

        return Ok(HubFeedbackResponseModel.From(
            result.Submission,
            result.EcosystemResult?.Mode.ToString(),
            result.EcosystemResult?.Message));
    }

    [HttpPost("feedback/{id:guid}/attachments")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubFeedbackResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UploadAttachments(
        Guid id,
        [FromForm] List<IFormFile>? files,
        CancellationToken cancellationToken)
    {
        IUser? user = CurrentUser();
        if (!HubAccessEvaluator.CanViewHub(user))
        {
            return Unauthorized();
        }

        if (!HubAccessEvaluator.CanSubmitFeedback(user))
        {
            return Forbid();
        }

        UmbfyFeedbackSubmission? existing = await _feedbackService.GetByIdAsync(id, cancellationToken);
        if (existing is null)
        {
            return NotFound();
        }

        string? userKey = HubAccessEvaluator.GetLocalUserKey(user);
        if (!string.Equals(existing.LocalUserKey, userKey, StringComparison.Ordinal))
        {
            return Forbid();
        }

        try
        {
            IReadOnlyList<UmbfyFeedbackAttachmentMetadata> saved = await _attachments
                .SaveAsync(id, files ?? [], cancellationToken);
            await _feedbackStore.ReplaceAttachmentsAsync(id, saved, cancellationToken);
            UmbfyFeedbackSubmission? updated = await _feedbackService.GetByIdAsync(id, cancellationToken);
            return updated is null ? NotFound() : Ok(HubFeedbackResponseModel.From(updated));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errors = new[] { ex.Message } });
        }
    }

    [HttpGet("feedback")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubFeedbackListResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ListFeedback(
        [FromQuery] int skip = 0,
        [FromQuery] int take = 50,
        [FromQuery] string? packageId = null,
        [FromQuery] UmbfyFeedbackType? type = null,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (!HubAccessEvaluator.CanViewHub(user))
        {
            return Unauthorized();
        }

        if (!HubAccessEvaluator.CanViewSubmissions(user))
        {
            return Forbid();
        }

        take = Math.Clamp(take, 1, 100);
        skip = Math.Max(0, skip);

        string? userKey = HubAccessEvaluator.GetLocalUserKey(user);
        IReadOnlyList<UmbfyFeedbackSubmission> items = await _feedbackService.ListAsync(
            skip,
            take,
            packageId,
            type,
            userKey,
            cancellationToken);

        // Total for the same filter (bounded second read for V1).
        IReadOnlyList<UmbfyFeedbackSubmission> all = await _feedbackService.ListAsync(
            0,
            10_000,
            packageId,
            type,
            userKey,
            cancellationToken);

        return Ok(new HubFeedbackListResponseModel
        {
            Items = items.Select(item => HubFeedbackResponseModel.From(item)).ToArray(),
            Total = all.Count,
            Skip = skip,
            Take = take,
        });
    }

    [HttpGet("feedback/{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubFeedbackResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetFeedback(Guid id, CancellationToken cancellationToken)
    {
        IUser? user = CurrentUser();
        if (!HubAccessEvaluator.CanViewHub(user))
        {
            return Unauthorized();
        }

        if (!HubAccessEvaluator.CanViewSubmissions(user))
        {
            return Forbid();
        }

        UmbfyFeedbackSubmission? submission = await _feedbackService.GetByIdAsync(id, cancellationToken);
        if (submission is null)
        {
            return NotFound();
        }

        string? userKey = HubAccessEvaluator.GetLocalUserKey(user);
        if (!string.Equals(submission.LocalUserKey, userKey, StringComparison.Ordinal))
        {
            return Forbid();
        }

        return Ok(HubFeedbackResponseModel.From(submission));
    }

    [HttpGet("ratings/{packageId}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubRatingResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRating(string packageId, CancellationToken cancellationToken)
    {
        IUser? user = CurrentUser();
        if (!HubAccessEvaluator.CanViewHub(user))
        {
            return Unauthorized();
        }

        if (!HubAccessEvaluator.CanSubmitFeedback(user))
        {
            return Forbid();
        }

        if (!UmbfyPackageId.IsValid(packageId) || _registry.GetById(packageId) is null)
        {
            return NotFound();
        }

        string userKey = HubAccessEvaluator.GetLocalUserKey(user)!;
        UmbfyPackageRating? rating = await _ratingService.GetAsync(packageId, userKey, cancellationToken);
        if (rating is null)
        {
            return Ok(new HubRatingResponseModel
            {
                PackageId = packageId,
                NotRated = true,
            });
        }

        return Ok(new HubRatingResponseModel
        {
            PackageId = rating.PackageId,
            NotRated = false,
            Stars = rating.Stars,
            Comment = rating.Comment,
            UpdatedUtc = rating.UpdatedUtc,
        });
    }

    [HttpPut("ratings/{packageId}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubRatingResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SaveRating(
        string packageId,
        [FromBody] HubRatingSaveRequestModel request,
        CancellationToken cancellationToken)
    {
        IUser? user = CurrentUser();
        if (!HubAccessEvaluator.CanViewHub(user))
        {
            return Unauthorized();
        }

        if (!HubAccessEvaluator.CanSubmitFeedback(user))
        {
            return Forbid();
        }

        if (!UmbfyPackageId.IsValid(packageId) || _registry.GetById(packageId) is null)
        {
            return NotFound();
        }

        UmbfyRatingUpsertResult result = await _ratingService.UpsertAsync(
            packageId,
            HubAccessEvaluator.GetLocalUserKey(user)!,
            request.Stars,
            request.Comment,
            cancellationToken);

        if (!result.IsValid || result.Rating is null)
        {
            return BadRequest(new { errors = result.Errors });
        }

        return Ok(new HubRatingResponseModel
        {
            PackageId = result.Rating.PackageId,
            NotRated = false,
            Stars = result.Rating.Stars,
            Comment = result.Rating.Comment,
            UpdatedUtc = result.Rating.UpdatedUtc,
            SubmissionMode = result.EcosystemResult?.Mode.ToString(),
            SubmissionMessage = result.EcosystemResult?.Message,
        });
    }

    [HttpGet("diagnostics")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubDiagnosticsListResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetDiagnostics(CancellationToken cancellationToken)
    {
        IUser? user = CurrentUser();
        if (!HubAccessEvaluator.CanViewHub(user))
        {
            return Unauthorized();
        }

        if (!HubAccessEvaluator.CanIncludeDiagnostics(user))
        {
            return Forbid();
        }

        IReadOnlyList<UmbfyDiagnosticsSnapshot> snapshots = await _diagnostics.GetAllAsync(cancellationToken);
        return Ok(new HubDiagnosticsListResponseModel
        {
            Items = snapshots.Select(MapSnapshot).ToArray(),
        });
    }

    [HttpGet("diagnostics/{packageId}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubDiagnosticsSnapshotResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPackageDiagnostics(string packageId, CancellationToken cancellationToken)
    {
        IUser? user = CurrentUser();
        if (!HubAccessEvaluator.CanViewHub(user))
        {
            return Unauthorized();
        }

        if (!HubAccessEvaluator.CanIncludeDiagnostics(user))
        {
            return Forbid();
        }

        if (!UmbfyPackageId.IsValid(packageId))
        {
            return NotFound();
        }

        UmbfyDiagnosticsSnapshot? snapshot = await _diagnostics.GetForPackageAsync(packageId, cancellationToken);
        if (snapshot is null)
        {
            return NotFound();
        }

        return Ok(MapSnapshot(snapshot));
    }

    private IUser? CurrentUser() =>
        _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;

    private static HubDiagnosticsSnapshotResponseModel MapSnapshot(UmbfyDiagnosticsSnapshot snapshot) =>
        new()
        {
            PackageId = snapshot.PackageId,
            PackageName = snapshot.PackageName,
            GeneratedUtc = snapshot.GeneratedUtc,
            Disclaimer = snapshot.Disclaimer,
            Entries = snapshot.Entries.Select(entry => new HubDiagnosticsEntryResponseModel
            {
                Key = entry.Key,
                Label = entry.Label,
                Value = entry.Value,
            }).ToArray(),
        };
}
