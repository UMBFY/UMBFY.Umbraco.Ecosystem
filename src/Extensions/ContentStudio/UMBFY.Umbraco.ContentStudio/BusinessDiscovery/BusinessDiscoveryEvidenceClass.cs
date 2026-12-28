namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

public static class BusinessDiscoveryEvidenceClass
{
    public const string SourceSupported = "SourceSupported";
    public const string Inferred = "Inferred";
    public const string ConflictingEvidence = "ConflictingEvidence";
    public const string MissingInformation = "MissingInformation";
    public const string UserSupplied = "UserSupplied";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        SourceSupported,
        Inferred,
        ConflictingEvidence,
        MissingInformation,
        UserSupplied,
    };
}