namespace UMBFY.Umbraco.Shared.Configuration;

public sealed class UmbfyConfigurationValidationResult
{
    public bool IsValid { get; init; }
    public IReadOnlyList<UmbfyConfigurationValidationError> Errors { get; init; } = [];

    public static UmbfyConfigurationValidationResult Success() => new() { IsValid = true, Errors = [] };

    public static UmbfyConfigurationValidationResult Failure(params UmbfyConfigurationValidationError[] errors) =>
        new() { IsValid = false, Errors = errors };
}
