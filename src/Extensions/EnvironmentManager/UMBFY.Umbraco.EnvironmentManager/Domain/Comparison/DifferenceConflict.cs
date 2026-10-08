using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;

/// <summary>Safe explanation when a one-to-one identity cannot be established.</summary>
public sealed class DifferenceConflict
{
    public DifferenceConflict(
        string code,
        string message,
        IEnumerable<string>? candidateIdentities = null)
    {
        Code = Ensure.NotEmpty(code, nameof(code));
        Message = Ensure.NotEmpty(message, nameof(message));
        CandidateIdentities = (candidateIdentities ?? Array.Empty<string>())
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim())
            .Distinct(StringComparer.Ordinal)
            .OrderBy(c => c, StringComparer.Ordinal)
            .ToArray();
    }

    public string Code { get; }

    public string Message { get; }

    public IReadOnlyList<string> CandidateIdentities { get; }
}
