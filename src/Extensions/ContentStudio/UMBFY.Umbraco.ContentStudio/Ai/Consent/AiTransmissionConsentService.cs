using System.Text.Json;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Ai.Consent;

public sealed class AiTransmissionConsentService : IAiTransmissionConsentService
{
    private static readonly IReadOnlyList<AiConsentCategoryView> Categories =
    [
        new(AiConsentDataCategory.MappedTextFields, "Text from mapped fields of the selected document"),
        new(AiConsentDataCategory.BriefText, "Briefs and instructions entered by editors"),
        new(AiConsentDataCategory.SemanticGuidance, "Help texts, notes and other guidance about your fields and blocks"),
        new(AiConsentDataCategory.MediaAltTextAndFileNames, "Existing media alternative text and file names"),
        new(AiConsentDataCategory.BusinessKnowledgeText, "Business profile knowledge and website-extracted text"),
        new(AiConsentDataCategory.PageText, "All text of a page that an editor chooses to translate"),
    ];

    private readonly IAiConnectionStore _store;
    private readonly IOptionsMonitor<ContentStudioAiOptions> _options;

    public AiTransmissionConsentService(IAiConnectionStore store, IOptionsMonitor<ContentStudioAiOptions> options)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public AiConsentPolicyView GetPolicy() =>
        new(
            CurrentPolicyVersion,
            "Allow Content Studio to send selected content to this AI provider",
            [
                "When you use AI features with this connection, Content Studio sends the content categories selected below "
                + "directly from this Umbraco installation to the provider endpoint shown. The request uses the credential "
                + "your organisation configured for this connection.",
                "The names of your page types, blocks and fields go with every request that needs them, because the AI must know "
                + "what belongs where.",
                "Content Studio is designed so that UMBFY does not operate an inference service that receives this content. "
                + "The provider processes it under your organisation's own agreement with that provider.",
                "How the provider stores, retains or uses the content, and how your organisation and the provider are "
                + "characterised under data-protection law, depend on your organisation's arrangements with the provider. "
                + "Review them with your advisers before you consent.",
                "Content Studio does not detect or remove personal data. Exclude content that must not leave this installation.",
                "This consent applies only to this connection and the selected site. It is withdrawn automatically when the "
                + "provider endpoint, authentication method, credential or this policy text changes, and it can be revoked at any time.",
            ],
            "I am authorised to make this decision for my organisation, and I consent to sending the selected content "
            + "categories to the provider endpoint shown.",
            Categories,
            ["Editor and member identities", "Credentials and API keys", "User and member lists"]);

    public async Task<IReadOnlyList<AiConsentView>> ListAsync(
        Guid? connectionId,
        Guid? siteRootKey,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<AiConsentDto> rows = await _store.ListConsentsAsync(connectionId, siteRootKey, cancellationToken)
            .ConfigureAwait(false);
        return rows.Select(ToView).ToArray();
    }

    public async Task<AiConsentView?> GetAsync(Guid consentId, CancellationToken cancellationToken = default)
    {
        AiConsentDto? row = await _store.GetConsentAsync(consentId, cancellationToken).ConfigureAwait(false);
        return row is null ? null : ToView(row);
    }

    public async Task<AiConsentView> GrantAsync(
        AiConsentGrantRequest request,
        Guid actorKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!request.Acknowledged)
            throw new AiConnectionValidationException("Consent must be explicitly acknowledged.");
        if (!string.Equals(request.PolicyVersion?.Trim(), CurrentPolicyVersion, StringComparison.Ordinal))
            throw new AiConnectionValidationException(
                $"The consent policy version must be '{CurrentPolicyVersion}'. Reload the policy text and acknowledge it again.");

        string[] categories = (request.DataCategories ?? [])
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (categories.Length == 0)
            throw new AiConnectionValidationException("Select at least one data category.");
        string? unknown = categories.FirstOrDefault(c => !AiConsentDataCategory.All.Contains(c, StringComparer.Ordinal));
        if (unknown is not null)
            throw new AiConnectionValidationException($"Unknown data category '{unknown}'.");

        AiConnectionDto connection = await _store.GetConnectionAsync(request.ConnectionId, cancellationToken)
                .ConfigureAwait(false)
            ?? throw new AiConnectionNotFoundException("Connection not found.");
        if (string.IsNullOrWhiteSpace(connection.EndpointHost))
            throw new AiConnectionValidationException("The connection has no endpoint host to consent to.");
        if (connection.SiteScopeKey != ContentStudioPersistenceConstants.InstallationWideSentinel
            && connection.SiteScopeKey != request.SiteRootKey)
        {
            throw new AiConnectionValidationException("This connection is limited to another site.");
        }

        DateTime now = DateTime.UtcNow;
        var dto = new AiConsentDto
        {
            Id = Guid.NewGuid(),
            ConnectionId = connection.Id,
            SiteRootKey = request.SiteRootKey,
            ActiveSlot = ContentStudioPersistenceConstants.ActiveConsentSlot,
            ProviderDestinationHost = connection.EndpointHost,
            DataCategoriesJson = JsonSerializer.Serialize(categories),
            PolicyVersion = CurrentPolicyVersion,
            AcknowledgedBy = actorKey,
            AcknowledgedUtc = now,
            Revision = 1,
        };

        bool inserted = await _store.InsertConsentAsync(
                dto,
                Audit(AiConnectionAuditAction.ConsentGrant, connection, request.SiteRootKey, actorKey, now,
                    $"host={connection.EndpointHost};categories={string.Join(',', categories)};policy={CurrentPolicyVersion}"),
                cancellationToken)
            .ConfigureAwait(false);
        if (!inserted)
            throw new AiConnectionConcurrencyException(
                "An active consent already exists for this connection and site. Revoke it before recording a new one.");

        return ToView(dto);
    }

    public async Task<AiConsentView> RevokeAsync(
        Guid consentId,
        int expectedRevision,
        Guid actorKey,
        CancellationToken cancellationToken = default)
    {
        AiConsentDto existing = await _store.GetConsentAsync(consentId, cancellationToken).ConfigureAwait(false)
            ?? throw new AiConnectionNotFoundException("Consent not found.");
        AiConnectionDto? connection = await _store.GetConnectionAsync(existing.ConnectionId, cancellationToken)
            .ConfigureAwait(false);

        DateTime now = DateTime.UtcNow;
        bool revoked = await _store.RevokeConsentAsync(
                consentId,
                expectedRevision,
                actorKey,
                now,
                new AiConnectionAuditDto
                {
                    Id = Guid.NewGuid(),
                    OccurredUtc = now,
                    ActorKey = actorKey,
                    Action = AiConnectionAuditAction.ConsentRevoke,
                    ConnectionId = existing.ConnectionId,
                    ProviderId = connection?.ProviderId ?? string.Empty,
                    SiteRootKey = existing.SiteRootKey,
                    Detail = $"consent={existing.Id:N}",
                },
                cancellationToken)
            .ConfigureAwait(false);
        if (!revoked)
            throw new AiConnectionConcurrencyException("The consent was changed by another user or is no longer active.");

        return ToView((await _store.GetConsentAsync(consentId, cancellationToken).ConfigureAwait(false))!);
    }

    public async Task<int> InvalidateAsync(
        Guid connectionId,
        Guid? siteRootKey,
        string reason,
        Guid actorKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        AiConnectionDto? connection = await _store.GetConnectionAsync(connectionId, cancellationToken).ConfigureAwait(false);
        DateTime now = DateTime.UtcNow;
        return await _store.InvalidateConsentsAsync(
                connectionId,
                siteRootKey,
                reason,
                new AiConnectionAuditDto
                {
                    Id = Guid.NewGuid(),
                    OccurredUtc = now,
                    ActorKey = actorKey,
                    Action = AiConnectionAuditAction.ConsentInvalidate,
                    ConnectionId = connectionId,
                    ProviderId = connection?.ProviderId ?? string.Empty,
                    SiteRootKey = siteRootKey ?? ContentStudioPersistenceConstants.InstallationWideSentinel,
                    Detail = $"reason={reason}",
                },
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<bool> HasValidConsentAsync(
        Guid connectionId,
        Guid siteRootKey,
        CancellationToken cancellationToken = default)
    {
        AiConnectionDto? connection = await _store.GetConnectionAsync(connectionId, cancellationToken).ConfigureAwait(false);
        if (connection is null)
            return false;

        AiConsentDto? consent = await _store.GetActiveConsentAsync(connectionId, siteRootKey, cancellationToken)
            .ConfigureAwait(false);
        if (consent is null && siteRootKey != ContentStudioPersistenceConstants.InstallationWideSentinel)
        {
            consent = await _store.GetActiveConsentAsync(
                    connectionId,
                    ContentStudioPersistenceConstants.InstallationWideSentinel,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        if (consent is null)
            return false;

        string? staleReason = null;
        if (!string.Equals(consent.PolicyVersion, CurrentPolicyVersion, StringComparison.Ordinal))
            staleReason = AiConsentInvalidationReason.PolicyVersionChanged;
        else if (!string.Equals(consent.ProviderDestinationHost, connection.EndpointHost, StringComparison.OrdinalIgnoreCase))
            staleReason = AiConsentInvalidationReason.EndpointHostChanged;

        if (staleReason is null)
            return true;

        await InvalidateAsync(connectionId, consent.SiteRootKey, staleReason, Guid.Empty, cancellationToken).ConfigureAwait(false);
        return false;
    }

    private string CurrentPolicyVersion =>
        string.IsNullOrWhiteSpace(_options.CurrentValue.ConsentPolicyVersion)
            ? ContentStudioAiConstants.ConsentPolicyVersion
            : _options.CurrentValue.ConsentPolicyVersion.Trim();

    private static AiConnectionAuditDto Audit(
        string action,
        AiConnectionDto connection,
        Guid siteRootKey,
        Guid actorKey,
        DateTime utc,
        string detail) =>
        new()
        {
            Id = Guid.NewGuid(),
            OccurredUtc = utc,
            ActorKey = actorKey,
            Action = action,
            ConnectionId = connection.Id,
            ProviderId = connection.ProviderId,
            SiteRootKey = siteRootKey,
            Detail = detail.Length <= 1024 ? detail : detail[..1024],
        };

    private static AiConsentView ToView(AiConsentDto dto) =>
        new()
        {
            Id = dto.Id,
            ConnectionId = dto.ConnectionId,
            SiteRootKey = dto.SiteRootKey,
            ProviderDestinationHost = dto.ProviderDestinationHost,
            DataCategories = ParseCategories(dto.DataCategoriesJson),
            PolicyVersion = dto.PolicyVersion,
            AcknowledgedBy = dto.AcknowledgedBy,
            AcknowledgedUtc = dto.AcknowledgedUtc,
            Active = dto.ActiveSlot == ContentStudioPersistenceConstants.ActiveConsentSlot,
            Revoked = dto.Revoked,
            RevokedBy = dto.RevokedBy,
            RevokedUtc = dto.RevokedUtc,
            InvalidatedReason = dto.InvalidatedReason,
            Revision = dto.Revision,
        };

    private static IReadOnlyList<string> ParseCategories(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<string[]>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
