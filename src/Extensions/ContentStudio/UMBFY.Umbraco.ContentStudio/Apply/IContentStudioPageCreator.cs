using System.Text.Json.Nodes;

namespace UMBFY.Umbraco.ContentStudio.Apply;

public sealed record ContentStudioPropertyValue(string Alias, bool VariesByCulture, JsonNode Value);

public sealed record ContentStudioPageCreateModel
{
    /// <summary>Chosen by the caller, so a repeated request finds the page instead of creating a second one.</summary>
    public required Guid Key { get; init; }
    public required Guid ParentKey { get; init; }
    public required Guid DocumentTypeKey { get; init; }
    public required string Name { get; init; }
    public required string Culture { get; init; }
    public required IReadOnlyList<ContentStudioPropertyValue> Values { get; init; }
}

public sealed record ContentStudioPageCreateResult
{
    public required bool Success { get; init; }
    public string? FailureMessage { get; init; }

    /// <summary>Aliases Umbraco reports as invalid or empty. The draft is saved; publishing needs them completed.</summary>
    public IReadOnlyList<string> IncompleteFields { get; init; } = [];
}

/// <summary>Creates one unpublished document through Umbraco's own editing service. Never publishes.</summary>
public interface IContentStudioPageCreator
{
    /// <summary>Whether the document type has language variants, and so whether block values need a culture.</summary>
    bool VariesByCulture(Guid documentTypeKey);

    Task<ContentStudioPageCreateResult> CreateDraftAsync(
        ContentStudioPageCreateModel page,
        Guid userKey,
        CancellationToken cancellationToken = default);
}
