namespace UMBFY.Umbraco.ContentStudio.PageContent;

public static class PageSectionStates
{
    public const string Written = "written";

    /// <summary>The block has no field this package can write, for example a layout or an image block.</summary>
    public const string NoText = "no-text";

    /// <summary>Writing failed after all attempts. The section is reported and is not added to the page.</summary>
    public const string Failed = "failed";
}

/// <summary>What an editor still has to supply. Content Studio reports these and never invents a value.</summary>
public static class PageContentGapKinds
{
    public const string Image = "image";
    public const string Link = "link";
    public const string ContentReference = "content-reference";
    public const string CustomEditor = "custom-editor";
    public const string Value = "value";
}

public sealed record PageContentGap(string Kind, string PropertyAlias, string PropertyName, bool Mandatory);

/// <summary>A field the AI may write. <see cref="Key"/> is the name used in the model's JSON.</summary>
public sealed record PageContentField
{
    public required string Key { get; init; }
    public required string Alias { get; init; }
    public required string Name { get; init; }

    /// <summary>What the website's owner wrote about this field.</summary>
    public string? Help { get; init; }
    public required string Kind { get; init; }
    public string? Role { get; init; }
    public bool Mandatory { get; init; }
    public bool VariesByCulture { get; init; }
    public int MaxChars { get; init; }
    public string? ValidationRegExp { get; init; }
    public IReadOnlyList<string> AllowedValues { get; init; } = [];

    /// <summary>Lists of blocks: the element type its items use, and that element's own fields.</summary>
    public Guid ItemElementTypeKey { get; init; }
    public Guid? ItemSettingsElementTypeKey { get; init; }
    public bool ItemVariesByCulture { get; init; }

    /// <summary>Set when the items stand in a Block Grid instead of a Block List.</summary>
    public Guid? ItemGridDataTypeKey { get; init; }
    public int MinItems { get; init; }
    public int MaxItems { get; init; }
    public IReadOnlyList<PageContentField> ItemFields { get; init; } = [];
    public IReadOnlyList<PageContentPicture> ItemPictures { get; init; } = [];
    public IReadOnlyList<PageContentLink> ItemLinks { get; init; } = [];
}

public sealed record PageContentFieldPlan(
    IReadOnlyList<PageContentField> Fields,
    IReadOnlyList<PageContentGap> Gaps,
    IReadOnlyList<PageContentPicture> Pictures)
{
    /// <summary>The links a reviewer can fill.</summary>
    public IReadOnlyList<PageContentLink> Links { get; init; } = [];
}

/// <summary>A validated value. Exactly one of <see cref="Text"/> and <see cref="Items"/> is used.</summary>
public sealed record PageContentValue
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public required string Kind { get; init; }
    public string Text { get; init; } = string.Empty;
    public IReadOnlyList<PageContentItem> Items { get; init; } = [];
}

public sealed record PageContentItem(IReadOnlyList<PageContentValue> Values);

/// <summary>The written content of one planned section, or of the page's own fields.</summary>
public sealed record PageContentSection
{
    public const string PageFieldsId = "$page";

    public required string SectionId { get; init; }
    public required string Name { get; init; }
    public string Purpose { get; init; } = string.Empty;
    public string? ParentSectionId { get; init; }
    public required string State { get; init; }
    public string? FailureMessage { get; init; }
    public IReadOnlyList<PageContentValue> Values { get; init; } = [];
    public IReadOnlyList<PageContentGap> Gaps { get; init; } = [];

    /// <summary>
    /// What each picture could show and the words each link could have, by slot (see <see cref="PagePictures"/>). Advice for a
    /// person; never stored on the page by itself.
    /// </summary>
    public IReadOnlyDictionary<string, string> PictureIdeas { get; init; } = new Dictionary<string, string>();

    /// <summary>Numbers and links that were not in the supplied information. Found while writing, when the sources are known.</summary>
    public IReadOnlyList<string> UnverifiedFacts { get; init; } = [];
}

public class PageContentRequest
{
    public Guid PlanProposalId { get; set; }
    public int ExpectedPlanRevision { get; set; }
}

public sealed class PageContentStartRequest : PageContentRequest
{
    public string? IdempotencyKey { get; set; }
    public string? ConfirmationBound { get; set; }
}

public sealed class PageContentRewriteRequest
{
    public const int MaxInstructionLength = 1_000;

    public int ExpectedRevision { get; set; }

    /// <summary>Optional. What the reviewer wants changed, in their own words.</summary>
    public string? Instruction { get; set; }

    public string? IdempotencyKey { get; set; }
}

public sealed class PageContentCreateDraftRequest
{
    public int ExpectedRevision { get; set; }

    /// <summary>The sections the reviewer accepted. A section whose parent is left out is left out too.</summary>
    public IReadOnlyList<string> AcceptedSectionIds { get; set; } = [];

    /// <summary>The pictures the reviewer chose. A picture field that is not listed stays empty.</summary>
    public IReadOnlyList<PageContentPictureChoice> Pictures { get; set; } = [];

    /// <summary>The links the reviewer chose. A link field that is not listed stays empty.</summary>
    public IReadOnlyList<PageContentLinkChoice> Links { get; set; } = [];
}

public sealed class PageContentView
{
    public required Guid JobId { get; init; }
    public required Guid ProposalId { get; init; }
    public required Guid PlanProposalId { get; init; }
    public required int ProposalRevision { get; init; }
    public required string State { get; init; }
    public required string PageName { get; init; }
    public required IReadOnlyList<PageContentSection> Sections { get; init; }

    /// <summary>What the reviewer should look at before creating the page.</summary>
    public IReadOnlyList<PageQualityFinding> Findings { get; init; } = [];

    /// <summary>The sections on the created page. Empty until it exists.</summary>
    public IReadOnlyList<string> AcceptedSectionIds { get; init; } = [];

    /// <summary>Set once the draft page exists.</summary>
    public Guid? CreatedDocumentKey { get; init; }

    /// <summary>Fields Umbraco says must be completed before the page can be published.</summary>
    public IReadOnlyList<string> IncompleteFields { get; init; } = [];
}
