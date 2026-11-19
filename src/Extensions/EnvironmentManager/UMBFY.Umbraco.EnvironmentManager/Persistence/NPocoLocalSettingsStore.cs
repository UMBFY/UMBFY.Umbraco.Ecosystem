using System.Text.Json;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Onboarding;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

/// <summary>
/// Stores backoffice-owned settings in a single row. Reads are resilient by design: the
/// options pipeline calls this during start-up, before package migrations may have run.
/// </summary>
public sealed class NPocoLocalSettingsStore : ILocalSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly IScopeProvider _scopeProvider;
    private readonly ILogger<NPocoLocalSettingsStore> _logger;

    public NPocoLocalSettingsStore(IScopeProvider scopeProvider, ILogger<NPocoLocalSettingsStore> logger)
    {
        _scopeProvider = Ensure.NotNull(scopeProvider, nameof(scopeProvider));
        _logger = Ensure.NotNull(logger, nameof(logger));
    }

    public Task<LocalSettings> GetAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
            LocalSettingsDto? dto = scope.Database.SingleOrDefault<LocalSettingsDto>(
                $"SELECT * FROM {EnvironmentManagerConstants.LocalSettingsTableName} WHERE id = @0",
                LocalSettingsDto.SingletonId);
            return Task.FromResult(dto is null ? LocalSettings.Empty : FromDto(dto));
        }
        catch (Exception ex)
        {
            // Table not created yet (first boot before package migrations) or transient DB issue.
            // Configuration defaults must still boot the site.
            _logger.LogDebug(ex, "Environment Manager local settings are not readable yet; using configuration defaults.");
            return Task.FromResult(LocalSettings.Empty);
        }
    }

    public Task<LocalSettings> SaveAsync(LocalSettings settings, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(settings, nameof(settings));

        var dto = new LocalSettingsDto
        {
            Id = LocalSettingsDto.SingletonId,
            SettingsJson = JsonSerializer.Serialize(settings, JsonOptions),
            UpdatedUtc = settings.UpdatedUtc.UtcDateTime,
            UpdatedBy = settings.UpdatedBy,
        };

        using IScope scope = _scopeProvider.CreateScope();
        LocalSettingsDto? existing = scope.Database.SingleOrDefault<LocalSettingsDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.LocalSettingsTableName} WHERE id = @0",
            LocalSettingsDto.SingletonId);
        if (existing is null)
        {
            scope.Database.Insert(dto);
        }
        else
        {
            scope.Database.Update(dto);
        }

        scope.Complete();
        return Task.FromResult(settings);
    }

    private static LocalSettings FromDto(LocalSettingsDto dto)
    {
        LocalSettings? settings = null;
        try
        {
            settings = JsonSerializer.Deserialize<LocalSettings>(dto.SettingsJson, JsonOptions);
        }
        catch (JsonException)
        {
            // Treat an unreadable payload as "nothing stored" rather than failing the request.
        }

        settings ??= LocalSettings.Empty;
        return settings with
        {
            UpdatedUtc = new DateTimeOffset(DateTime.SpecifyKind(dto.UpdatedUtc, DateTimeKind.Utc)),
            UpdatedBy = dto.UpdatedBy,
        };
    }
}
