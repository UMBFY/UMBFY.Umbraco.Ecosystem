namespace UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;

/// <summary>Foundation result model for Source → Target comparison.</summary>
public sealed class EnvironmentComparisonResult
{
    public EnvironmentComparisonResult(
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        DateTimeOffset comparedUtc,
        IEnumerable<EnvironmentDifference> differences)
    {
        if (sourceEnvironmentId == Guid.Empty)
        {
            throw new ArgumentException("Source environment identity must be a non-empty GUID.", nameof(sourceEnvironmentId));
        }

        if (targetEnvironmentId == Guid.Empty)
        {
            throw new ArgumentException("Target environment identity must be a non-empty GUID.", nameof(targetEnvironmentId));
        }

        SourceEnvironmentId = sourceEnvironmentId;
        TargetEnvironmentId = targetEnvironmentId;
        ComparedUtc = comparedUtc;
        Differences = (differences ?? throw new ArgumentNullException(nameof(differences))).ToArray();
    }

    public Guid SourceEnvironmentId { get; }

    public Guid TargetEnvironmentId { get; }

    public DateTimeOffset ComparedUtc { get; }

    public IReadOnlyList<EnvironmentDifference> Differences { get; }
}
