using System.Text.Json.Serialization;
using UMBFY.Umbraco.ContentStudio.PageContent;

namespace UMBFY.Umbraco.ContentStudio.Translation;

public class TranslationRequest
{
    public Guid SiteRootKey { get; set; }
    public Guid ContentKey { get; set; }
    public string SourceCulture { get; set; } = string.Empty;
    public string TargetCulture { get; set; } = string.Empty;
    public Guid ProviderConnectionId { get; set; }

    /// <summary>One of the models that the connection allows. Empty uses the connection's own.</summary>
    public string? ModelId { get; set; }

    /// <summary>False translates only texts that are missing or whose original changed. True translates everything again.</summary>
    public bool ReplaceExisting { get; set; }

    /// <summary>Set by the server only: improve the texts in <see cref="SourceCulture"/> instead of translating them.</summary>
    internal PageImprovement? Improvement { get; set; }
}

/// <summary>What better text should achieve.</summary>
/// <param name="Operation">A <see cref="Generation.GenerationWorkspaceOperations"/> value.</param>
/// <param name="Instructions">What the editor asked for, in their own words.</param>
internal sealed record PageImprovement(string Operation, string? Instructions);

public sealed class TranslationStartRequest : TranslationRequest
{
    public string? ConfirmationBound { get; set; }
    public string? IdempotencyKey { get; set; }

    /// <summary>Set by the server only.</summary>
    internal int Priority { get; set; } = Jobs.GenerationJobPriorities.Interactive;
}

public sealed class TranslationApplyRequest
{
    public int ExpectedRevision { get; set; }
    public IReadOnlyList<string> AcceptedTextIds { get; set; } = [];
}

public static class TranslationTextStates
{
    /// <summary>The target language has no text yet.</summary>
    public const string Missing = "missing";

    /// <summary>The original changed after the last translation made here.</summary>
    public const string Outdated = "outdated";

    /// <summary>The target language already has a text.</summary>
    public const string Existing = "existing";
}

public static class TranslationSkipReasons
{
    /// <summary>One value for every language. The site's content type decides this.</summary>
    public const string Shared = "shared";

    /// <summary>Copied to the new language unchanged: pictures, links, choices and custom editors.</summary>
    public const string Copied = "copied";

    /// <summary>The target language has blocks that the original does not, so it is left alone.</summary>
    public const string OwnBlocks = "own-blocks";

    /// <summary>The stored value could not be read safely.</summary>
    public const string Unreadable = "unreadable";
}

/// <summary>One text of the page in both languages, or before and after an improvement.</summary>
public sealed record TranslationText
{
    /// <summary>A <see cref="Kind"/> for a list with one text per line.</summary>
    public const string LinesKind = "lines";

    public required string Id { get; init; }
    public required string GroupId { get; init; }
    public required string GroupName { get; init; }
    public required string Name { get; init; }

    /// <summary>The <see cref="Discovery.Models.PropertyEditorKind"/> of the field.</summary>
    public required string Kind { get; init; }

    /// <summary>The mapped role, such as the search title, when there is one.</summary>
    public string? Role { get; init; }
    public int? MaxChars { get; init; }

    /// <summary>What the website's owner wrote about this field. Used for the AI call and not stored.</summary>
    [JsonIgnore]
    public string? Help { get; init; }
    public required string Source { get; init; }

    /// <summary>What the target language had when this was read.</summary>
    public string Existing { get; init; } = string.Empty;
    public string Translation { get; init; } = string.Empty;

    /// <summary>Improvements only: every language shows this text.</summary>
    public bool Shared { get; init; }
    public string? FailureMessage { get; init; }
    public IReadOnlyList<PageQualityFinding> Findings { get; init; } = [];
}

public sealed record TranslationSkipped(string GroupName, string Name, string Reason);

public sealed record TranslationPreview
{
    public required string PageName { get; init; }
    public required int TextsToTranslate { get; init; }
    public required int MissingTexts { get; init; }
    public required int OutdatedTexts { get; init; }
    public required int ExistingTexts { get; init; }
    public required IReadOnlyList<TranslationSkipped> Skipped { get; init; }
    public required int EstimatedUsage { get; init; }

    /// <summary>Improvements only: the brand profile is sent along.</summary>
    public bool IncludesBusinessContext { get; init; }
    /// <summary>The connections and models that continue, in this order, when a limit is reached.</summary>
    public required IReadOnlyList<string> ContinuesWith { get; init; }
    public required string ConfirmationBound { get; init; }
    public required DateTime ExpiresUtc { get; init; }
}

public sealed record TranslationView
{
    public required Guid JobId { get; init; }
    public required Guid ProposalId { get; init; }
    public required int ProposalRevision { get; init; }
    public required string State { get; init; }
    public required Guid ContentKey { get; init; }
    public required string SourceCulture { get; init; }
    public required string TargetCulture { get; init; }

    /// <summary>True for better text in the same language, false for a translation.</summary>
    public bool Improvement { get; init; }
    public required IReadOnlyList<TranslationText> Texts { get; init; }

    /// <summary>Texts whose original or existing translation changed after this translation was made. They cannot be applied.</summary>
    public required IReadOnlyList<string> ChangedTextIds { get; init; }
    public required IReadOnlyList<string> AppliedTextIds { get; init; }
}
