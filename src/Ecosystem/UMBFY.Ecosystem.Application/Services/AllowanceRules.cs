using System.Text.Json;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Services;

/// <summary>Plan allowances as stored and as sent by websites.</summary>
public static class AllowanceRules
{
    public const int MaxKeyLength = 100;
    public const int MaxReferenceLength = 100;
    public const int MaxReferences = 50;
    public const int MaxLimit = 1_000_000;

    public static string? Serialize(IReadOnlyList<AdminPlanAllowanceDto>? allowances)
    {
        SortedDictionary<string, int> values = new(StringComparer.Ordinal);
        foreach (AdminPlanAllowanceDto allowance in allowances ?? [])
        {
            string key = NormalizeKey(allowance.Key)
                ?? throw new ArgumentException("An allowance key may use letters, digits, dots and hyphens, up to 100 characters.");
            if (allowance.Limit is < 0 or > MaxLimit)
            {
                throw new ArgumentException($"The limit of '{key}' must be between 0 and {MaxLimit}.");
            }

            if (!values.TryAdd(key, allowance.Limit))
            {
                throw new ArgumentException($"'{key}' is listed twice.");
            }
        }

        if (values.Count > 32)
        {
            throw new ArgumentException("A plan can have at most 32 allowances.");
        }

        return values.Count == 0 ? null : JsonSerializer.Serialize(values);
    }

    /// <summary>
    /// The plan's limits. Text that cannot be read throws rather than reading as "no limits", which would quietly
    /// give the paid amount away.
    /// </summary>
    public static IReadOnlyDictionary<string, int> Parse(string? json) =>
        string.IsNullOrWhiteSpace(json)
            ? new Dictionary<string, int>()
            : new Dictionary<string, int>(
                JsonSerializer.Deserialize<Dictionary<string, int>>(json) ?? [],
                StringComparer.Ordinal);

    public static string? NormalizeKey(string? key)
    {
        string value = (key ?? string.Empty).Trim().ToLowerInvariant();
        return value.Length is > 0 and <= MaxKeyLength
            && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-')
                ? value
                : null;
    }

    /// <summary>Distinct, trimmed references, or an error message.</summary>
    public static (IReadOnlyList<string> References, string? Error) ReadReferences(IReadOnlyList<string>? references)
    {
        string[] values = (references ?? [])
            .Select(x => (x ?? string.Empty).Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (values.Length == 0 || values.Length > MaxReferences)
        {
            return ([], $"Send between 1 and {MaxReferences} references.");
        }

        return values.Any(x => x.Length is 0 or > MaxReferenceLength)
            ? ([], $"A reference must be 1 to {MaxReferenceLength} characters.")
            : (values, null);
    }

    /// <summary>The host name alone, without scheme, port, path or "www.".</summary>
    public static string? NormalizeDomain(string? domain)
    {
        string value = (domain ?? string.Empty).Trim().ToLowerInvariant();
        if (value.Length == 0)
        {
            return null;
        }

        if (!value.Contains("://", StringComparison.Ordinal))
        {
            value = "https://" + value;
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) || uri.Host.Length == 0)
        {
            return null;
        }

        string host = uri.IdnHost.TrimEnd('.');
        return host.StartsWith("www.", StringComparison.Ordinal) ? host[4..] : host;
    }
}
