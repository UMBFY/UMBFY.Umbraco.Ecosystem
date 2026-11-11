using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Installations;

public class IndexModel : PageModel
{
    /// <summary>Page size of the list (the API's maximum).</summary>
    public const int PageSize = 100;

    /// <summary>Upper bound of rows a CSV export collects, so an export can never run unbounded.</summary>
    public const int MaxExportRows = 10_000;

    private readonly IAdminApiClient _api;

    public IndexModel(IAdminApiClient api) => _api = api;

    [BindProperty(SupportsGet = true)]
    public string? Query { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Health { get; set; }

    [BindProperty(SupportsGet = true, Name = "environment")]
    public string? EnvironmentFilter { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? License { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? PackageId { get; set; }

    [BindProperty(SupportsGet = true, Name = "page")]
    public int PageNumber { get; set; } = 1;

    public AdminPagedResultDto<AdminInstallationSummaryDto>? PageData { get; private set; }

    public string? ErrorMessage { get; private set; }

    public static IReadOnlyList<(string Value, string Label)> LicenseOptions { get; } =
    [
        ("", "Any licence"),
        ("Licensed", "Licensed"),
        ("Trial", "Trial"),
        ("Grace", "Grace period"),
        ("Expired", "Expired"),
        ("None", "No licence"),
        ("Unlicensed", "No usable licence (none or expired)"),
    ];

    public static IReadOnlyList<string> HealthOptions { get; } = ["", "Healthy", "Stale", "Offline"];

    public static IReadOnlyList<string> EnvironmentOptions { get; } = ["", "Production", "Staging", "Development", "Unknown"];

    public int TotalPages => PageData is null || PageData.Total == 0 ? 1 : (int)Math.Ceiling(PageData.Total / (double)PageSize);

    private AdminInstallationListQuery Filter => new()
    {
        Health = Health,
        Environment = EnvironmentFilter,
        Query = Query,
        License = License,
        PackageId = PackageId,
    };

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        PageNumber = Math.Max(1, PageNumber);
        try
        {
            PageData = await _api
                .ListInstallationsAsync(Filter, (PageNumber - 1) * PageSize, PageSize, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    /// <summary>CSV of every installation matching the current filters (up to <see cref="MaxExportRows"/>).</summary>
    public async Task<IActionResult> OnGetExportAsync(CancellationToken cancellationToken)
    {
        List<AdminInstallationSummaryDto> rows = [];
        try
        {
            int skip = 0;
            while (rows.Count < MaxExportRows)
            {
                AdminPagedResultDto<AdminInstallationSummaryDto>? page = await _api
                    .ListInstallationsAsync(Filter, skip, PageSize, cancellationToken)
                    .ConfigureAwait(false);
                if (page is null || page.Items.Count == 0)
                {
                    break;
                }

                rows.AddRange(page.Items);
                skip += page.Items.Count;
                if (skip >= page.Total)
                {
                    break;
                }
            }
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
            return Page();
        }

        byte[] bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(BuildCsv(rows))).ToArray();
        string name = $"umbfy-installations-{DateTimeOffset.UtcNow:yyyyMMdd-HHmm}.csv";
        return File(bytes, "text/csv; charset=utf-8", name);
    }

    /// <summary>The CSV text: one row per installation, packages as <c>id@version</c> separated by spaces.</summary>
    public static string BuildCsv(IEnumerable<AdminInstallationSummaryDto> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        StringBuilder csv = new();
        csv.AppendLine("Installation,Domain,Organization,Environment,Health,Licence,Licensed packages,Packages,Umbraco,Hub,Last seen (UTC),Id");
        foreach (AdminInstallationSummaryDto r in rows)
        {
            string[] cells =
            [
                r.DisplayName ?? "",
                r.Domain ?? "",
                r.OrganizationName ?? "",
                r.Environment,
                r.Health,
                r.LicenseState,
                string.Join(' ', r.LicensedPackageIds),
                string.Join(' ', r.Packages.Select(p => $"{p.PackageId}@{p.Version}")),
                r.UmbracoVersion ?? "",
                r.HubVersion ?? "",
                r.LastSeenUtc?.UtcDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? "",
                r.Id.ToString("D"),
            ];
            csv.AppendLine(string.Join(',', cells.Select(Cell)));
        }

        return csv.ToString();
    }

    /// <summary>Quotes a cell and neutralises spreadsheet formulas (CSV injection).</summary>
    internal static string Cell(string value)
    {
        string v = value ?? string.Empty;
        if (v.Length > 0 && "=+-@\t\r".Contains(v[0], StringComparison.Ordinal))
        {
            v = "'" + v;
        }

        return "\"" + v.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    /// <summary>Query string for another page or the export, keeping the filters.</summary>
    public Dictionary<string, string> RouteValues(int? page = null)
    {
        Dictionary<string, string> values = new(StringComparer.Ordinal);
        void Add(string key, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                values[key] = value;
            }
        }

        Add("query", Query);
        Add("health", Health);
        Add("environment", EnvironmentFilter);
        Add("license", License);
        Add("packageId", PackageId);
        if (page is { } p)
        {
            values["page"] = p.ToString(CultureInfo.InvariantCulture);
        }

        return values;
    }
}
