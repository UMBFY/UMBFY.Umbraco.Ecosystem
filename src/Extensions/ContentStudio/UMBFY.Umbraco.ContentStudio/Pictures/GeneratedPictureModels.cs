using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Ai.Routing;

namespace UMBFY.Umbraco.ContentStudio.Pictures;

internal sealed record PictureJobContext(
    Guid PlanProposalId,
    string SectionId,
    string Slot,
    string Description,
    AiImageShape Shape,
    string ConnectionFingerprint);

public sealed class GeneratePictureRequest
{
    public const int MinDescriptionLength = 10;
    public const int MaxDescriptionLength = 1_000;

    public string SectionId { get; set; } = string.Empty;
    public string Slot { get; set; } = string.Empty;

    /// <summary>What the picture should show. This is the only thing sent to the AI service besides fixed rules.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>The AI connection and one of its picture models. Empty uses what an administrator chose for pictures.</summary>
    public Guid ProviderConnectionId { get; set; }

    public string? ModelId { get; set; }

    public string? IdempotencyKey { get; set; }
}

public sealed record GeneratedPicturesView
{
    /// <summary>False when there is no picture model that this person can use.</summary>
    public bool Available => Options.Count > 0;

    /// <summary>The picture models to choose from, the suggested one first.</summary>
    public required IReadOnlyList<AiModelOption> Options { get; init; }

    /// <summary>What an administrator chose for pictures, in the order in which the models continue.</summary>
    public IReadOnlyList<AiModelChoice> Order { get; init; } = [];

    /// <summary>Pictures waiting for approval, newest first.</summary>
    public required IReadOnlyList<GeneratedPictureView> Pictures { get; init; }
}

/// <remarks>The id is that of the job that made it. <c>CanApprove</c> is false when another person must approve it.</remarks>
public sealed record GeneratedPictureView(Guid Id, string SectionId, string Slot, string Description, bool CanApprove);

public sealed record GeneratedPictureFile(byte[] Content, string MediaType);

/// <summary>The media item an approved picture became.</summary>
public sealed record ApprovedPictureView(Guid MediaKey, string Description);
