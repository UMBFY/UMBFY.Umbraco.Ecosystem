using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.ContentStudio.Licensing;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Licensing;
using IHostingEnvironment = Umbraco.Cms.Core.Hosting.IHostingEnvironment;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

/// <summary>A website with a licence, and the portal that counts for it with the same rules as the real one.</summary>
internal sealed class PlanTestSite : IUmbfyLicenseContext, IUmbfyLicenseRefresher, IUmbfyAllowanceClient
{
    private readonly Dictionary<string, bool> _pages = new(StringComparer.Ordinal);

    public PlanTestSite(string? host = "www.example.com")
    {
        Http = new HttpContextAccessor { HttpContext = host is null ? null : new DefaultHttpContext { Request = { Host = new HostString(host) } } };
        Services = new ServiceCollection().AddSingleton<IUmbfyLicenseContext>(this).AddSingleton<IUmbfyAllowanceClient>(this).BuildServiceProvider();
        Plan = new ContentStudioPlan(Services, Http, Hosting, Uses, Time);
    }

    public IServiceProvider Services { get; }
    public HttpContextAccessor Http { get; }
    public FakeHosting Hosting { get; } = new();
    public InMemoryPlanUseStore Uses { get; } = new();
    public MovingTime Time { get; } = new();
    public ContentStudioPlan Plan { get; }

    public string? PlanName { get; set; } = "Free";
    public UmbfyLicenseState State { get; set; } = UmbfyLicenseState.Active;

    /// <summary>Null means the whole package.</summary>
    public string[]? Features { get; set; } = [ContentStudioFeatures.Pages, ContentStudioFeatures.Translation];
    public Dictionary<string, int> Limits { get; } = [];
    public bool PortalIsDown { get; set; }
    public List<string> Asked { get; } = [];
    public int Counted => _pages.Count;
    public IReadOnlyDictionary<string, bool> Confirmed => _pages;

    /// <summary>What changed in the portal, but the site does not know yet.</summary>
    public Action? NotYetKnown { get; set; }
    public int Refreshes { get; private set; }

    public Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        Refreshes++;
        NotYetKnown?.Invoke();
        return Task.CompletedTask;
    }

    public Task<UmbfyLicenseInfo> GetAsync(string packageId, CancellationToken cancellationToken = default) =>
        Task.FromResult(new UmbfyLicenseInfo
        {
            PackageId = packageId,
            State = State,
            IsUsable = State is UmbfyLicenseState.Active or UmbfyLicenseState.Trial or UmbfyLicenseState.Grace,
            PlanName = PlanName,
            Capabilities = Features,
            Limits = Limits,
        });

    public Task<UmbfyPackageAllowances?> GetAllowancesAsync(string packageId, CancellationToken cancellationToken = default)
    {
        Asked.Add("counts");
        return Task.FromResult(PortalIsDown
            ? null
            : new UmbfyPackageAllowances(
                packageId, true, PlanName, Limits.TryGetValue(ContentStudioLimits.Pages, out int limit)
                    ? [new UmbfyAllowance(ContentStudioLimits.Pages, limit, Counted, Math.Max(0, limit - Counted))]
                    : []));
    }

    public Task<UmbfyAllowanceReservation> ReserveAsync(
        string packageId, string key, IReadOnlyCollection<string> references, CancellationToken cancellationToken = default)
    {
        Asked.Add("reserve");
        if (PortalIsDown)
            return Task.FromResult(UmbfyAllowanceReservation.Unavailable);
        if (!Limits.TryGetValue(key, out int limit))
            return Task.FromResult(new UmbfyAllowanceReservation(UmbfyAllowanceOutcome.Allowed, PlanName: PlanName));
        string[] added = [.. references.Where(r => !_pages.ContainsKey(r))];
        bool allowed = Counted + added.Length <= limit;
        if (allowed)
            Array.ForEach(added, r => _pages[r] = false);
        return Task.FromResult(new UmbfyAllowanceReservation(
            allowed ? UmbfyAllowanceOutcome.Allowed : UmbfyAllowanceOutcome.LimitReached, limit, Counted, Math.Max(0, limit - Counted), PlanName));
    }

    public Task<bool> ConfirmAsync(
        string packageId, string key, IReadOnlyCollection<string> references, CancellationToken cancellationToken = default) =>
        Tell("confirm", references, r => _pages[r] = true);

    public Task<bool> ReleaseAsync(
        string packageId, string key, IReadOnlyCollection<string> references, CancellationToken cancellationToken = default) =>
        Tell("release", references, r => _pages.Remove(r));

    private Task<bool> Tell(string what, IEnumerable<string> references, Action<string> change)
    {
        Asked.Add(what);
        if (!PortalIsDown)
            foreach (string reference in references)
                change(reference);
        return Task.FromResult(!PortalIsDown);
    }

    internal sealed class MovingTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}

internal sealed class InMemoryPlanUseStore : IPlanUseStore
{
    public Dictionary<string, PlanUseDto> Rows { get; } = new(StringComparer.Ordinal);

    public Task<IReadOnlyList<PlanUseDto>> GetAsync(IReadOnlyCollection<string> references, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PlanUseDto>>([.. Rows.Values.Where(r => references.Contains(r.Reference)).Select(Copy)]);

    public Task<IReadOnlyList<PlanUseDto>> ListOpenAsync(DateTime usedSinceUtc, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PlanUseDto>>(
            [.. Rows.Values.Where(r => r.State == PlanUseStates.Held || !r.Settled || (r.State == PlanUseStates.Used && r.UpdatedUtc >= usedSinceUtc)).Select(Copy)]);

    public Task SaveAsync(PlanUseDto use, CancellationToken cancellationToken = default)
    {
        Rows[use.Reference] = Copy(use);
        return Task.CompletedTask;
    }

    public Task<bool> TryUpdateAsync(
        PlanUseDto use, string state, bool settled, DateTime updatedUtc, CancellationToken cancellationToken = default)
    {
        if (!Rows.TryGetValue(use.Reference, out PlanUseDto? row) || row.JobId != use.JobId || row.State != use.State)
            return Task.FromResult(false);
        (row.State, row.Settled, row.UpdatedUtc) = (state, settled, updatedUtc);
        return Task.FromResult(true);
    }

    private static PlanUseDto Copy(PlanUseDto use) => new()
    {
        Reference = use.Reference, JobId = use.JobId, State = use.State, Settled = use.Settled, UpdatedUtc = use.UpdatedUtc,
    };
}

internal sealed class FakeHosting : IHostingEnvironment
{
    // Umbraco 17 declares it as never null, but it is before the first request.
    public Uri ApplicationMainUrl { get; set; } = null!;
    public string SiteName => string.Empty;
    public string ApplicationId => string.Empty;
    public string ApplicationPhysicalPath => string.Empty;
    public string LocalTempPath => string.Empty;
    public string TemporaryFileUploadPath => string.Empty;
    public string ApplicationVirtualPath => "/";
    public bool IsDebugMode => false;
    public bool IsHosted => true;

    public string MapPathWebRoot(string path) => path;

    public string MapPathContentRoot(string path) => path;

    public string ToAbsolute(string virtualPath) => virtualPath;

    public void EnsureApplicationMainUrl(Uri? currentApplicationUrl)
    {
    }
}
