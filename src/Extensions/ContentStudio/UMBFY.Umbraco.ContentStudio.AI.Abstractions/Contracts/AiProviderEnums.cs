namespace UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

/// <summary>How the provider authenticates. Descriptors never contain secret values.</summary>
public enum AiAuthenticationMode
{
    None = 0,
    ApiKeyHeader = 1,
    BearerToken = 2,
    QueryParameter = 3,
    Custom = 4,
}

/// <summary>Closed set of normalised provider failures (never raw HTTP bodies).</summary>
public enum AiProviderErrorKind
{
    Unknown = 0,
    Authentication = 1,
    Authorization = 2,
    RateLimited = 3,
    QuotaExceeded = 4,
    InvalidRequest = 5,
    ProviderUnavailable = 6,
    Timeout = 7,
    Cancelled = 8,
    ContentFiltered = 9,
    Protocol = 10,
    Configuration = 11,
}

/// <summary>How structured output is obtained from the provider. Package-side validation remains authoritative.</summary>
public enum AiStructuredOutputMode
{
    Unsupported = 0,
    NativeJsonSchema = 1,
    ToolEmulated = 2,
    PromptOnly = 3,
}

/// <summary>Declarative configuration field kinds for Settings UI (no provider HTML/JS).</summary>
public enum AiConfigurationFieldKind
{
    Text = 0,
    Password = 1,
    Url = 2,
    Integer = 3,
    Boolean = 4,
    SingleSelect = 5,
}
