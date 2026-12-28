namespace UMBFY.Umbraco.ContentStudio.Jobs;

/// <summary>The order in which waiting jobs start: higher first, then oldest first. A running job is never interrupted.</summary>
public static class GenerationJobPriorities
{
    /// <summary>A request that works through its pages in the background.</summary>
    public const int Background = 0;

    /// <summary>Somebody is waiting on the screen, so a long request must not hold them up.</summary>
    public const int Interactive = 10;

    /// <summary>A request that somebody marked as urgent.</summary>
    public const int High = 20;
}
