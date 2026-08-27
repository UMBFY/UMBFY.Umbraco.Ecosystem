namespace UMBFY.Umbraco.Collaboration.Domain;

public sealed record CollaborationUser
{
    public CollaborationUser(string id, string displayName)
    {
        Id = Ensure.NotEmpty(id, nameof(id));
        DisplayName = Ensure.NotEmpty(displayName, nameof(displayName));
    }

    public string Id { get; }

    public string DisplayName { get; }
}

internal static class Ensure
{
    internal static string NotEmpty(string? value, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Value cannot be null or whitespace.", paramName);
        }

        return value;
    }
}
