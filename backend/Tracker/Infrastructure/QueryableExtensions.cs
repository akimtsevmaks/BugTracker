namespace Tracker.Infrastructure;

public static class QueryableExtensions
{
    public static IQueryable<T> TakeIf<T>(this IQueryable<T> source, bool condition, int take)
        => condition ? source.Take(take) : source;
}