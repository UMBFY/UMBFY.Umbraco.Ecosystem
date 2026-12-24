namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>
/// Validates and resolves component variants without unchecked view selection.
/// </summary>
public interface IComponentVariantResolver
{
    ComponentVariant Resolve(IComponentDescriptor component, string? requestedVariantId);

    string ResolveViewName(IComponentDescriptor component, ComponentVariant variant);
}

public sealed class ComponentVariantResolver : IComponentVariantResolver
{
    public ComponentVariant Resolve(IComponentDescriptor component, string? requestedVariantId)
    {
        ArgumentNullException.ThrowIfNull(component);

        string requested = string.IsNullOrWhiteSpace(requestedVariantId)
            ? component.DefaultVariantId
            : requestedVariantId.Trim();

        ComponentVariant? match = component.SupportedVariants
            .FirstOrDefault(v => string.Equals(v.Id, requested, StringComparison.OrdinalIgnoreCase));

        if (match is not null)
        {
            return match;
        }

        ComponentVariant? fallback = component.SupportedVariants
            .FirstOrDefault(v => string.Equals(v.Id, component.DefaultVariantId, StringComparison.OrdinalIgnoreCase))
            ?? component.SupportedVariants.FirstOrDefault();

        if (fallback is null)
        {
            throw new InvalidOperationException(
                $"Component '{component.Id}' has no supported variants.");
        }

        return fallback;
    }

    public string ResolveViewName(IComponentDescriptor component, ComponentVariant variant)
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(variant);

        // Never trust raw editor input for filesystem paths — only validated variant ids.
        // #438: a namespaced layout (vendor.name) resolves to its vendor's own folder.
        int dot = variant.Id.IndexOf('.', StringComparison.Ordinal);
        if (dot > 0)
        {
            string vendor = Sanitize(variant.Id[..dot]);
            string layout = ToPascal(Sanitize(variant.Id[(dot + 1)..]));
            return $"~/Views/Partials/Umbfy/Components/{component.ViewFolder}/{vendor}/{layout}.cshtml";
        }

        string safe = Sanitize(variant.Id);
        return $"~/Views/Partials/Umbfy/Components/{component.ViewFolder}/{ToPascal(safe)}.cshtml";
    }

    private static string Sanitize(string value)
    {
        char[] buffer = new char[value.Length];
        int n = 0;
        foreach (char c in value)
        {
            if (char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
            {
                buffer[n++] = c;
            }
        }

        if (n == 0)
        {
            throw new InvalidOperationException($"Variant id '{value}' is unsafe.");
        }

        return new string(buffer, 0, n);
    }

    private static string ToPascal(string kebab)
    {
        string[] parts = kebab.Split(['-', '_'], StringSplitOptions.RemoveEmptyEntries);
        return string.Concat(parts.Select(p => char.ToUpperInvariant(p[0]) + p[1..].ToLowerInvariant()));
    }
}
