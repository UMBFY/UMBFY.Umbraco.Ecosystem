using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Feedback;

public class IndexModel : PageModel
{
    private readonly IAdminApiClient _api;

    public IndexModel(IAdminApiClient api) => _api = api;

    public AdminPagedResultDto<AdminFeedbackSummaryDto>? Feedback { get; private set; }

    public IReadOnlyList<AdminRatingSummaryDto> Ratings { get; private set; } = [];

    public string? ErrorMessage { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        try
        {
            Feedback = await _api.ListFeedbackAsync(0, 50, cancellationToken).ConfigureAwait(false);
            Ratings = await _api.ListRatingsAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }
    }
}
