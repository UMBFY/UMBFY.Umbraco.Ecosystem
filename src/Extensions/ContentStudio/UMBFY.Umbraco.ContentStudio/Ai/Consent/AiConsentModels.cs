namespace UMBFY.Umbraco.ContentStudio.Ai.Consent;

/// <summary>Data categories a consent may cover. Editor identity, credentials and user lists are never transmittable.</summary>
public static class AiConsentDataCategory
{
    public const string MappedTextFields = "mapped-text-fields";
    public const string BriefText = "brief-text";
    public const string SemanticGuidance = "semantic-guidance";
    public const string MediaAltTextAndFileNames = "media-alt-text-and-filenames";
    public const string BusinessKnowledgeText = "business-knowledge-text";

    /// <summary>All text of a page, not only its mapped fields. Translation needs it.</summary>
    public const string PageText = "page-text";

    public static IReadOnlyList<string> All { get; } =
        [MappedTextFields, BriefText, SemanticGuidance, MediaAltTextAndFileNames, BusinessKnowledgeText, PageText];
}

public static class AiConsentInvalidationReason
{
    public const string ProviderIdentityChanged = "provider-identity-changed";
    public const string SiteScopeChanged = "site-scope-changed";
    public const string CredentialReplaced = "credential-replaced";
    public const string CredentialRemoved = "credential-removed";
    public const string PolicyVersionChanged = "policy-version-changed";
    public const string EndpointHostChanged = "endpoint-host-changed";
}

public sealed record AiConsentCategoryView(string Id, string Label);

/// <summary>
/// Owner-approved consent wording (<c>docs/packages/ContentStudio/CONSENT-POLICY-v1.md</c>). The text is an architectural
/// statement only; it makes no legal characterisation of UMBFY, the customer or the provider.
/// </summary>
public sealed record AiConsentPolicyView(
    string PolicyVersion,
    string Title,
    IReadOnlyList<string> Paragraphs,
    string Acknowledgement,
    IReadOnlyList<AiConsentCategoryView> DataCategories,
    IReadOnlyList<string> NeverSent);

public sealed class AiConsentView
{
    public required Guid Id { get; init; }

    public required Guid ConnectionId { get; init; }

    public required Guid SiteRootKey { get; init; }

    public required string ProviderDestinationHost { get; init; }

    public required IReadOnlyList<string> DataCategories { get; init; }

    public required string PolicyVersion { get; init; }

    public required Guid AcknowledgedBy { get; init; }

    public required DateTime AcknowledgedUtc { get; init; }

    public required bool Active { get; init; }

    public required bool Revoked { get; init; }

    public Guid? RevokedBy { get; init; }

    public DateTime? RevokedUtc { get; init; }

    public string? InvalidatedReason { get; init; }

    public required int Revision { get; init; }
}

public sealed class AiConsentGrantRequest
{
    public Guid ConnectionId { get; set; }

    /// <summary><see cref="Guid.Empty"/> = installation-wide consent for this connection.</summary>
    public Guid SiteRootKey { get; set; }

    public List<string>? DataCategories { get; set; }

    /// <summary>Must equal the current policy version the user was shown.</summary>
    public string? PolicyVersion { get; set; }

    /// <summary>Explicit acknowledgement of the policy text. Consent is never inferred.</summary>
    public bool Acknowledged { get; set; }
}
