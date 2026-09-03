namespace UMBFY.Umbraco.ContentGuard.Dependencies.Engine;

public sealed class TraversalLimits
{
    public int MaxDepth { get; init; } = 10;

    public int MaxDependencies { get; init; } = 500;

    public int MaxElementsVisited { get; init; } = 1000;
}
