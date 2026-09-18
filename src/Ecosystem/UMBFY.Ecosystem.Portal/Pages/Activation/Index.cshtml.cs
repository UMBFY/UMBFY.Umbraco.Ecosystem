using System.ComponentModel.DataAnnotations;
using System.Net;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Activation;

public class IndexModel : PortalPageModel
{
    private readonly IInstallationClient _installations;

    public IndexModel(
        PortalSession session,
        IOrganizationClient organizations,
        IInstallationClient installations)
        : base(session, organizations) =>
        _installations = installations;

    [BindProperty(SupportsGet = true)]
    public string Code { get; set; } = string.Empty;

    public PortalActivationPendingDto? Activation { get; private set; }

    public bool Confirmed { get; private set; }

    public Guid? ConfirmedInstallationId { get; private set; }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(Code))
        {
            ErrorMessage = "Activation code is missing.";
            return Page();
        }

        IActionResult? redirect = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (redirect is not null)
        {
            return redirect;
        }

        if (HasError)
        {
            return Page();
        }

        Input.OrganizationId = OrganizationId;
        await LoadActivationAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(Code))
        {
            ErrorMessage = "Activation code is missing.";
            return Page();
        }

        IActionResult? redirect = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (redirect is not null)
        {
            return redirect;
        }

        if (HasError)
        {
            return Page();
        }

        if (!ModelState.IsValid || Input.OrganizationId == Guid.Empty)
        {
            ErrorMessage = "Select an organization to connect this installation.";
            await LoadActivationAsync(cancellationToken).ConfigureAwait(false);
            return Page();
        }

        if (!AvailableOrganizations.Any(o => o.Id == Input.OrganizationId))
        {
            ErrorMessage = "You are not a member of the selected organization.";
            await LoadActivationAsync(cancellationToken).ConfigureAwait(false);
            return Page();
        }

        try
        {
            PortalActivationConfirmResultDto? result = await _installations
                .ConfirmActivationAsync(
                    Code,
                    Input.OrganizationId,
                    Input.DisplayName,
                    Input.Domain,
                    cancellationToken)
                .ConfigureAwait(false);

            if (result is null)
            {
                ErrorMessage = "Unable to confirm activation.";
                await LoadActivationAsync(cancellationToken).ConfigureAwait(false);
                return Page();
            }

            Session.SetActiveOrganization(result.OrganizationId);
            Confirmed = true;
            ConfirmedInstallationId = result.InstallationId;
            OrganizationId = result.OrganizationId;
            return Page();
        }
        catch (PortalApiException ex)
        {
            IActionResult? handled = HandleApiException(ex);
            if (handled is not null)
            {
                return handled;
            }

            await LoadActivationAsync(cancellationToken).ConfigureAwait(false);
            return Page();
        }
    }

    private async Task LoadActivationAsync(CancellationToken cancellationToken)
    {
        try
        {
            Activation = await _installations.GetActivationAsync(Code, cancellationToken).ConfigureAwait(false);
            if (Activation is null)
            {
                ErrorMessage = "This activation link is invalid or has expired. Start connection again from the UMBFY Hub.";
                return;
            }

            if (string.IsNullOrWhiteSpace(Input.DisplayName))
            {
                Input.DisplayName = Activation.DisplayName;
            }

            if (string.IsNullOrWhiteSpace(Input.Domain))
            {
                Input.Domain = Activation.Domain;
            }
        }
        catch (PortalApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            ErrorMessage = "This activation link is invalid or has expired. Start connection again from the UMBFY Hub.";
        }
        catch (PortalApiException ex)
        {
            HandleApiException(ex);
        }
    }

    public sealed class InputModel
    {
        [Required]
        public Guid OrganizationId { get; set; }

        [StringLength(200)]
        public string? DisplayName { get; set; }

        [StringLength(253)]
        public string? Domain { get; set; }
    }
}
