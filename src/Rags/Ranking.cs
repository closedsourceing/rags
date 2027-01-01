namespace Rags;

internal static class Ranking
{
    /// <summary>Orders by score, and equal scores by path and position. Leaves out scores of 0.</summary>
    public static IReadOnlyList<Passage> Order(IEnumerable<(Passage Passage, double Score)> scored) =>
        scored.Where(s => s.Score > 0)
            .OrderByDescending(s => s.Score)
            .ThenBy(s => s.Passage.Path, StringComparer.Ordinal)
            .ThenBy(s => s.Passage.Position)
            .Select(s => s.Passage)
            .ToList();
}
