namespace UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

/// <summary>How a property participates in future M4 generation / composition (M4.1 is read-only).</summary>
public static class PropertyGenerationClass
{
    public const string AiGeneratable = "ai-generatable";
    public const string DeterministicallyConfigurable = "deterministically-configurable";
    public const string ReferenceSelectionRequired = "reference-selection-required";
    public const string HumanInputRequired = "human-input-required";
    public const string Unsupported = "unsupported";
}

/// <summary>Overall readiness of a component/type for future AI-assisted generation.</summary>
public static class GenerationReadiness
{
    public const string Ready = "ready";
    public const string Partial = "partial";
    public const string NotReady = "not-ready";
    public const string NotApplicable = "not-applicable";
}
