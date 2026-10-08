using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;

/// <summary>Explainable semantic field difference within a Modified (or diagnostic) item.</summary>
public sealed class FieldDifference
{
    public FieldDifference(
        string path,
        FieldChangeType changeType,
        string? sourceValue,
        string? targetValue)
    {
        Path = Ensure.NotEmpty(path, nameof(path));
        ChangeType = changeType;
        SourceValue = sourceValue;
        TargetValue = targetValue;
    }

    /// <summary>Dot/bracket path into canonical JSON, e.g. <c>properties.title.mandatory</c>.</summary>
    public string Path { get; }

    public FieldChangeType ChangeType { get; }

    public string? SourceValue { get; }

    public string? TargetValue { get; }
}
