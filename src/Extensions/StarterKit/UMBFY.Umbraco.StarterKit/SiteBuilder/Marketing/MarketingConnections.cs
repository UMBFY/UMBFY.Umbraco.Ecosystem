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

    IReadOnlyList<INewsletterProvider> Providers { get; }

    MarketingConnection? Find(string? name);

    /// <summary>Builds a connection from Website Settings credentials, or falls back to a named appsettings entry.</summary>
    MarketingConnection? Resolve(NewsletterTargetValue? target);

    /// <summary>Builds a connection from inline options (provider id + API key, etc.).</summary>
    MarketingConnection FromOptions(string name, MarketingConnectionOptions options);
}

/// <summary>
/// Connections from appsettings and from Website Settings › Marketing (inline credentials).
/// Appsettings remain optional for hosts that prefer secrets outside content.
/// </summary>
public sealed class MarketingConnections : IMarketingConnections
{
    private readonly IOptionsMonitor<StarterKitOptions> _options;
    private readonly IReadOnlyDictionary<string, INewsletterProvider> _providers;

    public MarketingConnections(IOptionsMonitor<StarterKitOptions> options, IEnumerable<INewsletterProvider> providers)
    {
        _options = options;
        _providers = providers.ToDictionary(p => p.Id, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<INewsletterProvider> Providers => _providers.Values.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToArray();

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

    public MarketingConnection? Resolve(NewsletterTargetValue? target)
    {
        if (target is null)
        {
            return null;
        }

        if (target.HasInlineCredentials)
        {
            return FromOptions(target.ConnectionKey, target.ToConnectionOptions());
        }

        return Find(target.Connection);
    }

    public MarketingConnection FromOptions(string name, MarketingConnectionOptions options) => Create(name, options);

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
