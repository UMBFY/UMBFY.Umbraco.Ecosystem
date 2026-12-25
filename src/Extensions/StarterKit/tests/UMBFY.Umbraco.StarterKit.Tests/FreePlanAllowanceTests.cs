using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Licensing;
using UMBFY.Umbraco.StarterKit.Licensing;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Strings;
using Umbraco.Extensions;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// Free plans (portal plans with limits per website): <c>starter-kit.websites</c> and <c>starter-kit.pages</c> are
/// counted by the UMBFY portal only when the subscription lists them and no licence key is installed.
/// </summary>
public sealed class FreePlanAllowanceTests
{
    private static readonly IShortStringHelper Strings = new DefaultShortStringHelper(new DefaultShortStringHelperConfig());

    [Fact]
    public void A_limit_applies_only_when_the_usable_subscription_lists_it_and_no_licence_key_is_installed()
    {
        FakeLicensing licensing = new() { Hub = Hub(usable: true, (StarterKitAllowanceKeys.Websites, 1)) };
        StarterKitAllowances allowances = Allowances(licensing, client: null);

        Assert.Equal(1, allowances.Limit(StarterKitAllowanceKeys.Websites));
        Assert.Null(allowances.Limit(StarterKitAllowanceKeys.Pages));

        licensing.Hub = Hub(usable: false, (StarterKitAllowanceKeys.Websites, 1));
        Assert.Null(allowances.Limit(StarterKitAllowanceKeys.Websites)); // no usable plan: the Basics, never counted

        licensing.Hub = Hub(usable: true, (StarterKitAllowanceKeys.Websites, 1));
        licensing.Entries = [new UmbfyLicenceEntry("k1", "Backoffice", Licence(), null, false, null, null)];
        Assert.Null(allowances.Limit(StarterKitAllowanceKeys.Websites)); // a licence key's plan wins

        licensing.Entries = [];
        licensing.Hub = null;
        Assert.Null(allowances.Limit(StarterKitAllowanceKeys.Websites)); // no Hub
    }

    [Fact]
    public void Limits_are_read_from_the_hub_licence_case_insensitively_and_change_its_signature()
    {
        UmbfyHubLicence a = UmbfyHubLicence.From(Info(new Dictionary<string, int> { ["Starter-Kit.Pages"] = 10 }));
        UmbfyHubLicence b = UmbfyHubLicence.From(Info(new Dictionary<string, int> { ["starter-kit.pages"] = 20 }));
        UmbfyHubLicence none = UmbfyHubLicence.From(Info(null));

        Assert.Equal(10, a.Limit(StarterKitAllowanceKeys.Pages));
        Assert.Null(none.Limit(StarterKitAllowanceKeys.Pages));
        Assert.NotEqual(a.Signature, b.Signature);
        Assert.NotEqual(a.Signature, none.Signature);
    }

    [Fact]
    public async Task An_unlimited_plan_sends_nothing()
    {
        FakeClient client = new();
        StarterKitAllowances allowances = Allowances(new FakeLicensing { Hub = Hub(usable: true) }, client);

        StarterKitAllowanceReservation result = await allowances.ReserveAsync(StarterKitAllowanceKeys.Websites, ["a"], CancellationToken.None);
        await allowances.CompleteAsync(result, succeeded: true, CancellationToken.None);

        Assert.True(result.Allowed);
        Assert.Empty(client.Calls);
    }

    [Fact]
    public async Task A_reached_limit_refuses_with_the_plan_and_where_to_upgrade()
    {
        FakeClient client = new() { Answer = new UmbfyAllowanceReservation(UmbfyAllowanceOutcome.LimitReached, Limit: 1, Used: 1, Remaining: 0, PlanName: "Free") };
        StarterKitAllowances allowances = Allowances(
            new FakeLicensing { Hub = Hub(usable: true, (StarterKitAllowanceKeys.Websites, 1)) with { ManageSubscriptionUrl = "https://portal.example/plans" } },
            client);

        StarterKitAllowanceReservation result = await allowances.ReserveAsync(StarterKitAllowanceKeys.Websites, ["a"], CancellationToken.None);

        Assert.False(result.Allowed);
        Assert.Equal(
            "Your Free plan includes 1 new website, and this website has used it. Upgrade the plan in the UMBFY portal to create more: https://portal.example/plans",
            result.Error);
        Assert.Equal(["reserve starter-kit.websites a"], client.Calls);
    }

    [Fact]
    public async Task A_portal_that_cannot_be_reached_is_not_permission()
    {
        StarterKitAllowances withoutClient = Allowances(new FakeLicensing { Hub = Hub(usable: true, (StarterKitAllowanceKeys.Pages, 10)) }, client: null);
        StarterKitAllowances throwing = Allowances(new FakeLicensing { Hub = Hub(usable: true, (StarterKitAllowanceKeys.Pages, 10)) }, new FakeClient { Throw = true });

        StarterKitAllowanceReservation a = await withoutClient.ReserveAsync(StarterKitAllowanceKeys.Pages, ["p"], CancellationToken.None);
        StarterKitAllowanceReservation b = await throwing.ReserveAsync(StarterKitAllowanceKeys.Pages, ["p"], CancellationToken.None);

        Assert.False(a.Allowed);
        Assert.False(b.Allowed);
        Assert.Contains("could not be reached", a.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Allowed_work_is_confirmed_and_failed_work_released()
    {
        FakeClient client = new() { Answer = new UmbfyAllowanceReservation(UmbfyAllowanceOutcome.Allowed, 1, 0, 1) };
        StarterKitAllowances allowances = Allowances(new FakeLicensing { Hub = Hub(usable: true, (StarterKitAllowanceKeys.Websites, 1)) }, client);

        StarterKitAllowanceReservation ok = await allowances.ReserveAsync(StarterKitAllowanceKeys.Websites, ["a"], CancellationToken.None);
        await allowances.CompleteAsync(ok, succeeded: true, CancellationToken.None);
        StarterKitAllowanceReservation failed = await allowances.ReserveAsync(StarterKitAllowanceKeys.Websites, ["b"], CancellationToken.None);
        await allowances.CompleteAsync(failed, succeeded: false, CancellationToken.None);

        Assert.Equal(
            ["reserve starter-kit.websites a", "confirm starter-kit.websites a", "reserve starter-kit.websites b", "release starter-kit.websites b"],
            client.Calls);
    }

    [Fact]
    public void A_new_page_over_the_limit_is_not_saved_and_other_document_types_are_not_counted()
    {
        FakeClient client = new() { Answer = new UmbfyAllowanceReservation(UmbfyAllowanceOutcome.LimitReached, Limit: 10, Used: 10, Remaining: 0, PlanName: "Free") };
        StarterKitPageAllowanceHandler handler = new(Allowances(new FakeLicensing { Hub = Hub(usable: true, (StarterKitAllowanceKeys.Pages, 10)) }, client));

        ContentSavingNotification settings = new(New("umbfySiteConfig"), new EventMessages());
        handler.Handle(settings);
        Assert.False(settings.Cancel);
        Assert.Empty(client.Calls);

        IContent page = New(SiteBuilderAliases.PageDocumentType);
        EventMessages messages = new();
        ContentSavingNotification saving = new(page, messages);
        handler.Handle(saving);

        Assert.True(saving.Cancel);
        Assert.Contains("includes 10 new pages", messages.GetAll().Single().Message, StringComparison.Ordinal);
        Assert.Equal([$"reserve starter-kit.pages {page.Key:D}"], client.Calls);
    }

    [Fact]
    public void Existing_pages_and_pages_of_a_counted_website_are_not_counted()
    {
        FakeClient client = new() { Answer = new UmbfyAllowanceReservation(UmbfyAllowanceOutcome.Allowed) };
        StarterKitAllowances allowances = Allowances(new FakeLicensing { Hub = Hub(usable: true, (StarterKitAllowanceKeys.Pages, 10)) }, client);
        StarterKitPageAllowanceHandler handler = new(allowances);

        IContent existing = New(SiteBuilderAliases.ArticleDocumentType);
        existing.Id = 1234;
        handler.Handle(new ContentSavingNotification(existing, new EventMessages()));

        using (allowances.SuppressPages())
        {
            handler.Handle(new ContentSavingNotification(New(SiteBuilderAliases.PageDocumentType), new EventMessages()));
        }

        Assert.False(allowances.PagesSuppressed);
        Assert.Empty(client.Calls);
    }

    [Fact]
    public void An_allowed_new_page_is_confirmed_after_it_is_saved()
    {
        FakeClient client = new() { Answer = new UmbfyAllowanceReservation(UmbfyAllowanceOutcome.Allowed, 10, 3, 7) };
        StarterKitPageAllowanceHandler handler = new(Allowances(new FakeLicensing { Hub = Hub(usable: true, (StarterKitAllowanceKeys.Pages, 10)) }, client));
        IContent page = New(SiteBuilderAliases.PageDocumentType);

        ContentSavingNotification saving = new(page, new EventMessages());
        handler.Handle(saving);
        Assert.False(saving.Cancel);
        handler.Handle(new ContentSavedNotification(page, new EventMessages()).WithStateFrom(saving));

        SpinWait.SpinUntil(() => client.Calls.Count == 2, TimeSpan.FromSeconds(5));
        Assert.Equal([$"reserve starter-kit.pages {page.Key:D}", $"confirm starter-kit.pages {page.Key:D}"], client.Calls);
    }

    private static StarterKitAllowances Allowances(FakeLicensing licensing, FakeClient? client)
    {
        ServiceCollection services = new();
        if (client is not null)
        {
            services.AddSingleton<IUmbfyAllowanceClient>(client);
        }

        return new StarterKitAllowances(licensing, services.BuildServiceProvider(), NullLogger<StarterKitAllowances>.Instance);
    }

    private static UmbfyHubLicence Hub(bool usable, params (string Key, int Limit)[] limits) =>
        new("Free", usable ? UmbfyLicenseState.Active : UmbfyLicenseState.Suspended, usable, null, null, null, null,
            limits.ToDictionary(l => l.Key, l => l.Limit, StringComparer.OrdinalIgnoreCase));

    private static UmbfyLicenseInfo Info(IReadOnlyDictionary<string, int>? limits) => new()
    {
        PackageId = StarterKitConstants.PackageId,
        State = UmbfyLicenseState.Active,
        IsUsable = true,
        PlanName = "Free",
        Limits = limits,
    };

    private static UmbfyLicence Licence() => new(
        "k1", "Customer", "Plan", new HashSet<string>(StringComparer.OrdinalIgnoreCase), ["example.com"], [], DateTimeOffset.MinValue, DateTimeOffset.MaxValue, "test");

    private static IContent New(string alias) => new Content("New", -1, new ContentType(Strings, -1) { Alias = alias });

    private sealed class FakeLicensing : IUmbfyLicensing
    {
        public UmbfyHubLicence? Hub { get; set; }

        public IReadOnlyList<UmbfyLicenceEntry> Entries { get; set; } = [];

        public long Version => 0;

        public event EventHandler? Changed { add { } remove { } }

        public UmbfyEntitlements ForHost(string? host) => UmbfyEntitlements.Free;

        public UmbfyEntitlements ForBackoffice(string? host) => UmbfyEntitlements.Free;

        public IReadOnlyList<UmbfyLicenceEntry> Licences() => Entries;

        public UmbfyLicenceActivation Activate(string key, string actor) => throw new NotSupportedException();

        public bool Remove(string licenceId) => false;

        public void SetHubLicence(UmbfyLicenseInfo? info) => Hub = info is null ? null : UmbfyHubLicence.From(info);
    }

    private sealed class FakeClient : IUmbfyAllowanceClient
    {
        public UmbfyAllowanceReservation Answer { get; init; } = new(UmbfyAllowanceOutcome.Allowed);

        public bool Throw { get; init; }

        public List<string> Calls { get; } = [];

        public Task<UmbfyPackageAllowances?> GetAllowancesAsync(string packageId, CancellationToken cancellationToken = default) =>
            Task.FromResult<UmbfyPackageAllowances?>(null);

        public Task<UmbfyAllowanceReservation> ReserveAsync(string packageId, string key, IReadOnlyCollection<string> references, CancellationToken cancellationToken = default)
        {
            Record("reserve", packageId, key, references);
            return Throw ? throw new HttpRequestException("down") : Task.FromResult(Answer);
        }

        public Task<bool> ConfirmAsync(string packageId, string key, IReadOnlyCollection<string> references, CancellationToken cancellationToken = default)
        {
            Record("confirm", packageId, key, references);
            return Task.FromResult(true);
        }

        public Task<bool> ReleaseAsync(string packageId, string key, IReadOnlyCollection<string> references, CancellationToken cancellationToken = default)
        {
            Record("release", packageId, key, references);
            return Task.FromResult(true);
        }

        private void Record(string verb, string packageId, string key, IReadOnlyCollection<string> references)
        {
            Assert.Equal(StarterKitConstants.PackageId, packageId);
            lock (Calls)
            {
                Calls.Add($"{verb} {key} {string.Join(',', references)}");
            }
        }
    }
}
