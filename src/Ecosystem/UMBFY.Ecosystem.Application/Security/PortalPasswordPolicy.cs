namespace UMBFY.Ecosystem.Application.Security;

public static class PortalPasswordPolicy
{
    public const int MinLength = 12;
    public const int MaxLength = 128;

    public static bool IsValid(string? password, out string? error)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            error = "Password is required.";
            return false;
        }

        if (password.Length < MinLength)
        {
            error = $"Password must be at least {MinLength} characters.";
            return false;
        }

        if (password.Length > MaxLength)
        {
            error = $"Password must be at most {MaxLength} characters.";
            return false;
        }

        // Reject passwords that are only whitespace (IsNullOrWhiteSpace already covers all-whitespace).
        error = null;
        return true;
    }
}
