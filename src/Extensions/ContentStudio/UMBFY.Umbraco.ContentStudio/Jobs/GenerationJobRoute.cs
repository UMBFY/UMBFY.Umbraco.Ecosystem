using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Jobs;

/// <summary>
/// One AI model that a job may use, frozen when somebody confirmed the job. <c>Name</c> is what people see: the connection and
/// the model.
/// </summary>
public sealed record GenerationJobRouteStep(Guid ConnectionId, string ProviderId, string ModelId, string Fingerprint, string Name);

/// <summary>
/// What a job does when the limit or the credit of its AI service is used up: it continues with the next model that an
/// administrator chose. It never uses a connection that is not in this list.
/// </summary>
public sealed record GenerationJobRoute(GenerationJobRouteStep Current, IReadOnlyList<GenerationJobRouteStep> Next)
{
    /// <summary>The names of the models whose limit was reached.</summary>
    public IReadOnlyList<string> Left { get; init; } = [];

    /// <summary>What the person asked for. Null as long as the job uses it.</summary>
    public GenerationJobRouteStep? Requested { get; init; }

    internal string Serialize() => JsonSerializer.Serialize(this);

    internal static GenerationJobRoute? Read(GenerationJobDto job)
    {
        if (string.IsNullOrEmpty(job.AiRouteJson))
            return null;
        try
        {
            return JsonSerializer.Deserialize<GenerationJobRoute>(job.AiRouteJson);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal static bool CanSwitch(GenerationJobDto job) => Read(job) is { Next.Count: > 0 };

    /// <summary>The connection and model the person asked for, also after a switch.</summary>
    internal static (Guid ConnectionId, string ProviderId, string ModelId) RequestedBy(GenerationJobDto job) =>
        Read(job)?.Requested is { } asked
            ? (asked.ConnectionId, asked.ProviderId, asked.ModelId)
            : (job.ProviderConnectionId, job.ProviderId, job.ModelId);

    /// <summary>The configuration that was confirmed for the model in use. After a switch the job context still has the first one.</summary>
    internal static string? Fingerprint(GenerationJobDto job, string? confirmed) =>
        Read(job) is { Requested: not null } route ? route.Current.Fingerprint : confirmed;

    /// <summary>Points the job to the next model. False when there is none.</summary>
    internal static bool TryMoveOn(GenerationJobDto job)
    {
        if (Read(job) is not { Next.Count: > 0 } route)
            return false;
        GenerationJobRouteStep next = route.Next[0];
        job.AiRouteJson = new GenerationJobRoute(next, [.. route.Next.Skip(1)])
        {
            Left = [.. route.Left, route.Current.Name],
            Requested = route.Requested ?? route.Current,
        }.Serialize();
        job.ProviderConnectionId = next.ConnectionId;
        job.ProviderId = next.ProviderId;
        job.ModelId = next.ModelId;
        return true;
    }
}
