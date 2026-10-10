using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Core;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing;

/// <summary>A configured connection with its provider (null when the provider id is unknown).</summary>
public sealed record MarketingConnection(
    string Name,
    string DisplayName,
    INewsletterProvider? Provider,
    MarketingConnectionOptions Options,
    string? Problem)
{
    public bool IsUsable => Provider is not null && Problem is null;
}

public interface IMarketingConnections
{
    IReadOnlyList<MarketingConnection> All { get; }

    MarketingConnection? Find(string? name);
}

/// <summary>Reads connections from configuration on every call, so changes apply without a restart.</summary>
public sealed class MarketingConnections : IMarketingConnections
{
    private readonly IOptionsMonitor<StarterKitOptions> _options;
    private readonly IReadOnlyDictionary<string, INewsletterProvider> _providers;

    public MarketingConnections(IOptionsMonitor<StarterKitOptions> options, IEnumerable<INewsletterProvider> providers)
    {
        _options = options;
        _providers = providers.ToDictionary(p => p.Id, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<MarketingConnection> All =>
        _options.CurrentValue.Marketing.Connections
            .Select(c => Create(c.Key, c.Value))
            .OrderBy(c => c.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    public MarketingConnection? Find(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        IDictionary<string, MarketingConnectionOptions> connections = _options.CurrentValue.Marketing.Connections;
        KeyValuePair<string, MarketingConnectionOptions> match = connections
            .FirstOrDefault(c => string.Equals(c.Key, name.Trim(), StringComparison.OrdinalIgnoreCase));
        return match.Value is null ? null : Create(match.Key, match.Value);
    }

    private MarketingConnection Create(string name, MarketingConnectionOptions options)
    {
        INewsletterProvider? provider = _providers.GetValueOrDefault(options.Provider?.Trim() ?? string.Empty);
        string? problem = provider is null
            ? $"Unknown Provider \"{options.Provider}\". Use one of: {string.Join(", ", _providers.Keys.Order(StringComparer.Ordinal))}."
            : provider.Validate(options);
        string display = string.IsNullOrWhiteSpace(options.DisplayName) ? name : options.DisplayName.Trim();
        return new MarketingConnection(name, display, provider, options, problem);
    }
}
