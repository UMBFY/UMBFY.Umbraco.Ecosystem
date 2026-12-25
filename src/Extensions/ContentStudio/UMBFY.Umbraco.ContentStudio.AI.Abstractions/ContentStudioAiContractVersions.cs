namespace UMBFY.Umbraco.ContentStudio.AI.Abstractions;

/// <summary>Contract compatibility for Content Studio AI providers. Additive within a major version.</summary>
public static class ContentStudioAiContractVersions
{
    /// <summary>Major.minor of the Abstractions package surface that providers must declare compatibility with.</summary>
    public const string Current = "1.3";

    public const int CurrentMajor = 1;
    public const int CurrentMinor = 3;
}
