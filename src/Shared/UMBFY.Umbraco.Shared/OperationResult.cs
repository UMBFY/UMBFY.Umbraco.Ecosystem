namespace UMBFY.Umbraco.Shared;

public readonly record struct OperationResult<T>
{
    public bool IsSuccess { get; init; }

    public T? Value { get; init; }

    public string? Error { get; init; }

    public static OperationResult<T> Ok(T value) => new()
    {
        IsSuccess = true,
        Value = value
    };

    public static OperationResult<T> Fail(string error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        return new()
        {
            IsSuccess = false,
            Error = error
        };
    }
}
