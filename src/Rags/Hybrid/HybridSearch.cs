namespace Rags.Hybrid;

/// <summary>
/// Combines several searches by rank (reciprocal rank fusion). Ranks can be compared;
/// the scores of different searches cannot.
/// </summary>
public sealed class HybridSearch : ISearch
{
    private const int K = 60; // the usual value: the first ranks count only a little more

    private readonly IReadOnlyList<ISearch> _searches;

    public HybridSearch(IReadOnlyList<ISearch> searches)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(searches.Count, 2);
        _searches = searches;
    }

    public async Task<IReadOnlyList<Passage>> SearchAsync(string question, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(question);

        var scores = new Dictionary<Passage, double>();
        foreach (var search in _searches)
        {
            var ranked = await search.SearchAsync(question, cancellationToken);
            for (var i = 0; i < ranked.Count; i++)
                scores[ranked[i]] = scores.GetValueOrDefault(ranked[i]) + 1.0 / (K + i + 1);
        }
        return Ranking.Order(scores.Select(s => (s.Key, s.Value)));
    }
}
