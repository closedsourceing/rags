using Microsoft.Extensions.AI;
using Rags.Postgres;
using Rags.Vector;

namespace Rags.Tests;

public class PostgresSearchTests
{
    private static readonly Passage Lamp = new("a.md", "Lamps", 0, "A lamp.");
    private static readonly Passage Chair = new("b.md", "Chairs", 0, "A chair.");

    private readonly CountingGenerator _generator = new();

        private PostgresSearch Open(string collection, double minSimilarity = 0.15) =>
            new(TestDatabase.Source.Value, new(_generator, minSimilarity), collection);

    [PostgresFact(DisplayName = "AC13 AC14 AC19 Another form of a word is found, unless it is below the minimum similarity")]
    public async Task Word_forms_and_minimum()
    {
        var collection = TestDatabase.NewCollection();
        var exact = new Passage("a.md", "", 0, "reserving");
        var near = new Passage("b.md", "", 0, "A reservation expires after 30 minutes.");
        await Open(collection).UpdateAsync([exact, near]);

        Assert.Equal([exact, near], await Open(collection).SearchAsync("reserving"));
        Assert.Equal([exact], await Open(collection, minSimilarity: 0.9).SearchAsync("reserving"));
    }

    [PostgresFact(DisplayName = "AC19 It finds the same passages in the same order as the search in memory")]
    public async Task Same_as_in_memory()
    {
        var passages = MarkdownSplitter.Split("a.md", string.Concat(Enumerable.Range(1, 40).Select(i =>
            $"# Part {i}\nLamp {i * 7} ships on day {i % 9}, and {(i % 3 == 0 ? "returns are free" : "a reservation expires")}.\n")));
        var postgres = Open(TestDatabase.NewCollection());
        await postgres.UpdateAsync(passages);
        var memory = await VectorSearch.CreateAsync(passages, TrigramEmbeddingGenerator.Settings);

        foreach (var question in new[] { "free returns", "reserving a lamp", "day 4", "part 12" })
            Assert.Equal(await memory.SearchAsync(question), await postgres.SearchAsync(question));
    }

    [PostgresFact(DisplayName = "AC20 Saved passages are found later, with every character as it was")]
    public async Task Stays_saved()
    {
        var collection = TestDatabase.NewCollection();
        var passage = new Passage("sub/ä '; drop.md", "It's \"quoted\" \\", 3, "Lamp:\n\n\tünï 💡 @collection $1");
        await Open(collection).UpdateAsync([passage]);

        Assert.Equal([passage], await Open(collection).SearchAsync("lamp"));
    }

    [PostgresFact(DisplayName = "AC21 An update embeds only what is new or changed, and removes what is gone")]
    public async Task Updates_only_changes()
    {
        var search = Open(TestDatabase.NewCollection());
        await search.UpdateAsync([Lamp, Chair]);
        _generator.Embedded.Clear();

        await search.UpdateAsync([Lamp, Chair]);
        Assert.Empty(_generator.Embedded);

        var changed = Lamp with { Text = "A lamp with a switch." };
        await search.UpdateAsync([changed]);
        Assert.Equal([changed.SearchText], _generator.Embedded);
        Assert.Equal([changed], await search.SearchAsync("lamp"));
        Assert.Empty(await search.SearchAsync("chair"));
    }

    [PostgresFact(DisplayName = "AC43 After a change of the splitting, an update replaces the old passages")]
    public async Task Replaces_old_passages()
    {
        const string table = "| Item | Price |\n|---|---|\n| Lamp | 30 |\n| Chair | 50 |";
        var search = Open(TestDatabase.NewCollection());
        await search.UpdateAsync([new Passage("a.md", "Prices", 0, table)]);

        await search.UpdateAsync(MarkdownSplitter.Split("a.md", $"# Prices\n{table}"));

        var found = await search.SearchAsync("price of a lamp");
        Assert.Equal(2, found.Count);
        Assert.Equal("| Item | Price |\n| Lamp | 30 |", found[0].Text);
    }

    [PostgresFact(DisplayName = "AC22 Collections do not mix")]
    public async Task Collections_do_not_mix()
    {
        var (first, second) = (Open(TestDatabase.NewCollection()), Open(TestDatabase.NewCollection()));
        await first.UpdateAsync([Lamp]);
        await second.UpdateAsync([Lamp, Chair]);
        await second.UpdateAsync([]);

        Assert.Equal([Lamp], await first.SearchAsync("lamp"));
        Assert.Empty(await second.SearchAsync("lamp"));
    }

    [PostgresFact(DisplayName = "AC23 When an update fails, the collection stays as it was")]
    public async Task All_or_nothing()
    {
        var search = Open(TestDatabase.NewCollection());
        await search.UpdateAsync([Lamp]);

        _generator.Fails = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => search.UpdateAsync([Chair]));
        _generator.Fails = false;

        Assert.Equal([Lamp], await search.SearchAsync("lamp"));
    }

    [PostgresFact(DisplayName = "AC23 Updates at the same time wait for each other")]
    public async Task Parallel_updates()
    {
        var collection = TestDatabase.NewCollection();

        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Open(collection).UpdateAsync([Lamp, Chair])));

        Assert.Equal([Lamp], await Open(collection).SearchAsync("lamp"));
    }

    private sealed class CountingGenerator : DelegatingEmbeddingGenerator<string, Embedding<float>>
    {
        public CountingGenerator() : base(new TrigramEmbeddingGenerator()) { }

        public List<string> Embedded { get; } = [];
        public bool Fails { get; set; }

        public override Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
            IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default)
        {
            if (Fails) throw new HttpRequestException("The embedding service is down.");
            var texts = values.ToList();
            lock (Embedded) Embedded.AddRange(texts);
            return base.GenerateAsync(texts, options, cancellationToken);
        }
    }
}
