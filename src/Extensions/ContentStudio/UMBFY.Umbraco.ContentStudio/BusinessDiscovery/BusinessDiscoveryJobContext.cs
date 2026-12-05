namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

/// <summary>Bounded metadata persisted on <c>GenerationJobDto.jobContextJson</c>. Never prompts or provider output.</summary>
public sealed class BusinessDiscoveryJobContext
{
    public Guid ProfileId { get; set; }

    public int ProfileRevision { get; set; }

    public Guid[] SourceIds { get; set; } = [];

    public Guid[] ManualSourceIds { get; set; } = [];

    public string[] Scopes { get; set; } = [];

    public bool IncludeCurrentDocuments { get; set; }

    public Dictionary<Guid, string> SourceFingerprints { get; set; } = [];

    public Dictionary<Guid, string> ItemFingerprints { get; set; } = [];

    public Guid[] AuthorizedSourceIds { get; set; } = [];

    public Guid[] AuthorizedItemIds { get; set; } = [];
}