namespace UMBFY.Umbraco.Shared.Configuration;

public sealed class UmbfyConfigurationSelectOption
{
    public UmbfyConfigurationSelectOption(string value, string label)
    {
        Value = Ensure.NotEmpty(value, nameof(value));
        Label = Ensure.NotEmpty(label, nameof(label));
    }

    public string Value { get; }
    public string Label { get; }
}
