namespace UMBFY.Umbraco.ContentStudio.Requests;

public static class ContentRequestKinds
{
    /// <summary>Suggests better text for the page and its blocks, or for its search and social texts.</summary>
    public const string Improve = "improve";

    /// <summary>Translates the missing and outdated texts.</summary>
    public const string Translate = "translate";
}

/// <summary>What a requested page looks like to the person who asked. Combines the job with its proposal.</summary>
public static class ContentRequestStates
{
    public const string Waiting = "waiting";
    public const string Working = "working";

    /// <summary>The result needs a decision.</summary>
    public const string Ready = "ready";
    public const string Applied = "applied";

    /// <summary>Rejected, or out of date because the page changed.</summary>
    public const string Closed = "closed";
    public const string Failed = "failed";
    public const string Cancelled = "cancelled";
}

/// <summary>Work for one page, or for a page and everything below it. Each page and language becomes one job.</summary>
public class ContentRequest
{
    public string Kind { get; set; } = ContentRequestKinds.Improve;
    public Guid ContentKey { get; set; }
    public bool IncludePagesBelow { get; set; }

    /// <summary>The language to improve, or to translate from.</summary>
    public string? Culture { get; set; }

    /// <summary>The languages to translate into.</summary>
    public IReadOnlyList<string> TargetCultures { get; set; } = [];

    /// <summary>Which texts to improve. One of <see cref="Generation.GenerationWorkspaceOperations"/>.</summary>
    public string Operation { get; set; } = Generation.GenerationWorkspaceOperations.ImproveExisting;

    /// <summary>What the writer should keep in mind. Not used for translations.</summary>
    public string? Instructions { get; set; }
    public Guid ProviderConnectionId { get; set; }

    /// <summary>One of the models that the connection allows. Empty uses the connection's own.</summary>
    public string? ModelId { get; set; }
    public bool HighPriority { get; set; }
}

public sealed class ContentRequestSubmit : ContentRequest
{
    /// <summary>Made by the client, so that a repeated click does not start the work twice.</summary>
    public Guid RequestId { get; set; }
    public string? ConfirmationBound { get; set; }
}

public sealed record ContentRequestItem
{
    public required Guid ContentKey { get; init; }
    public required string PageName { get; init; }
    public required string Culture { get; init; }
    public required int EstimatedUsage { get; init; }

    /// <summary>Why nothing is done for this page, or null when it is included.</summary>
    public string? SkippedReason { get; init; }
}

public sealed record ContentRequestPreview
{
    public required IReadOnlyList<ContentRequestItem> Items { get; init; }
    public required int EstimatedUsage { get; init; }
    public required string ConnectionName { get; init; }
    public required string ConnectionHost { get; init; }
    public required string ModelId { get; init; }

    /// <summary>The connections and models that continue, in this order, when a limit is reached.</summary>
    public required IReadOnlyList<string> ContinuesWith { get; init; }

    /// <summary>True when the brand profile is sent along, so the text sounds like the business.</summary>
    public required bool IncludesBusinessContext { get; init; }

    /// <summary>Empty when there is nothing to do.</summary>
    public required string ConfirmationBound { get; init; }
}

public sealed record ContentRequestResult(int Started, IReadOnlyList<ContentRequestItem> Skipped);

public sealed record ContentRequestView
{
    public required Guid JobId { get; init; }
    public required string Kind { get; init; }
    public required string State { get; init; }
    public required Guid ContentKey { get; init; }
    public required string PageName { get; init; }
    public required string Culture { get; init; }
    public required bool HighPriority { get; init; }

    /// <summary>False when somebody waited for the result on the screen, so no message is needed.</summary>
    public required bool Background { get; init; }

    /// <summary>Cancelled while the AI service was still busy with it.</summary>
    public required bool Stopping { get; init; }
    public required bool Mine { get; init; }
    public required Guid ProposalId { get; init; }
    public string? Message { get; init; }

    /// <summary>The connection and model in use.</summary>
    public required string AiName { get; init; }

    /// <summary>The models whose limit was reached before.</summary>
    public required IReadOnlyList<string> SwitchedFrom { get; init; }
    public required DateTime CreatedUtc { get; init; }
    public DateTime? CompletedUtc { get; init; }
}
