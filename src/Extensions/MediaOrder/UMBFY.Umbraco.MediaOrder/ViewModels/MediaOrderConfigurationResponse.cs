namespace UMBFY.Umbraco.MediaOrder.ViewModels;

public sealed class MediaOrderConfigurationResponse
{
    public required string DefaultSortField { get; init; }

    public required string DefaultSortDirection { get; init; }

    public required bool RememberUserChoice { get; init; }

    public required IReadOnlyList<MediaOrderSortOptionResponse> SortOptions { get; init; }
}

public sealed class MediaOrderSortOptionResponse
{
    public required string Field { get; init; }

    public required string Label { get; init; }

    public required string DefaultDirection { get; init; }
}
