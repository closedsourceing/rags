using Microsoft.Extensions.AI;

namespace Rags.Hybrid;

/// <summary>
/// Combines several searches by rank (reciprocal rank fusion). Ranks can be compared;
/// the scores of different searches cannot.
/// </summary>
public sealed class HybridRag : SearchRag
{
    private const int K = 60; // the usual value: the first ranks count only a little more

    private readonly IReadOnlyList<SearchRag> _searches;

    public HybridRag(IReadOnlyList<SearchRag> searches, IChatClient chat) : base(chat)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(searches.Count, 2);
        _searches = searches;
    }

    protected internal override async Task<IReadOnlyList<Passage>> RankAsync(
        string question, CancellationToken cancellationToken)
    {
        var scores = new Dictionary<Passage, double>();
        foreach (var search in _searches)
        {
            var ranked = await search.RankAsync(question, cancellationToken);
            for (var i = 0; i < ranked.Count; i++)
                scores[ranked[i]] = scores.GetValueOrDefault(ranked[i]) + 1.0 / (K + i + 1);
        }
        return Order(scores.Select(s => (s.Key, s.Value)));
    }
}
