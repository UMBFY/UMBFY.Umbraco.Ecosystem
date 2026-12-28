using System.Runtime.CompilerServices;

namespace UMBFY.Umbraco.PropertyRules.Internal;

/// <summary>
/// Minimal argument guards. Property Rules deliberately does not reference
/// UMBFY.Umbraco.Shared (ADR-0019 D1), so it carries its own, kept internal.
/// </summary>
internal static class Guard
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static T NotNull<T>(T? value, [CallerArgumentExpression(nameof(value))] string? name = null)
        where T : class
        => value ?? throw new ArgumentNullException(name);

    internal static string NotNullOrWhiteSpace(
        string? value,
        [CallerArgumentExpression(nameof(value))] string? name = null)
        => string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Value must not be null or whitespace.", name)
            : value;
}
