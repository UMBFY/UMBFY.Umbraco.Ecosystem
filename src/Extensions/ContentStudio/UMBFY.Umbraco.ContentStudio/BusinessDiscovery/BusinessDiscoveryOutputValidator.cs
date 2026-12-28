using System.Text.Json;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.ContentStudio.Persistence;

namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

public sealed class BusinessDiscoveryValidationResult
{
    public required bool Accepted { get; init; }
    public string? FailureReason { get; init; }
    public IReadOnlyList<BusinessDiscoveryValidatedSuggestion>? Suggestions { get; init; }
}

public sealed class BusinessDiscoveryValidatedSuggestion
{
    public required string FieldPath { get; init; }
    public required string OperationType { get; init; }
    public required string ProposedValue { get; init; }
    public required string EvidenceClass { get; init; }
    public required string Reason { get; init; }
    public required IReadOnlyList<Guid> SourceIds { get; init; }
    public required IReadOnlyList<Guid> ItemIds { get; init; }
    public required string ValidationStatus { get; init; }
}

public static class BusinessDiscoveryOutputValidator
{
    private static readonly JsonDocumentOptions JsonOptions = new()
    {
        AllowTrailingCommas = false,
        CommentHandling = JsonCommentHandling.Disallow,
    };

    private static readonly Regex ConfidencePercent =
        new(@"\b\d{1,3}\s*%\s*(accuracy|confidence|certain)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex EmailRegex =
        new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant);

    private static readonly Regex UrlRegex =
        new(@"^https?://", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static BusinessDiscoveryValidationResult Validate(
        string? outputJson,
        IReadOnlySet<string> allowedFieldPaths,
        IReadOnlySet<Guid> transmittedSourceIds,
        IReadOnlySet<Guid> transmittedItemIds,
        IReadOnlyDictionary<Guid, Guid> itemToSourceMap,
        bool missingInformationScopeRequested)
    {
        if (string.IsNullOrWhiteSpace(outputJson))
            return Fail("Provider returned empty structured output.");

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(outputJson, JsonOptions);
        }
        catch (JsonException)
        {
            return Fail("Provider output was not valid JSON.");
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return Fail("Provider output root must be a JSON object.");
            if (!document.RootElement.TryGetProperty("suggestions", out JsonElement suggestions)
                || suggestions.ValueKind != JsonValueKind.Array)
            {
                return Fail("Provider output must contain a suggestions array.");
            }

            if (suggestions.GetArrayLength() > ContentStudioPersistenceConstants.MaxBusinessDiscoveryItems)
                return Fail("Too many suggestions.");

            // One wrong suggestion says nothing about the others: leave it out and keep the rest.
            // Nothing that breaks a rule ever gets through; when nothing is left, the whole answer is refused.
            string? firstDropped = null;
            var results = new List<BusinessDiscoveryValidatedSuggestion>();
            var contradicted = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonElement element in suggestions.EnumerateArray())
            {
                (BusinessDiscoveryValidatedSuggestion? suggestion, string? dropped) = Check(
                    element, allowedFieldPaths, transmittedSourceIds, transmittedItemIds, itemToSourceMap, missingInformationScopeRequested);
                if (suggestion is null)
                {
                    firstDropped ??= dropped;
                    continue;
                }

                int earlier = results.FindIndex(r => string.Equals(r.FieldPath, suggestion.FieldPath, StringComparison.Ordinal));
                if (contradicted.Contains(suggestion.FieldPath))
                    continue;
                if (earlier < 0)
                {
                    results.Add(suggestion);
                }
                else if (Combine(results[earlier], suggestion) is { } combined)
                {
                    results[earlier] = combined;
                }
                else
                {
                    // Two different answers for one field: neither is more right than the other.
                    results.RemoveAt(earlier);
                    contradicted.Add(suggestion.FieldPath);
                    firstDropped ??= $"Duplicate fieldPath '{suggestion.FieldPath}'.";
                }
            }

            return results.Count == 0 && firstDropped is not null
                ? Fail(firstDropped)
                : new BusinessDiscoveryValidationResult { Accepted = true, Suggestions = results };
        }
    }

    /// <summary>
    /// Services often send a list as one suggestion per line. Those belong together. The result is only as certain as its
    /// least certain line. Null when the two contradict each other.
    /// </summary>
    private static BusinessDiscoveryValidatedSuggestion? Combine(
        BusinessDiscoveryValidatedSuggestion first,
        BusinessDiscoveryValidatedSuggestion second)
    {
        if (first.ProposedValue.Length == 0 || second.ProposedValue.Length == 0)
            return null;
        if (!BusinessDiscoveryFieldCatalog.TryGet(first.FieldPath, out BusinessDiscoveryFieldDefinition? field) || !field.AllowsAppend)
            return null;

        BusinessDiscoveryValidatedSuggestion weakest =
            string.Equals(first.EvidenceClass, BusinessDiscoveryEvidenceClass.SourceSupported, StringComparison.Ordinal) ? second : first;
        const StringSplitOptions Split = StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries;
        return new BusinessDiscoveryValidatedSuggestion
        {
            FieldPath = first.FieldPath,
            OperationType = BusinessDiscoveryOperationTypes.Append,
            ProposedValue = string.Join(
                '\n',
                first.ProposedValue.Split('\n', Split).Union(second.ProposedValue.Split('\n', Split), StringComparer.Ordinal)),
            EvidenceClass = weakest.EvidenceClass,
            Reason = weakest.Reason,
            SourceIds = first.SourceIds.Union(second.SourceIds).Take(ContentStudioPersistenceConstants.MaxDiscoveryEvidenceIds).ToArray(),
            ItemIds = first.ItemIds.Union(second.ItemIds).Take(ContentStudioPersistenceConstants.MaxDiscoveryEvidenceIds).ToArray(),
            ValidationStatus = weakest.ValidationStatus,
        };
    }

    private static (BusinessDiscoveryValidatedSuggestion? Suggestion, string? Dropped) Check(
        JsonElement element,
        IReadOnlySet<string> allowedFieldPaths,
        IReadOnlySet<Guid> transmittedSourceIds,
        IReadOnlySet<Guid> transmittedItemIds,
        IReadOnlyDictionary<Guid, Guid> itemToSourceMap,
        bool missingInformationScopeRequested)
    {
        static (BusinessDiscoveryValidatedSuggestion?, string?) Drop(string reason) => (null, reason);

        if (element.ValueKind != JsonValueKind.Object)
            return Drop("Each suggestion must be an object.");

        string fieldPath = GetString(element, "fieldPath");
        if (fieldPath.Length == 0 || fieldPath.Length > ContentStudioPersistenceConstants.MaxDiscoveryFieldPathLength)
            return Drop("Invalid fieldPath.");
        if (!allowedFieldPaths.Contains(fieldPath))
            return Drop($"fieldPath '{fieldPath}' is outside the requested scopes.");

        string operationType = GetString(element, "operationType");
        if (!BusinessDiscoveryOperationTypes.All.Contains(operationType))
            return Drop($"Invalid operationType on '{fieldPath}'.");

        if (!BusinessDiscoveryFieldCatalog.TryGet(fieldPath, out BusinessDiscoveryFieldDefinition? def))
            return Drop($"Unknown catalog entry for '{fieldPath}'.");
        if (operationType == BusinessDiscoveryOperationTypes.Append && !def.AllowsAppend)
            return Drop($"fieldPath '{fieldPath}' does not support append.");

        string evidenceClass = GetString(element, "evidenceClass");
        if (!BusinessDiscoveryEvidenceClass.All.Contains(evidenceClass))
            return Drop($"Invalid evidenceClass on '{fieldPath}'.");

        string proposedValue = GetString(element, "proposedValue");
        string reason = GetString(element, "reason");
        if (reason.Length > ContentStudioPersistenceConstants.MaxDiscoveryReasonLength)
            return Drop($"reason too long on '{fieldPath}'.");
        if (ConfidencePercent.IsMatch(reason) || ConfidencePercent.IsMatch(proposedValue))
            return Drop("Confidence percentages are not allowed.");

        IReadOnlyList<Guid> sourceIds = ParseGuids(element, "knowledgeSourceIds");
        IReadOnlyList<Guid> itemIds = ParseGuids(element, "knowledgeItemIds");
        if (sourceIds.Count > ContentStudioPersistenceConstants.MaxDiscoveryEvidenceIds
            || itemIds.Count > ContentStudioPersistenceConstants.MaxDiscoveryEvidenceIds)
        {
            return Drop("Too many evidence ids on a suggestion.");
        }

        foreach (Guid id in sourceIds)
        {
            if (!transmittedSourceIds.Contains(id))
                return Drop("Suggestion references knowledge that was not included in the transmitted context.");
        }

        foreach (Guid id in itemIds)
        {
            if (!transmittedItemIds.Contains(id))
                return Drop("Suggestion references knowledge that was not included in the transmitted context.");
            if (!itemToSourceMap.TryGetValue(id, out Guid mappedSource))
                return Drop("Suggestion references a knowledge item without a transmitted source mapping.");
            if (sourceIds.Count > 0 && !sourceIds.Contains(mappedSource))
                return Drop("Suggestion cites a knowledge item whose source was not cited.");
        }

        if (string.Equals(evidenceClass, BusinessDiscoveryEvidenceClass.MissingInformation, StringComparison.Ordinal))
        {
            if (!missingInformationScopeRequested && operationType != BusinessDiscoveryOperationTypes.ClearMissing)
                return Drop("MissingInformation outside missing-information scope.");
            if (operationType != BusinessDiscoveryOperationTypes.ClearMissing && proposedValue.Length > 0)
                return Drop("MissingInformation must have an empty proposedValue.");
        }
        else if (operationType == BusinessDiscoveryOperationTypes.ClearMissing)
        {
            if (proposedValue.Length > 0)
                return Drop("clear-missing must have an empty proposedValue.");
        }
        else if (string.Equals(evidenceClass, BusinessDiscoveryEvidenceClass.SourceSupported, StringComparison.Ordinal))
        {
            if (sourceIds.Count == 0 && itemIds.Count == 0)
                return Drop("SourceSupported requires evidence ids.");

            if (IsContactField(fieldPath))
            {
                if (fieldPath.EndsWith(".email", StringComparison.Ordinal)
                    && proposedValue.Length > 0
                    && !EmailRegex.IsMatch(proposedValue))
                {
                    return Drop($"Invalid email on '{fieldPath}'.");
                }

                if (fieldPath.EndsWith(".websiteUrl", StringComparison.Ordinal)
                    && proposedValue.Length > 0
                    && !UrlRegex.IsMatch(proposedValue))
                {
                    return Drop($"Invalid website URL on '{fieldPath}'.");
                }
            }
        }

        string validationStatus = BusinessDiscoveryValidationStatus.Valid;
        if (string.Equals(evidenceClass, BusinessDiscoveryEvidenceClass.Inferred, StringComparison.Ordinal)
            || string.Equals(evidenceClass, BusinessDiscoveryEvidenceClass.ConflictingEvidence, StringComparison.Ordinal))
        {
            validationStatus = BusinessDiscoveryValidationStatus.NeedsReview;
        }

        return (new BusinessDiscoveryValidatedSuggestion
        {
            FieldPath = fieldPath,
            OperationType = operationType,
            ProposedValue = proposedValue,
            EvidenceClass = evidenceClass,
            Reason = reason,
            SourceIds = sourceIds,
            ItemIds = itemIds,
            ValidationStatus = validationStatus,
        }, null);
    }

    private static bool IsContactField(string fieldPath) =>
        fieldPath.StartsWith("business.company.contact.", StringComparison.Ordinal);

    private static string GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    private static IReadOnlyList<Guid> ParseGuids(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out JsonElement array) || array.ValueKind != JsonValueKind.Array)
            return [];

        var ids = new List<Guid>();
        foreach (JsonElement item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
                continue;
            if (Guid.TryParse(item.GetString(), out Guid id) && id != Guid.Empty)
                ids.Add(id);
        }

        return ids;
    }

    private static BusinessDiscoveryValidationResult Fail(string reason) =>
        new() { Accepted = false, FailureReason = reason };
}