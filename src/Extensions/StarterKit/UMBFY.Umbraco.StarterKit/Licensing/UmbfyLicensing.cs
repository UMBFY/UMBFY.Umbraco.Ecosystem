using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Shared.Licensing;
using UMBFY.Umbraco.StarterKit.Core;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.StarterKit.Licensing;

/// <summary>A licence installed on this site, valid or not.</summary>
public sealed record UmbfyLicenceEntry(
    string Id,
    string Source,
    UmbfyLicence? Licence,
    string? Error,
    bool InGrace,
    string? ActivatedBy,
    DateTimeOffset? ActivatedUtc);

/// <summary>
/// The installation's licence from the UMBFY portal, through the UMBFY Hub package (subscription-based, bound to this
/// installation). <see cref="Features"/> is null when the plan does not restrict features: the whole package.
/// <see cref="Limits"/> holds the plan's lifetime totals per website (for example <c>starter-kit.pages = 10</c> on a
/// free plan); null when the portal does not say, and a key that is not listed is not limited.
/// </summary>
public sealed record UmbfyHubLicence(
    string? Plan,
    UmbfyLicenseState State,
    bool Usable,
    IReadOnlySet<string>? Features,
    DateTimeOffset? ValidUntil,
    string? Reason,
    string? ManageSubscriptionUrl,
    IReadOnlyDictionary<string, int>? Limits = null)
{
    public static UmbfyHubLicence From(UmbfyLicenseInfo info) => new(
        info.PlanName ?? info.Edition,
        info.State,
        info.IsUsable,
        info.Capabilities?.ToHashSet(StringComparer.OrdinalIgnoreCase),
        info.ValidUntil,
        info.Reason,
        info.ManageSubscriptionUrl,
        info.Limits?
            .GroupBy(l => l.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Min(l => l.Value), StringComparer.OrdinalIgnoreCase));

    /// <summary>The plan's total for <paramref name="key"/>, or null when this plan does not limit it.</summary>
    public int? Limit(string key) =>
        Usable && Limits is not null && Limits.TryGetValue(key, out int limit) ? limit : null;

    /// <summary>What the subscription gives every host this install serves (when usable).</summary>
    public UmbfyEntitlements? Entitlements() => !Usable
        ? null
        : new UmbfyEntitlements(
            State == UmbfyLicenseState.Grace ? UmbfyLicenceMode.Grace : UmbfyLicenceMode.Production,
            Features ?? UmbfyFeatureCatalog.All.Select(f => f.Key).ToHashSet(StringComparer.OrdinalIgnoreCase),
            Plan,
            ExpiresUtc: ValidUntil,
            FromSubscription: true);

    internal string Signature => $"{Plan}|{State}|{Usable}|{ValidUntil:O}|{(Features is null ? "*" : string.Join(',', Features.Order(StringComparer.Ordinal)))}|{(Limits is null ? "" : string.Join(',', Limits.OrderBy(l => l.Key, StringComparer.OrdinalIgnoreCase).Select(l => $"{l.Key}={l.Value}")))}";
}

/// <summary>Result of pasting a licence key in the backoffice.</summary>
public sealed record UmbfyLicenceActivation(bool Success, string Message, UmbfyLicence? Licence);

/// <summary>
/// 0.99: the licences of this install and the features they give each host. Rendering asks <see cref="ForHost"/>
/// (the request's host); the backoffice asks <see cref="ForBackoffice"/> (every licence on this install together,
/// or everything on a development host).
/// </summary>
public interface IUmbfyLicensing
{
    /// <summary>Changes whenever licences are added or removed (and on the periodic refresh), for caches.</summary>
    long Version { get; }

    UmbfyEntitlements ForHost(string? host);

    UmbfyEntitlements ForBackoffice(string? host);

    IReadOnlyList<UmbfyLicenceEntry> Licences();

    UmbfyLicenceActivation Activate(string key, string actor);

    bool Remove(string licenceId);

    /// <summary>The installation's UMBFY portal subscription (UMBFY Hub), or null when the Hub is not installed.</summary>
    UmbfyHubLicence? Hub { get; }

    /// <summary>Records the latest licence from the UMBFY Hub (called by the background refresh).</summary>
    void SetHubLicence(UmbfyLicenseInfo? info);

    /// <summary>Raised after licences change on this server.</summary>
    event EventHandler? Changed;
}

public sealed class UmbfyLicensing : IUmbfyLicensing
{
    internal const string StoreKey = "Umbfy.StarterKit.Licensing.Keys";
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(5);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    private readonly IKeyValueService _store;
    private readonly IOptionsMonitor<StarterKitOptions> _options;
    private readonly UmbfyLicenceReader _reader;
    private readonly TimeProvider _time;
    private readonly ILogger<UmbfyLicensing> _logger;
    private readonly Lock _gate = new();
    private State? _state;
    private long _version;
    private UmbfyHubLicence? _hub;

    public UmbfyLicensing(
        IKeyValueService store,
        IOptionsMonitor<StarterKitOptions> options,
        TimeProvider time,
        ILogger<UmbfyLicensing> logger)
        : this(store, options, new UmbfyLicenceReader(UmbfyLicenceReader.EmbeddedKeys()), time, logger)
    {
    }

    internal UmbfyLicensing(
        IKeyValueService store,
        IOptionsMonitor<StarterKitOptions> options,
        UmbfyLicenceReader reader,
        TimeProvider time,
        ILogger<UmbfyLicensing> logger)
    {
        _store = store;
        _options = options;
        _reader = reader;
        _time = time;
        _logger = logger;
        options.OnChange(_ => Invalidate());
    }

    public event EventHandler? Changed;

    public long Version => Current().Version;

    public UmbfyEntitlements ForHost(string? host)
    {
        if (UmbfyLicenceHosts.IsDevelopment(host))
        {
            return UmbfyEntitlements.Development;
        }

        State state = Current();
        string key = UmbfyLicenceHosts.Normalize(host);
        lock (_gate)
        {
            if (state.ByHost.TryGetValue(key, out UmbfyEntitlements? cached))
            {
                return cached;
            }
        }

        UmbfyEntitlements result = Resolve(state, key);
        lock (_gate)
        {
            state.ByHost[key] = result;
        }

        return result;
    }

    public UmbfyEntitlements ForBackoffice(string? host)
    {
        if (UmbfyLicenceHosts.IsDevelopment(host))
        {
            return UmbfyEntitlements.Development;
        }

        // A licensed host gets exactly its licence; otherwise the backoffice offers what any licence here includes.
        UmbfyEntitlements forHost = ForHost(host);
        if (forHost.Mode != UmbfyLicenceMode.Free)
        {
            return forHost;
        }

        State state = Current();
        List<UmbfyLicenceEntry> valid = state.Entries.Where(e => e.Licence is not null).ToList();
        return valid.Count == 0
            ? state.Hub?.Entitlements() ?? UmbfyEntitlements.Free
            : Merge(valid, valid.All(e => e.InGrace) ? UmbfyLicenceMode.Grace : UmbfyLicenceMode.Production);
    }

    public UmbfyHubLicence? Hub => _hub;

    public void SetHubLicence(UmbfyLicenseInfo? info)
    {
        UmbfyHubLicence? next = info is null || info.State == UmbfyLicenseState.Unknown ? null : UmbfyHubLicence.From(info);
        if (next?.Signature == _hub?.Signature)
        {
            return;
        }

        _hub = next;
        _logger.LogInformation("UMBFY Hub licence for the Starter Kit: {Plan} ({State})", next?.Plan ?? "none", next?.State.ToString() ?? "none");
        Invalidate();
    }

    public IReadOnlyList<UmbfyLicenceEntry> Licences() => Current().Entries;

    public UmbfyLicenceActivation Activate(string key, string actor)
    {
        UmbfyLicenceReadResult read = _reader.Read(key, _time.GetUtcNow());
        if (read.Licence is not { } licence)
        {
            return new UmbfyLicenceActivation(false, read.Error ?? "This licence key cannot be used.", null);
        }

        List<StoredKey> stored = Load();
        stored.RemoveAll(s => _reader.Read(s.Key, _time.GetUtcNow()).Licence?.LicenceId == licence.LicenceId);
        stored.Add(new StoredKey(key.Trim(), actor, _time.GetUtcNow()));
        Save(stored);
        _logger.LogInformation(
            "UMBFY licence {LicenceId} ({Plan}) for {Domains} activated by {Actor}",
            licence.LicenceId,
            licence.Plan,
            string.Join(", ", licence.Domains),
            actor);
        Invalidate();
        return new UmbfyLicenceActivation(
            true,
            read.InGrace ? "Licence added. It has expired and works only during its grace period: renew it soon." : "Licence added.",
            licence);
    }

    public bool Remove(string licenceId)
    {
        List<StoredKey> stored = Load();
        int removed = stored.RemoveAll(s =>
        {
            UmbfyLicenceReadResult read = _reader.Read(s.Key, _time.GetUtcNow());
            return string.Equals(read.Licence?.LicenceId ?? Fingerprint(s.Key), licenceId, StringComparison.Ordinal);
        });
        if (removed == 0)
        {
            return false;
        }

        Save(stored);
        Invalidate();
        return true;
    }

    /// <summary>Id of a key that cannot be read, so it can still be removed.</summary>
    internal static string Fingerprint(string key) => "invalid-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key.Trim())))[..12].ToLowerInvariant();

    private static UmbfyEntitlements Resolve(State state, string host)
    {
        List<UmbfyLicenceEntry> production = [];
        List<UmbfyLicenceEntry> nonProduction = [];
        foreach (UmbfyLicenceEntry entry in state.Entries)
        {
            switch (entry.Licence?.Covers(host))
            {
                case UmbfyHostKind.Production:
                    production.Add(entry);
                    break;
                case UmbfyHostKind.NonProduction:
                    nonProduction.Add(entry);
                    break;
            }
        }

        List<UmbfyLicenceEntry> covering = production.Count > 0 ? production : nonProduction;
        if (covering.Count == 0)
        {
            // No key for this host: the installation's portal subscription (UMBFY Hub), if any.
            return state.Hub?.Entitlements() ?? UmbfyEntitlements.Free;
        }

        UmbfyLicenceMode mode = covering.All(e => e.InGrace)
            ? UmbfyLicenceMode.Grace
            : production.Count > 0 ? UmbfyLicenceMode.Production : UmbfyLicenceMode.NonProduction;
        return Merge(covering.Where(e => !e.InGrace).DefaultIfEmpty(covering[0]).ToList(), mode);
    }

    private static UmbfyEntitlements Merge(IReadOnlyList<UmbfyLicenceEntry> entries, UmbfyLicenceMode mode)
    {
        HashSet<string> features = new(StringComparer.OrdinalIgnoreCase);
        foreach (UmbfyLicenceEntry entry in entries)
        {
            features.UnionWith(entry.Licence!.Features);
        }

        UmbfyLicence first = entries[0].Licence!;
        return new UmbfyEntitlements(
            mode,
            features,
            string.Join(" + ", entries.Select(e => e.Licence!.Plan).Distinct()),
            first.Customer,
            first.LicenceId,
            entries.Max(e => e.Licence!.ExpiresUtc));
    }

    private State Current()
    {
        lock (_gate)
        {
            if (_state is { } state && _time.GetUtcNow() - state.LoadedUtc < RefreshInterval)
            {
                return state;
            }
        }

        State fresh = Build();
        bool changed;
        lock (_gate)
        {
            changed = _state is not null && !_state.Signature.Equals(fresh.Signature, StringComparison.Ordinal);
            _state = fresh with { Version = changed ? ++_version : _version };
            fresh = _state;
        }

        if (changed)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }

        return fresh;
    }

    private void Invalidate()
    {
        lock (_gate)
        {
            _state = null;
            _version++;
        }

        Current();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private State Build()
    {
        DateTimeOffset now = _time.GetUtcNow();
        List<UmbfyLicenceEntry> entries = [];
        foreach (string key in _options.CurrentValue.Licensing.Keys.Where(k => !string.IsNullOrWhiteSpace(k)))
        {
            entries.Add(Entry(key, "Configuration", null, null, now));
        }

        foreach (StoredKey stored in Load())
        {
            entries.Add(Entry(stored.Key, "Backoffice", stored.By, stored.At, now));
        }

        UmbfyHubLicence? hub = _hub;
        string signature = string.Join('|', entries.Select(e => (e.Licence?.LicenceId ?? e.Error) + ":" + e.InGrace)) + "|hub:" + hub?.Signature;
        return new State(entries, now, signature, 0, hub);
    }

    private UmbfyLicenceEntry Entry(string key, string source, string? by, DateTimeOffset? at, DateTimeOffset now)
    {
        UmbfyLicenceReadResult read = _reader.Read(key, now);
        return new UmbfyLicenceEntry(read.Licence?.LicenceId ?? Fingerprint(key), source, read.Licence, read.Error, read.InGrace, by, at);
    }

    private List<StoredKey> Load()
    {
        try
        {
            string? json = _store.GetValue(StoreKey);
            return string.IsNullOrWhiteSpace(json) ? [] : JsonSerializer.Deserialize<List<StoredKey>>(json, Json) ?? [];
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            _logger.LogWarning(ex, "The stored UMBFY licences could not be read.");
            return [];
        }
    }

    private void Save(List<StoredKey> keys) => _store.SetValue(StoreKey, JsonSerializer.Serialize(keys, Json));

    private sealed record StoredKey(string Key, string? By, DateTimeOffset? At);

    private sealed record State(List<UmbfyLicenceEntry> Entries, DateTimeOffset LoadedUtc, string Signature, long Version, UmbfyHubLicence? Hub)
    {
        public Dictionary<string, UmbfyEntitlements> ByHost { get; } = new(StringComparer.Ordinal);
    }
}
