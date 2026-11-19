using Microsoft.Extensions.Options;

namespace UMBFY.Umbraco.EnvironmentManager.Configuration;

/// <summary>
/// Fixed-value <see cref="IOptionsMonitor{TOptions}" /> for tests and in-memory fakes, where
/// options never change. Production code resolves the real monitor so backoffice settings saves
/// take effect without an application restart.
/// </summary>
public sealed class StaticOptionsMonitor<TOptions> : IOptionsMonitor<TOptions>
    where TOptions : class
{
    public StaticOptionsMonitor(TOptions value) => CurrentValue = value;

    public TOptions CurrentValue { get; }

    public TOptions Get(string? name) => CurrentValue;

    public IDisposable OnChange(Action<TOptions, string?> listener) => NullDisposable.Instance;

    private sealed class NullDisposable : IDisposable
    {
        public static readonly NullDisposable Instance = new();

        public void Dispose()
        {
        }
    }
}
