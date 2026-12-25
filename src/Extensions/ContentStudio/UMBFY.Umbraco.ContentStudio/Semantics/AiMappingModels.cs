using UMBFY.Umbraco.ContentStudio.Discovery.Models;

namespace UMBFY.Umbraco.ContentStudio.Semantics;

public sealed class AiMappingRequest
{
    /// <summary>One page type or block, or null for all of them.</summary>
    public Guid? ContentTypeKey { get; set; }

    /// <summary>The same id finds the same work, so a repeated click does not pay twice.</summary>
    public Guid RequestId { get; set; }
}

/// <summary>
/// Whether AI can help now. OpenTypes counts the page types that have a role nobody decided and a field that could fit
/// it, and the blocks whose purpose is unclear. Reason says why AI cannot be used, and is null when it can. RunningJobId is this person's unfinished job.
/// AlreadyAsked is true when AI looked at the same page types before, and no type has changed since.
/// </summary>
public sealed record AiMappingStatus(int OpenTypes, string? ConnectionName, string? ConnectionHost, string? Reason, Guid? RunningJobId, bool AlreadyAsked);

/// <param name="Role">The role of a page type's field, or <see cref="Health.Models.SemanticRole.ComponentPurpose"/> for a block.</param>
/// <param name="PropertyAlias">The chosen field, or the id of the purpose.</param>
/// <param name="PropertyName">The name to show.</param>
public sealed record AiMappingChoice(string Role, string PropertyAlias, string PropertyName);

public sealed record AiMappingChoices(Guid ContentTypeKey, string ContentTypeName, IReadOnlyList<AiMappingChoice> Chosen);

/// <summary>
/// A job and its result. Types holds only page types and blocks for which AI chose something. Incomplete means that some page types
/// were not reached; asking again continues with them.
/// </summary>
public sealed record AiMappingRun(Guid JobId, string State, string? Message, IReadOnlyList<AiMappingChoices> Types, bool Incomplete);

/// <summary>A role without a decision, and the unused fields that could hold it.</summary>
internal sealed record AiMappingGap(string Role, IReadOnlyList<PropertyCapability> Candidates);

internal sealed record AiMappingType(
    ContentTypeProfile Type, IReadOnlyList<AiMappingGap> Gaps, IReadOnlyDictionary<string, string> InUse);
