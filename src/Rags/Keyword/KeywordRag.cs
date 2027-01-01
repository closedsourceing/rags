using Microsoft.Extensions.AI;

namespace Rags.Keyword;

/// <summary>Ranks by the words that question and passage share (BM25). Rare words count more.</summary>
public sealed class KeywordRag : SearchRag
{
    private const double K1 = 1.2; // how much repeating a word still helps
    private const double B = 0.75; // how much long passages are held back

    private readonly List<(Passage Passage, Dictionary<string, int> Counts, int Length)> _index;
    private readonly Dictionary<string, int> _passagesWithWord;
    private readonly double _averageLength;

    public KeywordRag(IEnumerable<Passage> passages, IChatClient chat) : base(chat)
    {
        _index = passages.Select(p =>
        {
            var counts = Words.Of(p.SearchText).CountBy(w => w).ToDictionary();
            return (p, counts, counts.Values.Sum());
        }).ToList();
        _passagesWithWord = _index.SelectMany(e => e.Counts.Keys).CountBy(w => w).ToDictionary();
        _averageLength = _index.Count == 0 ? 0 : _index.Average(e => e.Length);
    }

    protected internal override Task<IReadOnlyList<Passage>> RankAsync(
        string question, CancellationToken cancellationToken)
    {
        var words = Words.Of(question).Distinct().ToList();
        return Task.FromResult(Order(_index.Select(e => (e.Passage, words.Sum(w => Score(w, e.Counts, e.Length))))));
    }

    private double Score(string word, Dictionary<string, int> counts, int length)
    {
        if (!counts.TryGetValue(word, out var count)) return 0;
        var found = _passagesWithWord[word];
        var rarity = Math.Log(1 + (_index.Count - found + 0.5) / (found + 0.5));
        return rarity * count * (K1 + 1) / (count + K1 * (1 - B + B * length / _averageLength));
    }
}
