using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Infrastructure.Options;

namespace UMBFY.Ecosystem.Infrastructure.Persistence;

/// <summary>
/// Applies <see cref="EcosystemDatabaseValidator"/> during host startup.
/// </summary>
public sealed class EcosystemDatabaseStartupValidator
{
    private readonly EcosystemDatabaseOptions _options;
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<EcosystemDatabaseStartupValidator> _logger;

    public EcosystemDatabaseStartupValidator(
        IOptions<EcosystemDatabaseOptions> options,
        IConfiguration configuration,
        IHostEnvironment environment,
        ILogger<EcosystemDatabaseStartupValidator> logger)
    {
        _options = options.Value;
        _configuration = configuration;
        _environment = environment;
        _logger = logger;
    }

    public void Validate()
    {
        string? connectionString = _configuration.GetConnectionString("Default");
        EcosystemDatabaseValidator.ValidateOrThrow(_options, connectionString, _environment);
        _logger.LogInformation(
            "Ecosystem database provider={Provider}; applyMigrationsOnStartup={ApplyMigrations}",
            _options.Provider,
            _options.ApplyMigrationsOnStartup);
    }
}
