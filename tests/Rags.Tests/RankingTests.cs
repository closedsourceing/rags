using Microsoft.Extensions.AI;
using Rags.Hybrid;
using Rags.Keyword;
using Rags.Vector;

namespace Rags.Tests;

/// <summary>What is special about each implementation.</summary>
public class RankingTests
{
        private static Passage P(string path, string text) => new(path, "", 0, text);

        private static Task<VectorRag> Trigrams(double minSimilarity, params Passage[] passages) =>
            VectorRag.CreateAsync(passages, new(new TrigramEmbeddingGenerator(), minSimilarity), new ScriptedChat());

    [Fact(DisplayName = "AC12 Keyword: a rare word counts more than a common one")]
    public async Task Rare_words_count_more()
    {
        var rare = P("z.md", "a voucher");
        var rag = new KeywordRag([P("a.md", "the lamp"), P("b.md", "the chair"), rare], new ScriptedChat());

        Assert.Equal(["z.md", "a.md", "b.md"], (await rag.SearchAsync("the voucher")).Select(p => p.Path));
    }

    [Fact(DisplayName = "AC13 Vector: another form of a word is found, which keyword search misses")]
    public async Task Finds_other_word_forms()
    {
        var passage = P("a.md", "A reservation expires after 30 minutes.");

        Assert.Equal([passage], await (await Trigrams(TrigramEmbeddingGenerator.Settings.MinSimilarity, passage)).SearchAsync("reserving"));
        Assert.Empty(await new KeywordRag([passage], new ScriptedChat()).SearchAsync("reserving"));
    }

    [Fact(DisplayName = "AC14 Vector: a passage below the minimum similarity is not returned")]
    public async Task Minimum_similarity()
    {
        var exact = P("a.md", "reserving");
        var near = P("b.md", "A reservation expires after 30 minutes.");

        Assert.Equal([exact, near], await (await Trigrams(0.01, exact, near)).SearchAsync("reserving"));
        Assert.Equal([exact], await (await Trigrams(0.9, exact, near)).SearchAsync("reserving"));
    }

    [Fact(DisplayName = "AC15 AC16 Hybrid: found by both comes first, found by one is still returned")]
    public async Task Hybrid_combines_ranks()
    {
        var both = P("z.md", "both");
        var onlyFirst = P("a.md", "one");
        var onlySecond = P("b.md", "two");
        var rag = new HybridRag([new Fixed(onlyFirst, both), new Fixed(onlySecond, both)], new ScriptedChat());

        Assert.Equal([both, onlyFirst, onlySecond], await rag.SearchAsync("anything"));
    }

    private sealed class Fixed(params Passage[] ranked) : SearchRag(new ScriptedChat())
    {
        protected override Task<IReadOnlyList<Passage>> RankAsync(string question, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Passage>>(ranked);
    }
}
