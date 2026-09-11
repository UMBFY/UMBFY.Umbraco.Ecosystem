using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Support;

public class NewModel : PortalPageModel
{
    private readonly ISupportClient _support;
    private readonly IInstallationClient _installations;
    private readonly IPackageClient _packages;

    public NewModel(
        PortalSession session,
        IOrganizationClient organizations,
        ISupportClient support,
        IInstallationClient installations,
        IPackageClient packages)
        : base(session, organizations)
    {
        _support = support;
        _installations = installations;
        _packages = packages;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public IReadOnlyList<PortalInstallationDto> Installations { get; private set; } = [];
    public IReadOnlyList<PortalPackageDto> Packages { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(string? type, string? packageId, CancellationToken cancellationToken)
    {
        IActionResult? redirect = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (redirect is not null) return redirect;
        if (HasError) return Page();
        Input.Type = string.IsNullOrWhiteSpace(type) ? "Bug" : type;
        Input.PackageId = packageId;
        await LoadLookupsAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        IActionResult? redirect = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (redirect is not null) return redirect;
        await LoadLookupsAsync(cancellationToken).ConfigureAwait(false);
        if (!ModelState.IsValid) return Page();

        try
        {
            PortalSupportDto? created = await _support.CreateAsync(
                OrganizationId,
                new CreateSupportRequest
                {
                    Title = Input.Title,
                    Description = Input.Description,
                    Type = Input.Type,
                    Severity = string.IsNullOrWhiteSpace(Input.Severity) ? null : Input.Severity,
                    PackageId = string.IsNullOrWhiteSpace(Input.PackageId) ? null : Input.PackageId,
                    InstallationId = Input.InstallationId,
                },
                cancellationToken).ConfigureAwait(false);

            if (created is null)
            {
                ErrorMessage = "The support request could not be created.";
                return Page();
            }

            return RedirectToPage("/Support/Details", new { id = created.Id });
        }
        catch (PortalApiException ex)
        {
            IActionResult? handled = HandleApiException(ex);
            if (handled is not null) return handled;
            return Page();
        }
    }

    private async Task LoadLookupsAsync(CancellationToken cancellationToken)
    {
        try
        {
            Installations = await _installations.ListAsync(OrganizationId, cancellationToken).ConfigureAwait(false);
            Packages = await _packages.ListAsync(OrganizationId, cancellationToken).ConfigureAwait(false);
        }
        catch (PortalApiException)
        {
            Installations = [];
            Packages = [];
        }
    }

    public sealed class InputModel
    {
        [Required, StringLength(200)]
        public string Title { get; set; } = string.Empty;

        [Required, StringLength(8000)]
        public string Description { get; set; } = string.Empty;

        [Required]
        public string Type { get; set; } = "Bug";

        public string? Severity { get; set; }
        public string? PackageId { get; set; }
        public Guid? InstallationId { get; set; }
    }
}
