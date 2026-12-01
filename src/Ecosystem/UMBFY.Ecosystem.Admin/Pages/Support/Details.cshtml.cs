using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Support;

public class DetailsModel : PageModel
{
    private readonly IAdminApiClient _api;

    public DetailsModel(IAdminApiClient api) => _api = api;

    [BindProperty(SupportsGet = true)]
    public Guid Id { get; set; }

    public AdminSupportDetailDto? Detail { get; private set; }

    /// <summary>Operators a ticket can be handed to. Empty if the list could not be read.</summary>
    public IReadOnlyList<AdminOperatorSummaryDto> AssignableOperators { get; private set; } = [];

    /// <summary>
    /// The statuses a ticket can hold, each with what it means.
    /// </summary>
    /// <remarks>
    /// These are the values of <c>SupportSubmissionStatus</c>. They are spelled out here because a
    /// status is only useful if the person setting it knows what it tells everyone else; the field
    /// used to be a free-text box, which accepted anything and explained nothing.
    /// </remarks>
    public IReadOnlyList<(string Value, string Label, string Hint)> StatusChoices { get; } =
    [
        ("Received", "Received", "Arrived and not yet looked at."),
        ("Triaged", "Triaged", "Read and understood; not being worked on yet."),
        ("InProgress", "In progress", "Someone is working on it now."),
        ("Resolved", "Resolved", "Fixed or answered; the customer has what they needed."),
        ("Rejected", "Rejected", "Not something we will act on. Say why in a reply first."),
        ("Closed", "Closed", "Finished and filed, whatever the outcome."),
    ];

    /// <summary>What the current status means, shown under the picker.</summary>
    public string HintFor(string? status) =>
        StatusChoices.FirstOrDefault(x => string.Equals(x.Value, status, StringComparison.OrdinalIgnoreCase))
            .Hint ?? "Pick the state that matches where this ticket actually is.";

    public string? ErrorMessage { get; private set; }

    public string? Message { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        await LoadAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IActionResult> OnPostStatusAsync(string status, CancellationToken cancellationToken)
    {
        try
        {
            await _api.SetSupportStatusAsync(Id, status, cancellationToken).ConfigureAwait(false);
            Message = "Status updated.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostAssignAsync(Guid operatorId, CancellationToken cancellationToken)
    {
        try
        {
            await _api.AssignSupportAsync(Id, operatorId, cancellationToken).ConfigureAwait(false);
            Message = "Assigned.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostNoteAsync(string body, CancellationToken cancellationToken)
    {
        try
        {
            await _api.AddNoteAsync("SupportSubmission", Id.ToString("D"), body, cancellationToken).ConfigureAwait(false);
            Message = "Note added.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostPublicReplyAsync(string body, CancellationToken cancellationToken)
    {
        try
        {
            await _api.AddSupportPublicReplyAsync(Id, body, cancellationToken).ConfigureAwait(false);
            Message = "Public reply sent.";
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
            Detail = await _api.GetSupportAsync(Id, cancellationToken).ConfigureAwait(false);
            if (Detail is null && ErrorMessage is null)
            {
                ErrorMessage = "Support submission not found.";
            }

            // Only active accounts take new work; a disabled one can still be named on tickets it
            // already holds, which is why the filter is here and not in the query.
            AssignableOperators =
            [
                .. (await _api.ListOperatorsAsync(cancellationToken).ConfigureAwait(false))
                    .Where(x => x.Assignable),
            ];
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }
    }
}
