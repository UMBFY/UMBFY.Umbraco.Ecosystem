using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Licensing;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;
using IHostingEnvironment = Umbraco.Cms.Core.Hosting.IHostingEnvironment;

namespace UMBFY.Umbraco.ContentStudio.Licensing;

/// <summary>
/// The plan of this website, as the UMBFY Hub reads it from the portal. A local test site needs no plan. Asked when work is
/// requested; work that was accepted is finished, and results can always be reviewed, applied and undone.
/// </summary>
public interface IContentStudioPlan
{
    Task<ContentStudioPlanView> GetAsync(CancellationToken cancellationToken = default);

    Task<bool> HasAsync(string feature, CancellationToken cancellationToken = default);

    /// <exception cref="ContentStudioPlanException">There is no usable plan, or it does not include the feature.</exception>
    Task EnsureAsync(string feature, CancellationToken cancellationToken = default);

    /// <summary>Says before anything runs that there are not enough pages left. Holds nothing.</summary>
    Task EnsurePagesLeftAsync(IReadOnlyCollection<string> references, CancellationToken cancellationToken = default);

    /// <summary>Holds one page for the job. A page that was already counted costs nothing again.</summary>
    Task ReservePageAsync(string reference, Guid jobId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Refuses when more AI connections are switched on than the plan includes. While one is being added it is counted
    /// already; otherwise a job wants to use one.
    /// </summary>
    Task EnsureConnectionsAsync(int switchedOn, bool adding, CancellationToken cancellationToken = default);
}

public sealed class ContentStudioPlan : IContentStudioPlan
{
    /// <summary>One request can ask for many pages. The reservation itself is always counted by the portal.</summary>
    private static readonly TimeSpan CountsAreFresh = TimeSpan.FromSeconds(5);

    /// <summary>The Hub remembers a licence for some minutes. A site that was just connected or upgraded should not wait for that.</summary>
    private static readonly TimeSpan AskAgainAfter = TimeSpan.FromSeconds(15);

    private readonly IServiceProvider _services;
    private readonly IHttpContextAccessor _http;
    private readonly IHostingEnvironment _hosting;
    private readonly IPlanUseStore _uses;
    private readonly TimeProvider _time;
    private volatile Counted? _counts;
    private long _askedAgainTicks;

    public ContentStudioPlan(
        IServiceProvider services, IHttpContextAccessor http, IHostingEnvironment hosting, IPlanUseStore uses, TimeProvider time)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _hosting = hosting ?? throw new ArgumentNullException(nameof(hosting));
        _uses = uses ?? throw new ArgumentNullException(nameof(uses));
        _time = time ?? throw new ArgumentNullException(nameof(time));
    }

    public static string NewPage(Guid planProposalId) => $"page:{planProposalId:N}";

    public static string TranslatedPage(Guid contentKey, string culture) => $"translation:{contentKey:N}:{culture.ToLowerInvariant()}";

    public async Task<ContentStudioPlanView> GetAsync(CancellationToken cancellationToken = default)
    {
        string[] all = [.. ContentStudioFeatures.All.Select(f => f.Key)];
        if (IsDevelopment())
            return new ContentStudioPlanView { State = ContentStudioPlanStates.Development, Features = all };

        UmbfyLicenseInfo licence = await LicenceAsync(l => l.IsUsable && all.All(f => Includes(l, f)), cancellationToken).ConfigureAwait(false);
        if (!licence.IsUsable)
        {
            return new ContentStudioPlanView
            {
                State = ContentStudioPlanStates.None,
                PlanName = licence.PlanName,
                Message = NoPlan(licence),
                Features = [],
                ManageUrl = Https(licence.ManageSubscriptionUrl),
            };
        }

        UmbfyPackageAllowances? counts = await CountsAsync(cancellationToken).ConfigureAwait(false);
        UmbfyAllowance? pages = counts?.Find(ContentStudioLimits.Pages);
        return new ContentStudioPlanView
        {
            State = ContentStudioPlanStates.Active,
            PlanName = licence.PlanName,
            Features = [.. all.Where(f => Includes(licence, f))],
            Pages = pages is null ? null : new ContentStudioPageAllowance(pages.Limit, pages.Used, pages.Remaining),
            PagesUnknown = counts is null && (licence.Limits is null || Limit(licence, ContentStudioLimits.Pages) is not null),
            Connections = Limit(licence, ContentStudioLimits.Connections),
            ManageUrl = Https(licence.ManageSubscriptionUrl),
        };
    }

    public async Task<bool> HasAsync(string feature, CancellationToken cancellationToken = default) =>
        IsDevelopment() || await LicenceAsync(l => l.IsUsable && Includes(l, feature), cancellationToken).ConfigureAwait(false) is { IsUsable: true } licence
        && Includes(licence, feature);

    public async Task EnsureAsync(string feature, CancellationToken cancellationToken = default)
    {
        if (IsDevelopment())
            return;
        UmbfyLicenseInfo licence = await LicenceAsync(l => l.IsUsable && Includes(l, feature), cancellationToken).ConfigureAwait(false);
        if (!licence.IsUsable)
            throw new ContentStudioPlanException(NoPlan(licence));
        if (!Includes(licence, feature))
            throw new ContentStudioPlanException($"“{ContentStudioFeatures.Get(feature).Name}” is not part of {Plan(licence.PlanName)}. Upgrade to use it.");
    }

    public async Task EnsurePagesLeftAsync(IReadOnlyCollection<string> references, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(references);
        if (IsDevelopment())
            return;
        IReadOnlyList<PlanUseDto> known = await _uses.GetAsync(references, cancellationToken).ConfigureAwait(false);
        int needed = references.Except(known.Where(u => u.State is PlanUseStates.Used or PlanUseStates.Held).Select(u => u.Reference)).Count();
        if (needed == 0)
            return;
        UmbfyPackageAllowances counts = await CountsAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new ContentStudioPlanException(CannotCount);
        if (counts.Find(ContentStudioLimits.Pages) is { } pages && pages.Remaining < needed)
            throw new ContentStudioPlanException(TooMany(counts.PlanName, pages.Limit, pages.Remaining, needed));
    }

    public async Task ReservePageAsync(string reference, Guid jobId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(reference);
        if (IsDevelopment()
            || (await _uses.GetAsync([reference], cancellationToken).ConfigureAwait(false)).Any(u => u.State == PlanUseStates.Used))
        {
            return;
        }

        IUmbfyAllowanceClient? portal = _services.GetService<IUmbfyAllowanceClient>();
        UmbfyAllowanceReservation answer = portal is null
            ? UmbfyAllowanceReservation.Unavailable
            : await portal.ReserveAsync(ContentStudioConstants.PackageId, ContentStudioLimits.Pages, [reference], cancellationToken).ConfigureAwait(false);
        _counts = null;
        switch (answer.Outcome)
        {
            case UmbfyAllowanceOutcome.Allowed when answer.Limit is null:
                return;
            case UmbfyAllowanceOutcome.Allowed:
                await _uses.SaveAsync(
                        new PlanUseDto
                        {
                            Reference = reference,
                            JobId = jobId,
                            State = PlanUseStates.Held,
                            Settled = true,
                            UpdatedUtc = _time.GetUtcNow().UtcDateTime,
                        },
                        cancellationToken)
                    .ConfigureAwait(false);
                return;
            case UmbfyAllowanceOutcome.LimitReached:
                throw new ContentStudioPlanException(TooMany(answer.PlanName, answer.Limit ?? 0, answer.Remaining ?? 0, 1));
            case UmbfyAllowanceOutcome.NotLicensed:
                throw new ContentStudioPlanException(ChoosePlan);
            default:
                throw new ContentStudioPlanException(CannotCount);
        }
    }

    public async Task EnsureConnectionsAsync(int switchedOn, bool adding, CancellationToken cancellationToken = default)
    {
        if (IsDevelopment())
            return;
        UmbfyLicenseInfo licence = await LicenceAsync(Fits, cancellationToken).ConfigureAwait(false);
        if (Fits(licence))
            return;
        int limit = Limit(licence, ContentStudioLimits.Connections) ?? 0;
        string included = $"{Plan(licence.PlanName, start: true)} includes {limit} AI connection{(limit == 1 ? string.Empty : "s")}";
        throw new ContentStudioPlanException(adding
            ? $"{included}. Switch off or remove another one first, or upgrade."
            : $"{included} and {switchedOn} are switched on. An administrator can switch some off under AI connectors, or upgrade.");

        bool Fits(UmbfyLicenseInfo l) => !l.IsUsable || !(switchedOn > Limit(l, ContentStudioLimits.Connections));
    }

    /// <summary>
    /// The address in the browser, or of the website when nobody asked. Work without any known address is not "development":
    /// that would make every background task on a live site free.
    /// </summary>
    private bool IsDevelopment() =>
        UmbfyLicenseHosts.IsDevelopment(_http.HttpContext?.Request.Host.Host ?? _hosting.ApplicationMainUrl?.Host);

    /// <summary>Reads the licence, and asks the portal once more before the answer is "no".</summary>
    private async Task<UmbfyLicenseInfo> LicenceAsync(Func<UmbfyLicenseInfo, bool> enough, CancellationToken cancellationToken)
    {
        UmbfyLicenseInfo licence = await KnownLicenceAsync(cancellationToken).ConfigureAwait(false);
        if (enough(licence) || _services.GetService<IUmbfyLicenseContext>() is not IUmbfyLicenseRefresher portal)
            return licence;
        long now = _time.GetUtcNow().UtcTicks;
        long last = Interlocked.Read(ref _askedAgainTicks);
        if (now - last < AskAgainAfter.Ticks || Interlocked.CompareExchange(ref _askedAgainTicks, now, last) != last)
            return licence;
        await portal.RefreshAsync(cancellationToken).ConfigureAwait(false);
        return await KnownLicenceAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The Hub is installed with this package, but a site can leave it out of its composers.</summary>
    private Task<UmbfyLicenseInfo> KnownLicenceAsync(CancellationToken cancellationToken) =>
        _services.GetService<IUmbfyLicenseContext>()?.GetAsync(ContentStudioConstants.PackageId, cancellationToken)
        ?? Task.FromResult(UmbfyLicenseInfo.Unlicensed(ContentStudioConstants.PackageId));

    private async Task<UmbfyPackageAllowances?> CountsAsync(CancellationToken cancellationToken)
    {
        if (_counts is { } known && known.Until > _time.GetUtcNow())
            return known.Counts;
        UmbfyPackageAllowances? counts = _services.GetService<IUmbfyAllowanceClient>() is { } portal
            ? await portal.GetAllowancesAsync(ContentStudioConstants.PackageId, cancellationToken).ConfigureAwait(false)
            : null;
        _counts = counts is null ? null : new Counted(_time.GetUtcNow() + CountsAreFresh, counts);
        return counts;
    }

    /// <summary>Null capabilities mean the whole package.</summary>
    private static bool Includes(UmbfyLicenseInfo licence, string feature) =>
        licence.Capabilities is null
        || ContentStudioFeatures.Get(feature).Core
        || licence.Capabilities.Contains(feature, StringComparer.OrdinalIgnoreCase);

    private static int? Limit(UmbfyLicenseInfo licence, string key) =>
        licence.Limits?.Where(l => string.Equals(l.Key, key, StringComparison.OrdinalIgnoreCase)).Select(l => (int?)l.Value).FirstOrDefault();

    private const string ChoosePlan =
        "This website has no plan for Content Studio yet. An administrator can connect it in the UMBFY Hub and choose the free plan or a paid one.";

    private const string CannotCount =
        "New and translated pages are counted by UMBFY, which cannot be reached now. Try again later. Improving existing pages still works.";

    private static string NoPlan(UmbfyLicenseInfo licence) => licence.State switch
    {
        UmbfyLicenseState.Expired => $"{Plan(licence.PlanName, start: true)} has ended. Renew it to start new work. Finished results can still be reviewed and applied.",
        UmbfyLicenseState.Unavailable => "The plan of this website cannot be checked, because UMBFY cannot be reached now. Try again later.",
        _ => ChoosePlan,
    };

    private static string TooMany(string? plan, int limit, int left, int needed) => left <= 0
        ? $"All {limit} new or translated pages of {Plan(plan)} are used. Improving existing pages still works. Upgrade to create or translate more."
        : $"This needs {needed} pages, and {Plan(plan)} has {left} of {limit} left. Choose fewer, or upgrade.";

    private static string Plan(string? name, bool start = false) =>
        (start ? "Your " : "your ") + (string.IsNullOrWhiteSpace(name) ? "plan" : name.EndsWith("plan", StringComparison.OrdinalIgnoreCase) ? name : $"{name} plan");

    private sealed record Counted(DateTimeOffset Until, UmbfyPackageAllowances Counts);

    private static string? Https(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) && uri.Scheme == Uri.UriSchemeHttps ? uri.AbsoluteUri : null;
}
