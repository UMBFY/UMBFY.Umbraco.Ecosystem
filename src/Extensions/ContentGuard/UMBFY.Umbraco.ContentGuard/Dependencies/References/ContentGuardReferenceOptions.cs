namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

public sealed class ContentGuardReferenceOptions
{
    public const string SectionName = "UMBFY:ContentGuard:References";

    public int MaxDepth { get; set; } = 12;
    public int MaxNodes { get; set; } = 2_000;
    public int MaxCandidates { get; set; } = 200;
    public int MaxValueLength { get; set; } = 512_000;
    public ReferenceConfidence MinimumConfidence { get; set; } = ReferenceConfidence.High;
}
