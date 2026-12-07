namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Resolves optional <c>{token.id}</c> references within extension values and detects cycles.
/// </summary>
public static class TokenReferenceResolver
{
    public static IReadOnlyDictionary<string, string> Resolve(
        IReadOnlyDictionary<string, string> tokens,
        out IReadOnlyList<string> errors)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        List<string> localErrors = [];
        Dictionary<string, string> resolved = new(StringComparer.Ordinal);

        foreach (string key in tokens.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            HashSet<string> visiting = new(StringComparer.Ordinal);
            resolved[key] = ResolveOne(key, tokens, resolved, visiting, localErrors);
        }

        errors = localErrors;
        return resolved;
    }

    private static string ResolveOne(
        string key,
        IReadOnlyDictionary<string, string> source,
        Dictionary<string, string> cache,
        HashSet<string> visiting,
        List<string> errors)
    {
        if (cache.TryGetValue(key, out string? cached))
        {
            return cached;
        }

        if (!source.TryGetValue(key, out string? raw) || string.IsNullOrWhiteSpace(raw))
        {
            errors.Add($"Missing token '{key}'.");
            return string.Empty;
        }

        string? refId = CssValueValidation.TryGetTokenReferenceId(raw);
        if (refId is null)
        {
            return raw;
        }

        if (!visiting.Add(key))
        {
            errors.Add($"Circular token reference involving '{key}'.");
            return string.Empty;
        }

        if (!source.ContainsKey(refId))
        {
            errors.Add($"Token '{key}' references unknown token '{refId}'.");
            visiting.Remove(key);
            return string.Empty;
        }

        string value = ResolveOne(refId, source, cache, visiting, errors);
        visiting.Remove(key);
        cache[key] = value;
        return value;
    }
}
