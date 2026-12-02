using System.Collections.Immutable;

namespace OOs.Generators.Shared;

internal sealed class ImmutableArrayStructuralComparer<T> : IEqualityComparer<ImmutableArray<T>>
{
    public static readonly ImmutableArrayStructuralComparer<T> Default = new();

    public bool Equals(ImmutableArray<T> x, ImmutableArray<T> y) => x.SequenceEqual(y, EqualityComparer<T>.Default);

    public int GetHashCode(ImmutableArray<T> obj)
    {
        var hash = new HashCode();
        foreach (var item in obj)
        {
            hash.Add(item);
        }

        return hash.ToHashCode();
    }
}