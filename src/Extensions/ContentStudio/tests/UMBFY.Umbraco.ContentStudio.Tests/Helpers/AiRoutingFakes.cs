using UMBFY.Umbraco.ContentStudio.Ai.Routing;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

internal sealed class InMemoryAiRoutingStore : IAiRoutingStore
{
    private readonly Dictionary<Guid, AiDefaultsDto> _defaults = [];
    private readonly Dictionary<string, AiConnectorDto> _connectors = new(StringComparer.OrdinalIgnoreCase);

    public List<AiConnectionAuditDto> Audits { get; } = [];

    public Task<AiDefaultsDto?> GetDefaultsAsync(Guid siteRootKey, CancellationToken cancellationToken = default) =>
        Task.FromResult(_defaults.GetValueOrDefault(siteRootKey));

    public Task<bool> SaveDefaultsAsync(AiDefaultsDto defaults, int expectedRevision, CancellationToken cancellationToken = default)
    {
        if ((_defaults.GetValueOrDefault(defaults.SiteRootKey)?.Revision ?? 0) != expectedRevision)
            return Task.FromResult(false);
        _defaults[defaults.SiteRootKey] = defaults;
        return Task.FromResult(true);
    }

    public Task<IReadOnlySet<string>> ListDisabledConnectorsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlySet<string>>(
            _connectors.Values.Where(c => !c.Enabled).Select(c => c.ProviderId).ToHashSet(StringComparer.OrdinalIgnoreCase));

    public Task SetConnectorAsync(AiConnectorDto connector, AiConnectionAuditDto audit, CancellationToken cancellationToken = default)
    {
        _connectors[connector.ProviderId] = connector;
        Audits.Add(audit);
        return Task.CompletedTask;
    }
}

/// <summary>Accepts every connection and model as asked, for tests about something else.</summary>
internal sealed class PassThroughAiRouting : IAiRoutingService
{
    public Task<AiRoute> ResolveAsync(
        string task, Guid siteRootKey, Guid connectionId, string? modelId, IUser user, CancellationToken cancellationToken = default)
    {
        var connection = new AiConnectionDto { Id = connectionId, ProviderId = FakeAiProvider.Id, ModelId = modelId ?? string.Empty };
        return Task.FromResult(new AiRoute(
            connection, new GenerationJobRoute(new GenerationJobRouteStep(connectionId, FakeAiProvider.Id, connection.ModelId, "f", "Fake"), [])));
    }

    public Task<AiChoicesView> GetAsync(Guid siteRootKey, IUser user, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task<AiChoicesView> SaveAsync(AiDefaultsWriteRequest request, IUser user, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task<IReadOnlyList<AiConnectorView>> ListConnectorsAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task SetConnectorEnabledAsync(string providerId, bool enabled, Guid actorKey, CancellationToken cancellationToken = default) => throw new NotSupportedException();
}
