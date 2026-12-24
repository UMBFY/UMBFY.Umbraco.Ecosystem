using System.Text.Json;
using System.Text.Json.Serialization;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Setup;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

public sealed class NPocoSetupStateStore : ISetupStateStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly IScopeProvider _scopeProvider;

    public NPocoSetupStateStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = Ensure.NotNull(scopeProvider, nameof(scopeProvider));
    }

    public Task<SetupState> GetAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        SetupStateDto? dto = scope.Database.SingleOrDefault<SetupStateDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.SetupStateTableName} WHERE id = @0",
            SetupStateDto.SingletonId);
        return Task.FromResult(dto is null ? SetupState.Empty : FromDto(dto));
    }

    public Task<SetupState> SaveAsync(SetupState state, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(state, nameof(state));

        var dto = new SetupStateDto
        {
            Id = SetupStateDto.SingletonId,
            CompletedStepsJson = JsonSerializer.Serialize(state.CompletedSteps.Select(s => s.ToString()).ToArray(), JsonOptions),
            CompletedUtc = state.CompletedUtc?.UtcDateTime,
            UpdatedUtc = state.UpdatedUtc.UtcDateTime,
        };

        using IScope scope = _scopeProvider.CreateWriteScope();
        SetupStateDto? existing = scope.Database.SingleOrDefault<SetupStateDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.SetupStateTableName} WHERE id = @0",
            SetupStateDto.SingletonId);
        if (existing is null)
        {
            scope.Database.Insert(dto);
        }
        else
        {
            scope.Database.Update(dto);
        }

        scope.Complete();
        return Task.FromResult(state);
    }

    private static SetupState FromDto(SetupStateDto dto)
    {
        string[] names = JsonSerializer.Deserialize<string[]>(dto.CompletedStepsJson, JsonOptions) ?? [];
        SetupStep[] steps = names
            .Select(n => Enum.TryParse<SetupStep>(n, ignoreCase: true, out SetupStep step) ? step : (SetupStep?)null)
            .Where(s => s is not null)
            .Select(s => s!.Value)
            .ToArray();

        return new SetupState(
            steps,
            new DateTimeOffset(DateTime.SpecifyKind(dto.UpdatedUtc, DateTimeKind.Utc)),
            dto.CompletedUtc is null
                ? null
                : new DateTimeOffset(DateTime.SpecifyKind(dto.CompletedUtc.Value, DateTimeKind.Utc)));
    }
}

/// <summary>In-memory setup state store for unit tests.</summary>
public sealed class InMemorySetupStateStore : ISetupStateStore
{
    private SetupState _state = SetupState.Empty;

    public Task<SetupState> GetAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_state);
    }

    public Task<SetupState> SaveAsync(SetupState state, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _state = state;
        return Task.FromResult(_state);
    }
}
