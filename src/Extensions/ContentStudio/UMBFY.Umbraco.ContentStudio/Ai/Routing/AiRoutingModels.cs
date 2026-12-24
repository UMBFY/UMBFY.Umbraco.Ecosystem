using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Ai.Routing;

/// <summary>The kinds of work that can each have their own AI model.</summary>
public static class AiTasks
{
    /// <summary>Plan and write a new page.</summary>
    public const string Page = "page";
    public const string Improve = "improve";
    public const string Translate = "translate";
    public const string Picture = "picture";

    public static readonly IReadOnlyList<string> All = [Page, Improve, Translate, Picture];
}

public sealed record AiModelChoice(Guid ConnectionId, string ModelId);

/// <summary>One model that a person can choose for a job.</summary>
public sealed record AiModelOption
{
    public required Guid ConnectionId { get; init; }
    public required string ConnectionName { get; init; }
    public required string Host { get; init; }
    public required string ModelId { get; init; }

    /// <summary>True when it makes pictures, false when it writes text.</summary>
    public required bool Picture { get; init; }

    /// <summary>False for a personal connection: only its owner can use it, so it cannot be a default.</summary>
    public required bool Shared { get; init; }
}

public static class AiChoicesBlockers
{
    public const string NoConnection = "no-connection";
    public const string Consent = "consent";
}

public sealed record AiChoicesView
{
    public required IReadOnlyList<AiModelOption> Options { get; init; }

    /// <summary>
    /// For each of <see cref="AiTasks"/> the models in the order in which they are used. The first one is the default, the
    /// others continue when a limit is reached. Empty means that nobody chose: the first option is used.
    /// </summary>
    public required IReadOnlyDictionary<string, IReadOnlyList<AiModelChoice>> Tasks { get; init; }
    public required int Revision { get; init; }

    /// <summary>For each task the model that a form starts with, or null when there is none to choose.</summary>
    public required IReadOnlyDictionary<string, AiModelChoice?> Defaults { get; init; }

    /// <summary>Why there is no text model to choose from, or null. One of <see cref="AiChoicesBlockers"/>.</summary>
    public string? Blocked { get; init; }
}

public sealed class AiDefaultsWriteRequest
{
    public Guid SiteRootKey { get; set; }
    public Dictionary<string, List<AiModelChoice>> Tasks { get; set; } = [];
    public int ExpectedRevision { get; set; }
}

/// <summary>An installed AI package.</summary>
public sealed record AiConnectorView(string ProviderId, string DisplayName, string? Description, bool Enabled, int Connections);

/// <summary>The connection as the job uses it, and the models that may continue.</summary>
public sealed record AiRoute(AiConnectionDto Connection, GenerationJobRoute Job)
{
    public IReadOnlyList<string> NextNames => [.. Job.Next.Select(s => s.Name)];

    /// <summary>Changes when any model in the route changes. Part of what a person confirms.</summary>
    public string NextFingerprint => string.Join('|', Job.Next.Select(s => s.Fingerprint));
}
