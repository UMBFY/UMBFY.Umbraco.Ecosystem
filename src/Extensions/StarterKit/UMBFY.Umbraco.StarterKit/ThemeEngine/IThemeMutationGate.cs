namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Authorization boundary for theme operations. Theme Engine stays free of Web.Common;
/// production hosts register a backoffice-aware implementation.
/// </summary>
public interface IThemeMutationGate
{
    bool CanRead { get; }

    bool CanEditDraft { get; }

    bool CanPublish { get; }

    bool CanActivate { get; }

    bool CanRollback { get; }

    /// <summary>Compatibility alias for <see cref="CanEditDraft"/>.</summary>
    bool CanMutateThemes { get; }

    void EnsureCanRead();

    void EnsureCanEditDraft();

    void EnsureCanPublish();

    void EnsureCanActivate();

    void EnsureCanRollback();

    /// <summary>Compatibility alias for <see cref="EnsureCanEditDraft"/>.</summary>
    void EnsureAuthorized();
}

/// <summary>Allows all operations — unit tests and explicit trusted hosts only.</summary>
public sealed class PermissiveThemeMutationGate : IThemeMutationGate
{
    public bool CanRead => true;

    public bool CanEditDraft => true;

    public bool CanPublish => true;

    public bool CanActivate => true;

    public bool CanRollback => true;

    public bool CanMutateThemes => true;

    public void EnsureCanRead()
    {
    }

    public void EnsureCanEditDraft()
    {
    }

    public void EnsureCanPublish()
    {
    }

    public void EnsureCanActivate()
    {
    }

    public void EnsureCanRollback()
    {
    }

    public void EnsureAuthorized() => EnsureCanEditDraft();
}

/// <summary>Rejects all mutations — security tests and deny-by-default fallback.</summary>
public sealed class DenyThemeMutationGate : IThemeMutationGate
{
    public bool CanRead => false;

    public bool CanEditDraft => false;

    public bool CanPublish => false;

    public bool CanActivate => false;

    public bool CanRollback => false;

    public bool CanMutateThemes => false;

    public void EnsureCanRead() => Deny("read");

    public void EnsureCanEditDraft() => Deny("edit draft");

    public void EnsureCanPublish() => Deny("publish");

    public void EnsureCanActivate() => Deny("activate");

    public void EnsureCanRollback() => Deny("rollback");

    public void EnsureAuthorized() => EnsureCanEditDraft();

    private static void Deny(string operation) =>
        throw new UnauthorizedAccessException(
            $"Theme {operation} is not authorized for the current principal.");
}
