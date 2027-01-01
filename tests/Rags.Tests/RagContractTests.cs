using Microsoft.Extensions.AI;
using Rags.Hybrid;
using Rags.Keyword;
using Rags.Vector;

namespace Rags.Tests;

/// <summary>What every RAG promises. A new implementation is added to AllKinds and Create.</summary>
public class RagContractTests
{
    private static readonly Passage Returns = new("returns.md", "Returns", 0, "Customers can return a lamp within 30 days.");
    private static readonly Passage Shipping = new("shipping.md", "Shipping", 0, "We ship every lamp on Monday.");
    private static readonly Passage[] Shop = [Returns, Shipping];

    private const string Question = "Can I return a lamp within 30 days, and do you ship it on Monday?";

    private static readonly string[] AllKinds = ["keyword", "vector", "hybrid"];

    public static TheoryData<string> Kinds => new(AllKinds);

    private static async Task<SearchRag> Create(string kind, IReadOnlyList<Passage> passages, IChatClient chat) => kind switch
    {
        "keyword" => new KeywordRag(passages, chat),
        "vector" => await VectorRag.CreateAsync(
            passages, new TrigramEmbeddingGenerator(), TrigramEmbeddingGenerator.SuggestedMinSimilarity, chat),
        "hybrid" => new HybridRag([await Create("keyword", passages, chat), await Create("vector", passages, chat)], chat),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    [Theory(DisplayName = "AC3 The best match comes first"), MemberData(nameof(Kinds))]
    public async Task Best_match_first(string kind)
    {
        var rag = await Create(kind, [Shipping, Returns], new ScriptedChat());

        Assert.Equal(Returns, (await rag.SearchAsync(Question))[0]);
    }

    [Theory(DisplayName = "AC3 At most 5 passages, and equal scores are ordered by path, then position"), MemberData(nameof(Kinds))]
    public async Task At_most_five_in_a_fixed_order(string kind)
    {
        Passage P(string path, int position) => new(path, "Lamp", position, "A lamp.");
        var rag = await Create(kind, [P("b.md", 1), P("c.md", 0), P("b.md", 0), P("a.md", 2), P("a.md", 10), P("c.md", 1)],
            new ScriptedChat());

        Assert.Equal([P("a.md", 2), P("a.md", 10), P("b.md", 0), P("b.md", 1), P("c.md", 0)], await rag.SearchAsync("lamp"));
    }

    [Theory(DisplayName = "AC4 AC5 Nothing in common: not found, and the model is not called"), MemberData(nameof(Kinds))]
    public async Task Nothing_in_common(string kind)
    {
        var chat = new ScriptedChat("Made up [1]");
        var rag = await Create(kind, Shop, chat);

        Assert.Empty(await rag.SearchAsync("quixotic jazz?"));
        Assert.IsType<RagResult.NotFound>(await rag.AskAsync("quixotic jazz?"));
        Assert.Empty(chat.Calls);
    }

    [Theory(DisplayName = "AC5 No documents: not found, and the model is not called"), MemberData(nameof(Kinds))]
    public async Task No_documents(string kind)
    {
        var chat = new ScriptedChat("Made up [1]");
        var rag = await Create(kind, [], chat);

        Assert.IsType<RagResult.NotFound>(await rag.AskAsync("lamp"));
        Assert.Empty(chat.Calls);
    }

    [Theory(DisplayName = "AC6 The model receives the question, the instructions and the numbered passages, and nothing else"), MemberData(nameof(Kinds))]
    public async Task What_the_model_receives(string kind)
    {
        var secret = new Passage("secret.md", "Zzz", 0, "Xylophon qqq.");
        var chat = new ScriptedChat("30 days [1]");
        var rag = await Create(kind, [.. Shop, secret], chat);

        await rag.AskAsync(Question);

        var messages = Assert.Single(chat.Calls);
        Assert.Equal([ChatRole.System, ChatRole.User], messages.Select(m => m.Role));
        Assert.Equal(
            """
            Passage [1] from returns.md, "Returns":
            Customers can return a lamp within 30 days.

            Passage [2] from shipping.md, "Shipping":
            We ship every lamp on Monday.

            Question: Can I return a lamp within 30 days, and do you ship it on Monday?
            """.ReplaceLineEndings("\n"),
            messages[1].Text);
    }

    [Theory(DisplayName = "AC7 An answer lists each cited passage once"), MemberData(nameof(Kinds))]
    public async Task Lists_sources(string kind)
    {
        var rag = await Create(kind, Shop, new ScriptedChat("Monday [2]. Within 30 days [1, 2]."));

        var answer = Assert.IsType<RagResult.Answered>(await rag.AskAsync(Question));

        Assert.Equal("Monday [2]. Within 30 days [1, 2].", answer.Text);
        Assert.Equal([new(1, Returns), new Source(2, Shipping)], answer.Sources);
    }

    public static TheoryData<string, string> BadReplies
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var kind in AllKinds)
                foreach (var reply in new[] { "Within 30 days.", "", "Yes [3].", "Yes [0].", "Yes [1][3].", "Yes [99999999999]." })
                    data.Add(kind, reply);
            return data;
        }
    }

    [Theory(DisplayName = "AC8 No citation, or one that was not sent, is not supported"), MemberData(nameof(BadReplies))]
    public async Task Bad_citations(string kind, string reply)
    {
        var rag = await Create(kind, Shop, new ScriptedChat(reply));

        Assert.IsType<RagResult.NotSupported>(await rag.AskAsync(Question));
    }

    [Theory(DisplayName = "AC9 An empty question is an error"), MemberData(nameof(Kinds))]
    public async Task Empty_question(string kind)
    {
        IRag rag = await Create(kind, Shop, new ScriptedChat());

        await Assert.ThrowsAsync<ArgumentException>(() => rag.AskAsync("  "));
    }

    [Theory(DisplayName = "AC10 The model finds no answer in the passages: not found"), MemberData(nameof(Kinds))]
    public async Task Model_finds_nothing(string kind)
    {
        var rag = await Create(kind, Shop, new ScriptedChat("NOT_FOUND\n"));

        Assert.IsType<RagResult.NotFound>(await rag.AskAsync("lamp"));
    }

    [Theory(DisplayName = "AC11 An unfinished answer is not supported, even with a citation"), MemberData(nameof(Kinds))]
    public async Task Unfinished_answer(string kind)
    {
        foreach (var finish in new[] { ChatFinishReason.Length, ChatFinishReason.ContentFilter })
        {
            var rag = await Create(kind, Shop, new ScriptedChat("Within 30 days [1], but", finish));
            Assert.IsType<RagResult.NotSupported>(await rag.AskAsync("lamp"));
        }
    }
}
