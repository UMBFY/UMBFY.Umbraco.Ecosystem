using System.Net;
using System.Security.Cryptography;

namespace UMBFY.Umbraco.Inqivo.PublicForms;

/// <summary>Bounded per-process fixed windows. Source identifiers are ephemeral keyed hashes, not stored visitor data.</summary>
internal sealed class PublicFormRateGate
{
    internal const int SourceLimit = 12;
    internal const int GlobalLimit = 120;
    private readonly TimeProvider _clock;
    private readonly byte[] _salt = RandomNumberGenerator.GetBytes(32);
    private readonly object _sync = new();
    private readonly Dictionary<string, int> _sources = new(StringComparer.Ordinal);
    private long _windowStarted;
    private int _total;

    public PublicFormRateGate() : this(TimeProvider.System) { }

    internal PublicFormRateGate(TimeProvider clock)
    {
        _clock = clock;
        _windowStarted = clock.GetTimestamp();
    }

    internal bool TryAcquire(IPAddress? address)
    {
        if (address?.IsIPv4MappedToIPv6 == true)
            address = address.MapToIPv4();
        string source = address is null ? "unknown" : Convert.ToHexString(HMACSHA256.HashData(_salt, address.GetAddressBytes()));
        lock (_sync)
        {
            long now = _clock.GetTimestamp();
            if (_clock.GetElapsedTime(_windowStarted, now) >= TimeSpan.FromMinutes(1))
            {
                _windowStarted = now;
                _sources.Clear();
                _total = 0;
            }
            if (_total >= GlobalLimit || _sources.GetValueOrDefault(source) >= SourceLimit)
                return false;
            _sources[source] = _sources.GetValueOrDefault(source) + 1;
            _total++;
            return true;
        }
    }
}
