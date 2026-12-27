using System.Security.Cryptography;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Credentials;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

public sealed class CredentialAdministrationService : ICredentialAdministrationService
{
    private readonly IEnvironmentCredentialStore _credentials;
    private readonly ICredentialAuditStore _audits;
    private readonly IEnvironmentRegistry _registry;

    public CredentialAdministrationService(
        IEnvironmentCredentialStore credentials,
        ICredentialAuditStore audits,
        IEnvironmentRegistry registry)
    {
        _credentials = Ensure.NotNull(credentials, nameof(credentials));
        _audits = Ensure.NotNull(audits, nameof(audits));
        _registry = Ensure.NotNull(registry, nameof(registry));
    }

    public async Task<IReadOnlyList<CredentialMetadata>> ListCredentialMetadataAsync(
        Guid environmentId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        StoredCredentialMetadata? active = await _credentials
            .GetMetadataAsync(environmentId, cancellationToken)
            .ConfigureAwait(false);

        DateTimeOffset? lastUsed = await _audits
            .GetLastUsedUtcAsync(environmentId, cancellationToken)
            .ConfigureAwait(false);

        if (active is not null && active.HasSecret)
        {
            CredentialAuditEntry? created = await _audits
                .GetLatestAsync(environmentId, CredentialAuditEventKind.Created, cancellationToken)
                .ConfigureAwait(false);
            CredentialAuditEntry? rotated = await _audits
                .GetLatestAsync(environmentId, CredentialAuditEventKind.Rotated, cancellationToken)
                .ConfigureAwait(false);
            CredentialAuditEntry? generated = await _audits
                .GetLatestAsync(environmentId, CredentialAuditEventKind.Generated, cancellationToken)
                .ConfigureAwait(false);

            DateTimeOffset createdUtc = new[] { created?.OccurredUtc, rotated?.OccurredUtc, generated?.OccurredUtc }
                .Where(d => d is not null)
                .Select(d => d!.Value)
                .DefaultIfEmpty(active.UpdatedUtc)
                .Min();

            return
            [
                new CredentialMetadata(
                    environmentId,
                    active.CredentialReference,
                    active.AuthenticationType,
                    createdUtc,
                    lastUsed,
                    revoked: false,
                    CredentialScopes.All),
            ];
        }

        CredentialAuditEntry? revoked = await _audits
            .GetLatestAsync(environmentId, CredentialAuditEventKind.Revoked, cancellationToken)
            .ConfigureAwait(false);
        if (revoked is null)
        {
            return Array.Empty<CredentialMetadata>();
        }

        string reference = EnvironmentManagerConstants.CredentialReferencePrefix + environmentId.ToString("N");
        return
        [
            new CredentialMetadata(
                environmentId,
                reference,
                AuthenticationType.ApiKey,
                revoked.OccurredUtc,
                lastUsed,
                revoked: true,
                Array.Empty<string>()),
        ];
    }

    public async Task<CredentialRotationResult> RotateApiKeyAsync(
        Guid environmentId,
        string actor,
        CancellationToken cancellationToken = default)
    {
        actor = Ensure.NotEmpty(actor, nameof(actor));
        await EnsureEnvironmentOrInboundAsync(environmentId, cancellationToken).ConfigureAwait(false);

        StoredCredentialMetadata? existing = await _credentials
            .GetMetadataAsync(environmentId, cancellationToken)
            .ConfigureAwait(false);
        CredentialAuditEventKind kind = existing is { HasSecret: true }
            ? CredentialAuditEventKind.Rotated
            : CredentialAuditEventKind.Created;

        string plaintext = GenerateApiKey();
        string reference = await _credentials
            .SaveApiKeyAsync(environmentId, plaintext, cancellationToken)
            .ConfigureAwait(false);

        var now = DateTimeOffset.UtcNow;
        await _audits.AppendAsync(
                new CredentialAuditEntry(
                    Guid.NewGuid(),
                    environmentId,
                    kind,
                    actor,
                    now,
                    detail: kind == CredentialAuditEventKind.Created
                        ? "ApiKey created; plaintext returned once."
                        : "ApiKey rotated; plaintext returned once."),
                cancellationToken)
            .ConfigureAwait(false);

        // Sync registry credential reference for registered environments (not inbound sentinel).
        if (!EnvironmentManagerConstants.IsInboundCredential(environmentId))
        {
            var env = await _registry.GetByIdAsync(environmentId, cancellationToken).ConfigureAwait(false);
            if (env is not null)
            {
                EnvironmentConnectionState connection = new(
                    AuthenticationType.ApiKey,
                    reference,
                    env.Connection.ExpectedRemoteIdentity,
                    env.Connection.VerifiedRemoteIdentity,
                    env.Connection.Status,
                    env.Connection.LastCheckedUtc,
                    env.Connection.LastSuccessfulConnectionUtc,
                    env.Connection.DetectedUmbracoVersion,
                    env.Connection.DetectedPackageVersion,
                    env.Connection.DetectedProtocolVersion,
                    env.Connection.LastHealthState,
                    env.Connection.LastStatusDetail,
                    env.Connection.DiscoveredCapabilities);
                await _registry
                    .UpdateConnectionStateAsync(environmentId, connection, actor, cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        return new CredentialRotationResult(plaintext, reference, CredentialScopes.All, now);
    }

    public async Task RevokeApiKeyAsync(
        Guid environmentId,
        string actor,
        CancellationToken cancellationToken = default)
    {
        actor = Ensure.NotEmpty(actor, nameof(actor));
        await EnsureEnvironmentOrInboundAsync(environmentId, cancellationToken).ConfigureAwait(false);

        await _credentials.DeleteAsync(environmentId, cancellationToken).ConfigureAwait(false);
        await _audits.AppendAsync(
                new CredentialAuditEntry(
                    Guid.NewGuid(),
                    environmentId,
                    CredentialAuditEventKind.Revoked,
                    actor,
                    DateTimeOffset.UtcNow,
                    detail: "ApiKey revoked; secret removed."),
                cancellationToken)
            .ConfigureAwait(false);

        if (!EnvironmentManagerConstants.IsInboundCredential(environmentId))
        {
            var env = await _registry.GetByIdAsync(environmentId, cancellationToken).ConfigureAwait(false);
            if (env is not null)
            {
                EnvironmentConnectionState connection = new(
                    AuthenticationType.None,
                    credentialReference: null,
                    env.Connection.ExpectedRemoteIdentity,
                    env.Connection.VerifiedRemoteIdentity,
                    env.Connection.Status,
                    env.Connection.LastCheckedUtc,
                    env.Connection.LastSuccessfulConnectionUtc,
                    env.Connection.DetectedUmbracoVersion,
                    env.Connection.DetectedPackageVersion,
                    env.Connection.DetectedProtocolVersion,
                    env.Connection.LastHealthState,
                    "Credential revoked.",
                    env.Connection.DiscoveredCapabilities);
                await _registry
                    .UpdateConnectionStateAsync(environmentId, connection, actor, cancellationToken)
                    .ConfigureAwait(false);
            }
        }
    }

    public async Task<CredentialRotationResult> GenerateLocalRemoteApiKeyAsync(
        InboundAccess access,
        string actor,
        CancellationToken cancellationToken = default)
    {
        actor = Ensure.NotEmpty(actor, nameof(actor));
        Guid environmentId = InboundCredentialId(access);

        string plaintext = GenerateApiKey();
        string reference = await _credentials
            .SaveApiKeyAsync(environmentId, plaintext, cancellationToken)
            .ConfigureAwait(false);

        var now = DateTimeOffset.UtcNow;
        await _audits.AppendAsync(
                new CredentialAuditEntry(
                    Guid.NewGuid(),
                    environmentId,
                    CredentialAuditEventKind.Generated,
                    actor,
                    now,
                    detail: $"Inbound key generated ({access}); plaintext returned once."),
                cancellationToken)
            .ConfigureAwait(false);

        return new CredentialRotationResult(plaintext, reference, CredentialScopes.All, now);
    }

    public async Task<InboundAccess> MatchInboundApiKeyAsync(string apiKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return InboundAccess.None;
        }

        foreach (InboundAccess access in new[] { InboundAccess.Deploy, InboundAccess.Read })
        {
            Guid environmentId = InboundCredentialId(access);
            StoredCredentialMetadata? meta = await _credentials
                .GetMetadataAsync(environmentId, cancellationToken)
                .ConfigureAwait(false);
            if (meta is not { HasSecret: true })
            {
                continue;
            }

            string? stored = await _credentials
                .GetApiKeyAsync(environmentId, meta.CredentialReference, cancellationToken)
                .ConfigureAwait(false);
            if (!InboundAccessResolver.KeysMatch(apiKey, stored))
            {
                continue;
            }

            await _audits.AppendAsync(
                    new CredentialAuditEntry(
                        Guid.NewGuid(),
                        environmentId,
                        CredentialAuditEventKind.Used,
                        actor: "remote-protocol",
                        DateTimeOffset.UtcNow,
                        detail: $"Inbound key accepted ({access})."),
                    cancellationToken)
                .ConfigureAwait(false);
            return access;
        }

        return InboundAccess.None;
    }

    private static Guid InboundCredentialId(InboundAccess access) => access switch
    {
        InboundAccess.Deploy => EnvironmentManagerConstants.LocalInboundCredentialEnvironmentId,
        InboundAccess.Read => EnvironmentManagerConstants.LocalInboundReadCredentialEnvironmentId,
        _ => throw new ArgumentOutOfRangeException(nameof(access), access, "A key either reads or deploys."),
    };

    private async Task EnsureEnvironmentOrInboundAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        if (EnvironmentManagerConstants.IsInboundCredential(environmentId))
        {
            return;
        }

        if (environmentId == Guid.Empty)
        {
            throw new ArgumentException("Environment id is required.", nameof(environmentId));
        }

        if (await _registry.GetByIdAsync(environmentId, cancellationToken).ConfigureAwait(false) is null)
        {
            throw new InvalidOperationException($"Environment '{environmentId:D}' was not found.");
        }
    }

    private static string GenerateApiKey()
    {
        Span<byte> bytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToBase64String(bytes);
    }
}
