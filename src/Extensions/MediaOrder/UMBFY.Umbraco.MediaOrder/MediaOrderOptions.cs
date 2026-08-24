namespace UMBFY.Umbraco.MediaOrder;

public sealed class MediaOrderOptions
{
    public const string SectionName = "UMBFY:MediaOrder";

    public string DefaultSortField { get; set; } = MediaOrderSortField.CreateDate;

    public string DefaultSortDirection { get; set; } = MediaOrderSortDirection.Descending;

    public bool RememberUserChoice { get; set; } = true;

    public int MaxPageSize { get; set; } = 100;
}
