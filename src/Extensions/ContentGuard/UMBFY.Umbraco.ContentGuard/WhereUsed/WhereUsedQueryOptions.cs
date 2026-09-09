namespace UMBFY.Umbraco.ContentGuard.WhereUsed;

public sealed class WhereUsedQueryOptions
{
    public const int DefaultTake = 25;
    public const int MaxTake = 100;

    public int Skip { get; init; }
    public int Take { get; init; } = DefaultTake;

    public static WhereUsedQueryOptions Create(int skip, int take) =>
        new()
        {
            Skip = Math.Max(0, skip),
            Take = take < 1 ? DefaultTake : Math.Min(take, MaxTake),
        };
}
