using System.Collections.Immutable;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Model;

public sealed class DependencyPath
{
    public static readonly DependencyPath Empty = new([]);

    private DependencyPath(ImmutableArray<DependencyPathSegment> segments) => Segments = segments;

    public ImmutableArray<DependencyPathSegment> Segments { get; }

    public DependencyPath Append(DependencyPathSegment segment) =>
        new(Segments.Add(segment));

    public DependencyPath Append(string alias, string? label = null, int? index = null) =>
        Append(new DependencyPathSegment(alias, label, index));

    public override string ToString() =>
        string.Join(".", Segments.Select(s => s.ToString()));

    public override bool Equals(object? obj) =>
        obj is DependencyPath other && Segments.SequenceEqual(other.Segments);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var segment in Segments)
            hash.Add(segment);
        return hash.ToHashCode();
    }
}
