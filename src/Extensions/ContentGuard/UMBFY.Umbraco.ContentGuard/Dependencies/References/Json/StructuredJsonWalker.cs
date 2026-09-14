using System.Text.Json;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.References.Json;

public sealed record StructuredJsonNode(
    string Path,
    string? PropertyName,
    JsonValueKind ValueKind,
    JsonElement Value,
    int Depth);

public sealed class StructuredJsonWalkResult
{
    public required IReadOnlyList<StructuredJsonNode> Nodes { get; init; }
    public bool SafetyLimitReached { get; init; }
    public int MalformedValues { get; init; }
}

/// <summary>Bounded recursive walk over untrusted JSON. Never throws for malformed CMS data.</summary>
public static class StructuredJsonWalker
{
    public static StructuredJsonWalkResult Walk(object? raw, ContentGuardReferenceOptions options)
    {
        var nodes = new List<StructuredJsonNode>();
        var safety = false;
        var malformed = 0;

        if (raw is null)
            return new StructuredJsonWalkResult { Nodes = nodes };

        if (!TryGetRootElement(raw, options, out var root, out var owned, ref malformed))
            return new StructuredJsonWalkResult { Nodes = nodes, MalformedValues = malformed };

        try
        {
            Visit(root, "$", null, 0, nodes, options, ref safety);
        }
        finally
        {
            owned?.Dispose();
        }

        return new StructuredJsonWalkResult
        {
            Nodes = nodes,
            SafetyLimitReached = safety,
            MalformedValues = malformed,
        };
    }

    private static bool TryGetRootElement(
        object raw,
        ContentGuardReferenceOptions options,
        out JsonElement root,
        out JsonDocument? owned,
        ref int malformed)
    {
        owned = null;
        root = default;

        switch (raw)
        {
            case JsonElement element:
                root = element.Clone();
                return true;
            case string s:
                if (s.Length > options.MaxValueLength)
                {
                    malformed++;
                    return false;
                }

                var trimmed = s.TrimStart();
                if (trimmed.Length == 0 || (trimmed[0] is not '{' and not '['))
                    return false;

                try
                {
                    owned = JsonDocument.Parse(s);
                    root = owned.RootElement.Clone();
                    return true;
                }
                catch (JsonException)
                {
                    malformed++;
                    return false;
                }
            default:
                return false;
        }
    }

    private static void Visit(
        JsonElement element,
        string path,
        string? propertyName,
        int depth,
        List<StructuredJsonNode> nodes,
        ContentGuardReferenceOptions options,
        ref bool safety)
    {
        if (safety || nodes.Count >= options.MaxNodes || depth > options.MaxDepth)
        {
            safety = true;
            return;
        }

        nodes.Add(new StructuredJsonNode(path, propertyName, element.ValueKind, element.Clone(), depth));

        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var prop in element.EnumerateObject())
                {
                    if (safety || nodes.Count >= options.MaxNodes)
                    {
                        safety = true;
                        return;
                    }

                    var childPath = path == "$" ? "$." + prop.Name : path + "." + prop.Name;
                    Visit(prop.Value, childPath, prop.Name, depth + 1, nodes, options, ref safety);
                }
                break;

            case JsonValueKind.Array:
                var index = 0;
                foreach (var item in element.EnumerateArray())
                {
                    if (safety || nodes.Count >= options.MaxNodes)
                    {
                        safety = true;
                        return;
                    }

                    Visit(item, $"{path}[{index}]", propertyName, depth + 1, nodes, options, ref safety);
                    index++;
                }
                break;
        }
    }
}
