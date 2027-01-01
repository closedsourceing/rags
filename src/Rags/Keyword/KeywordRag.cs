using Microsoft.Extensions.AI;

namespace Rags.Keyword;

/// <summary>Ranks by the words that question and passage share (BM25). Rare words count more.</summary>
public sealed class KeywordRag : SearchRag
{
    private const double K1 = 1.2; // how much repeating a word still helps
    private const double B = 0.75; // how much long passages are held back

    private readonly List<Entry> _index;
    private readonly Dictionary<string, int> _passagesWithWord;
    private readonly double _averageLength;

    public KeywordRag(IEnumerable<Passage> passages, IChatClient chat) : base(chat)
    {
        _index = passages.Select(CreateEntry).ToList();
        _passagesWithWord = _index.SelectMany(entry => entry.WordCounts.Keys).CountBy(word => word).ToDictionary();
        _averageLength = _index.Count == 0 ? 0 : _index.Average(entry => entry.Length);
    }

    protected internal override Task<IReadOnlyList<Passage>> RankAsync(
        string question, CancellationToken cancellationToken)
    {
        var words = Words.Of(question).Distinct().ToList();
        var scored = _index.Select(entry => (entry.Passage, words.Sum(word => Score(word, entry))));
        return Task.FromResult(Order(scored));
    }

        private static Entry CreateEntry(Passage passage)
        {
            var wordCounts = Words.Of(passage.SearchText).CountBy(word => word).ToDictionary();
            return new Entry(passage, wordCounts, wordCounts.Values.Sum());
        }

        private double Score(string word, Entry entry)
        {
            if (!entry.WordCounts.TryGetValue(word, out var count)) return 0;

            var passagesWithWord = _passagesWithWord[word];
            var rarity = Math.Log(1 + (_index.Count - passagesWithWord + 0.5) / (passagesWithWord + 0.5));
            return rarity * count * (K1 + 1) / (count + K1 * (1 - B + B * entry.Length / _averageLength));
        }

    private sealed record Entry(Passage Passage, Dictionary<string, int> WordCounts, int Length);
}
