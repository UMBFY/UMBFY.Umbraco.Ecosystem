using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Ai.Credentials;

public sealed class AiKeyRingHealthService : IAiKeyRingHealthService
{
    private static readonly TimeSpan HealthyCacheDuration = TimeSpan.FromSeconds(60);

    private readonly IAiConnectionStore _store;
    private readonly IDataProtectionProvider _dataProtection;
    private readonly IAiCredentialProtector _credentials;
    private readonly IOptionsMonitor<ContentStudioAiOptions> _options;
    private readonly ILogger<AiKeyRingHealthService> _logger;
    private readonly object _gate = new();
    private AiKeyRingHealth? _cachedHealthy;

    public AiKeyRingHealthService(
        IAiConnectionStore store,
        IDataProtectionProvider dataProtection,
        IAiCredentialProtector credentials,
        IOptionsMonitor<ContentStudioAiOptions> options,
        ILogger<AiKeyRingHealthService> logger)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _dataProtection = dataProtection ?? throw new ArgumentNullException(nameof(dataProtection));
        _credentials = credentials ?? throw new ArgumentNullException(nameof(credentials));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<AiKeyRingHealth> CheckAsync(CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (!_options.CurrentValue.DurableKeyRingAttested)
        {
            return new AiKeyRingHealth(
                AiKeyRingState.NotAttested,
                "The operator has not attested that the Data Protection key ring is durable and shared by every server "
                + "(UMBFY:ContentStudio:Ai:DurableKeyRingAttested). Credentials cannot be stored or used.",
                null,
                now);
        }

        lock (_gate)
        {
            if (_cachedHealthy is not null && now - _cachedHealthy.CheckedUtc < HealthyCacheDuration)
                return _cachedHealthy;
        }

        AiKeyRingHealth health = await VerifyCanaryAsync(now, cancellationToken).ConfigureAwait(false);
        lock (_gate)
        {
            _cachedHealthy = health.State == AiKeyRingState.Healthy ? health : null;
        }

        return health;
    }

    public async Task EnsureCredentialOperationsAllowedAsync(CancellationToken cancellationToken = default)
    {
        AiKeyRingHealth health = await CheckAsync(cancellationToken).ConfigureAwait(false);
        if (!health.CredentialOperationsAllowed)
            throw new AiKeyRingUnavailableException(health.State, health.Message);
    }

    private async Task<AiKeyRingHealth> VerifyCanaryAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        IDataProtector protector = _dataProtection.CreateProtector(ContentStudioAiConstants.KeyRingCanaryPurpose);
        AiKeyRingCanaryDto canary;
        try
        {
            canary = await _store.GetKeyRingCanaryAsync(cancellationToken).ConfigureAwait(false)
                ?? await _store.EnsureKeyRingCanaryAsync(CreateCanary(protector, now.UtcDateTime), cancellationToken)
                    .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(
                "Content Studio could not create or load the Data Protection canary ({ExceptionType}).",
                ex.GetType().Name);
            return new AiKeyRingHealth(
                AiKeyRingState.Unavailable,
                "The Data Protection key ring canary could not be created or loaded. Credentials cannot be stored or used.",
                null,
                now);
        }

        try
        {
            string token = protector.Unprotect(canary.ProtectedPayload);
            if (!CryptographicOperations.FixedTimeEquals(
                    Encoding.ASCII.GetBytes(Hash(token)),
                    Encoding.ASCII.GetBytes(canary.CanaryHash)))
            {
                return Unreadable(now);
            }
        }
        catch (CryptographicException)
        {
            _logger.LogWarning(
                "Content Studio Data Protection canary cannot be unprotected on this server. "
                + "The key ring is not shared or was replaced; AI credentials are unavailable.");
            return Unreadable(now);
        }

        try
        {
            await _store.TouchKeyRingCanaryAsync(canary.Id, now.UtcDateTime, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogDebug("Content Studio could not record the canary verification time ({ExceptionType}).", ex.GetType().Name);
        }

        return new AiKeyRingHealth(
            AiKeyRingState.Healthy,
            "The Data Protection key ring canary was verified on this server.",
            canary.KeyRingFingerprint,
            now);
    }

    private AiKeyRingCanaryDto CreateCanary(IDataProtector protector, DateTime utc)
    {
        string token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        string payload = protector.Protect(token);
        return new AiKeyRingCanaryDto
        {
            Id = ContentStudioAiConstants.KeyRingCanaryId,
            ProtectedPayload = payload,
            CanaryHash = Hash(token),
            KeyRingFingerprint = _credentials.ComputeKeyRingFingerprint(payload),
            CreatedUtc = utc,
            VerifiedUtc = utc,
        };
    }

    private static AiKeyRingHealth Unreadable(DateTimeOffset now) =>
        new(
            AiKeyRingState.CanaryUnreadable,
            "The Data Protection key ring on this server cannot read the canary protected by another server or an "
            + "earlier key ring. Share and persist the key ring with the same application name on every server.",
            null,
            now);

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
}
