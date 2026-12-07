namespace UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

/// <summary>User-facing purpose match categories. Prefer these over percentage confidence in UI.</summary>
public static class PurposeMatchStrength
{
    public const string StrongMatch = "strong-match";
    public const string PossibleMatch = "possible-match";
    public const string Ambiguous = "ambiguous";
    public const string Unclassified = "unclassified";

    public static string FromConfidence(double confidence, int competingNearTopCount)
    {
        if (competingNearTopCount > 0 && confidence >= 0.35)
            return Ambiguous;

        return confidence switch
        {
            >= 0.7 => StrongMatch,
            >= 0.4 => PossibleMatch,
            >= 0.25 => Ambiguous,
            _ => Unclassified,
        };
    }

    public static string DisplayLabel(string matchStrength) =>
        matchStrength switch
        {
            StrongMatch => "Strong Match",
            PossibleMatch => "Possible Match",
            Ambiguous => "Ambiguous",
            Unclassified => "Unclassified",
            _ => matchStrength,
        };
}
