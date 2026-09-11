namespace UMBFY.Umbraco.Shared.Configuration;

public sealed class UmbfyConfigurationValidationError
{
    public UmbfyConfigurationValidationError(string key, string message)
    {
        Key = Ensure.NotEmpty(key, nameof(key));
        Message = Ensure.NotEmpty(message, nameof(message));
    }

    public string Key { get; }
    public string Message { get; }
}
