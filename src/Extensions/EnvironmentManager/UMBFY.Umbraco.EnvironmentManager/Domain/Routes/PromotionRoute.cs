namespace UMBFY.Umbraco.EnvironmentManager.Domain.Routes;

/// <summary>Configured allowed promotion path from source to target environment.</summary>
public sealed class PromotionRoute
{
    public PromotionRoute(
        Guid id,
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        bool isEnabled,
        DateTimeOffset createdUtc,
        string? createdBy = null)
    {
        if (sourceEnvironmentId == targetEnvironmentId)
        {
            throw new ArgumentException("Source and target environments must differ.", nameof(targetEnvironmentId));
        }

        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        SourceEnvironmentId = sourceEnvironmentId;
        TargetEnvironmentId = targetEnvironmentId;
        IsEnabled = isEnabled;
        CreatedUtc = createdUtc;
        CreatedBy = string.IsNullOrWhiteSpace(createdBy) ? null : createdBy.Trim();
    }

    public Guid Id { get; }
    public Guid SourceEnvironmentId { get; }
    public Guid TargetEnvironmentId { get; }
    public bool IsEnabled { get; }
    public DateTimeOffset CreatedUtc { get; }
    public string? CreatedBy { get; }

    public PromotionRoute WithEnabled(bool isEnabled) =>
        new(Id, SourceEnvironmentId, TargetEnvironmentId, isEnabled, CreatedUtc, CreatedBy);
}
