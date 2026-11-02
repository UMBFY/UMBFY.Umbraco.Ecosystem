using System.Text.Json;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentGuard.Dependencies.References.Json;
using Umbraco.Cms.Core;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.References.Providers;

/// <summary>
/// Conservative fallback for unknown/custom property editors.
/// Emits only High/Authoritative candidates from recognizable Umbraco reference shapes.
/// </summary>
public sealed class GenericJsonReferenceProvider : IContentGuardReferenceProvider
{
    private static readonly HashSet<string> ContentFieldNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "contentKey", "documentKey", "contentUdi", "documentUdi",
    };

    private static readonly HashSet<string> MediaFieldNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "mediaKey", "mediaUdi",
    };

    private static readonly HashSet<string> IgnoredFieldNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "transactionId", "correlationId", "requestId", "sessionId", "traceId",
        "eventId", "messageId", "operationId", "batchId", "jobId", "id",
    };

    private readonly ContentGuardReferenceOptions _options;

    public GenericJsonReferenceProvider(IOptions<ContentGuardReferenceOptions>? options = null)
    {
        _options = options?.Value ?? new ContentGuardReferenceOptions();
    }

    public int Priority => ContentGuardReferencePriorities.GenericJson;
    public string Alias => "UMBFY.ContentGuard.GenericJson";

    public bool CanHandle(PropertyReferenceContext context)
    {
        if (context.RawValue is JsonElement)
            return true;

        if (context.RawValue is string s)
        {
            var t = s.TrimStart();
            return t.StartsWith('{') || t.StartsWith('[');
        }

        return false;
    }

    public ReferenceProviderResult Extract(PropertyReferenceContext context)
    {
        var walk = StructuredJsonWalker.Walk(context.RawValue, _options);
        var candidateLimitHit = false;
        var candidates = new List<ReferenceCandidate>();

        foreach (var node in walk.Nodes)
        {
            if (candidates.Count >= _options.MaxCandidates)
            {
                candidateLimitHit = true;
                break;
            }

            if (node.ValueKind != JsonValueKind.String)
                continue;

            var text = node.Value.GetString();
            if (string.IsNullOrWhiteSpace(text))
                continue;

            if (TryAddUdi(text, node.Path, candidates))
                continue;

            if (node.PropertyName is not null
                && !IgnoredFieldNames.Contains(node.PropertyName)
                && TryAddNamedGuid(node.PropertyName, text, node.Path, candidates))
            {
                continue;
            }
        }

        var safety = walk.SafetyLimitReached || candidateLimitHit;
        if (candidates.Count == 0)
        {
            // Still surface parse/safety diagnostics for empty walks (e.g. malformed JSON).
            if (walk.MalformedValues > 0 || safety)
                return ReferenceProviderResult.Supplemental([], walk.MalformedValues, safety);
            return ReferenceProviderResult.NotHandled;
        }

        return ReferenceProviderResult.Supplemental(candidates, walk.MalformedValues, safety);
    }

    private bool TryAddUdi(string text, string path, List<ReferenceCandidate> candidates)
    {
        if (!text.StartsWith("umb://", StringComparison.OrdinalIgnoreCase))
            return false;

        if (!UdiParser.TryParse(text, out var udi) || udi is not GuidUdi guidUdi || guidUdi.Guid == Guid.Empty)
            return false;

        ReferenceTargetHint hint;
        if (string.Equals(guidUdi.EntityType, Constants.UdiEntityType.Media, StringComparison.OrdinalIgnoreCase))
            hint = ReferenceTargetHint.Media;
        else if (string.Equals(guidUdi.EntityType, Constants.UdiEntityType.Document, StringComparison.OrdinalIgnoreCase)
                 || string.Equals(guidUdi.EntityType, "content", StringComparison.OrdinalIgnoreCase))
            hint = ReferenceTargetHint.Content;
        else
            return true;

        candidates.Add(new ReferenceCandidate(
            text,
            ReferenceIdentityKind.Udi,
            hint,
            path,
            ReferenceConfidence.Authoritative,
            Alias));
        return true;
    }

    private bool TryAddNamedGuid(string propertyName, string text, string path, List<ReferenceCandidate> candidates)
    {
        if (!Guid.TryParse(text, out var key) || key == Guid.Empty)
            return false;

        if (ContentFieldNames.Contains(propertyName))
        {
            candidates.Add(new ReferenceCandidate(
                text,
                ReferenceIdentityKind.Guid,
                ReferenceTargetHint.Content,
                path,
                ReferenceConfidence.High,
                Alias));
            return true;
        }

        if (MediaFieldNames.Contains(propertyName))
        {
            candidates.Add(new ReferenceCandidate(
                text,
                ReferenceIdentityKind.Guid,
                ReferenceTargetHint.Media,
                path,
                ReferenceConfidence.High,
                Alias));
            return true;
        }

        return false;
    }
}
