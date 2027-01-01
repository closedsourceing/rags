using Anthropic;
using Anthropic.Exceptions;
using Microsoft.Extensions.AI;
using Rags;
using Rags.Hybrid;
using Rags.Keyword;
using Rags.Vector;

const string Usage = "Usage: dotnet run --project src/Rags.Cli -- <folder> \"<question>\" [keyword|vector|hybrid]";

if (args.Length is < 2 or > 3) return Fail(Usage);
var (folder, question, kind) = (args[0], args[1], args.Length == 3 ? args[2] : "keyword");
if (string.IsNullOrWhiteSpace(question)) return Fail("The question is empty.");

var model = Environment.GetEnvironmentVariable("RAG_MODEL");
if (string.IsNullOrWhiteSpace(model)) return Fail("Set RAG_MODEL to the id of a Claude model.");

try
{
    var passages = MarkdownSplitter.ReadFolder(folder);
    using var chat = new AnthropicClient().AsIChatClient(model, defaultMaxOutputTokens: 16000);

    var rag = await CreateAsync(kind, passages, chat);
    if (rag is null) return Fail($"There is no RAG called '{kind}'. {Usage}");

    return Print(await rag.AskAsync(question));
}
catch (Exception e) when (e is IOException or UnauthorizedAccessException or AnthropicException or HttpRequestException)
{
    return Fail(e.Message);
}

static async Task<IRag?> CreateAsync(string kind, IReadOnlyList<Passage> passages, IChatClient chat) => kind switch
{
    "keyword" => new KeywordRag(passages, chat),
    "vector" => await CreateVectorAsync(passages, chat),
    "hybrid" => new HybridRag([new KeywordRag(passages, chat), await CreateVectorAsync(passages, chat)], chat),
    _ => null,
};

static Task<VectorRag> CreateVectorAsync(IReadOnlyList<Passage> passages, IChatClient chat) =>
    VectorRag.CreateAsync(passages, new TrigramEmbeddingGenerator(), TrigramEmbeddingGenerator.SuggestedMinSimilarity, chat);

static int Print(RagResult result)
{
    switch (result)
    {
        case RagResult.Answered answer:
            Console.WriteLine(answer.Text);
            Console.WriteLine();
            foreach (var source in answer.Sources) Console.WriteLine(Describe(source));
            return 0;
        case RagResult.NotFound:
            Console.WriteLine("Not found: the documents do not hold the answer.");
            return 1;
        default:
            Console.WriteLine("Not supported: the model gave no complete answer with a valid source.");
            return 1;
    }
}

static string Describe(Source source)
{
    var (number, passage) = source;
    var place = $"[{number}] {passage.Path}";
    return passage.Heading == "" ? place : $"{place}, \"{passage.Heading}\"";
}

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 2;
}
