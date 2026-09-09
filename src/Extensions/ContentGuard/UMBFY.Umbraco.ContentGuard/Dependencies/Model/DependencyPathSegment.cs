namespace UMBFY.Umbraco.ContentGuard.Dependencies.Model;

public sealed record DependencyPathSegment(string Alias, string? Label = null, int? Index = null)
{
    public override string ToString()
    {
        if (Index.HasValue)
            return $"{Alias}[{Index.Value}]";
        return Alias;
    }
}
