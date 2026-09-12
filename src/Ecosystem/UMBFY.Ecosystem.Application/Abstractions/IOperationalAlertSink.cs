using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Application.Abstractions;

public sealed class OperationalAlert
{
    public required string DedupeKey { get; init; }

    public required string Title { get; init; }

    public string? Detail { get; init; }

    public OperationalAlertSeverity Severity { get; init; }

    public OperationalErrorCategory Category { get; init; }

    public string? CorrelationId { get; init; }

    public DateTimeOffset OccurredUtc { get; init; } = DateTimeOffset.UtcNow;
}

public interface IOperationalAlertSink
{
    Task RaiseAsync(OperationalAlert alert, CancellationToken cancellationToken = default);

    Task ResolveAsync(string dedupeKey, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OperationalAlertStateDto>> ListActiveAsync(CancellationToken cancellationToken = default);
}

public sealed class OperationalAlertStateDto
{
    public required string DedupeKey { get; init; }

    public required string Title { get; init; }

    public string? Detail { get; init; }

    public required string Severity { get; init; }

    public required string Category { get; init; }

    public int Count { get; init; }

    public DateTimeOffset FirstSeenUtc { get; init; }

    public DateTimeOffset LastSeenUtc { get; init; }

    public bool Resolved { get; init; }
}
