namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Authorization boundary for theme mutations. Hosts should replace the default
/// with a backoffice-aware gate; Theme Engine stays free of Web.Common.
/// </summary>
public interface IThemeMutationGate
{
    bool CanMutateThemes { get; }

    void EnsureAuthorized();
}

/// <summary>Allows mutations (unit tests / trusted host processes).</summary>
public sealed class PermissiveThemeMutationGate : IThemeMutationGate
{
    public bool CanMutateThemes => true;

    public void EnsureAuthorized()
    {
    }
}

/// <summary>Rejects all mutations — used by security tests.</summary>
public sealed class DenyThemeMutationGate : IThemeMutationGate
{
    public bool CanMutateThemes => false;

    public void EnsureAuthorized() =>
        throw new UnauthorizedAccessException("Theme mutation is not authorized for the current principal.");
}
