using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Releases;

public class IndexModel : PageModel
{
    private readonly IAdminApiClient _api;

    public IndexModel(IAdminApiClient api) => _api = api;

    [BindProperty(SupportsGet = true)]
    public string? PackageId { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Status { get; set; }

    [BindProperty]
    public DraftInput Draft { get; set; } = new();

    public AdminPagedResultDto<AdminReleaseSummaryDto>? PageData { get; private set; }

    public string? ErrorMessage { get; private set; }

    public string? Message { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        await LoadAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IActionResult> OnPostUpsertAsync(CancellationToken cancellationToken)
    {
        try
        {
            var request = new PublishPackageReleaseRequest
            {
                PackageId = Draft.PackageId,
                Version = Draft.Version,
                Channel = string.IsNullOrWhiteSpace(Draft.Channel) ? "Stable" : Draft.Channel,
                SupportedUmbracoRange = string.IsNullOrWhiteSpace(Draft.SupportedUmbracoRange)
                    ? "[17.0.0,19.0.0)"
                    : Draft.SupportedUmbracoRange,
                Summary = Draft.Summary,
                PublishImmediately = false,
            };
            AdminReleaseSummaryDto? created = await _api.UpsertReleaseAsync(request, cancellationToken).ConfigureAwait(false);
            Message = created is null ? "Draft saved." : $"Draft saved for {created.PackageId} {created.Version}.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostPublishAsync(Guid releaseId, CancellationToken cancellationToken)
    {
        try
        {
            await _api.PublishReleaseAsync(releaseId, cancellationToken).ConfigureAwait(false);
            Message = "Release published.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        try
        {
            PageData = await _api.ListReleasesAsync(PackageId, Status, 0, 50, cancellationToken).ConfigureAwait(false);
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    public sealed class DraftInput
    {
        public string PackageId { get; set; } = string.Empty;

        public string Version { get; set; } = string.Empty;

        public string Channel { get; set; } = "Stable";

        public string SupportedUmbracoRange { get; set; } = "[17.0.0,19.0.0)";

        public string? Summary { get; set; }
    }
}
