namespace UMBFY.Umbraco.Shared.Configuration;

/// <summary>
/// Process-local options overlay used by Hub configuration Save. Packages apply this via IConfigureOptions.
/// Durable appsettings persistence remains package-owned and may be added later.
/// </summary>
public sealed class UmbfyOptionsOverrideStore<TOptions> where TOptions : class
{
    private readonly object _gate = new();
    private TOptions? _current;

    public TOptions? Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    public void Set(TOptions value)
    {
        ArgumentNullException.ThrowIfNull(value);
        lock (_gate)
        {
            _current = value;
        }
    }
}
