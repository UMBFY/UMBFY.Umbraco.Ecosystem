namespace UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

/// <summary>
/// Provider-facing failure carrying a closed <see cref="AiProviderError"/>. Core executors may inspect
/// <see cref="Error"/>.<see cref="AiProviderError.Retryable"/> without referencing a concrete provider package.
/// </summary>
public class AiProviderException : Exception
{
    public AiProviderException(AiProviderError error)
        : base(error.SanitizedMessage)
    {
        Error = error ?? throw new ArgumentNullException(nameof(error));
    }

    public AiProviderError Error { get; }
}
