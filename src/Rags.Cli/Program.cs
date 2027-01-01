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
    var search = await CreateSearchAsync(kind, passages);
    if (search is null) return Fail($"There is no RAG called '{kind}'. {Usage}");

    using var chat = new AnthropicClient().AsIChatClient(model, defaultMaxOutputTokens: 16000);
    var result = await new SearchRag(search, chat).AskAsync(question);
    Console.Out.Write(Format(result));
    return result is RagResult.Answered ? 0 : 1;
}
catch (Exception e) when (e is IOException or UnauthorizedAccessException or AnthropicException or HttpRequestException)
{
    return Fail(e.Message);
}

static async Task<ISearch?> CreateSearchAsync(string kind, IReadOnlyList<Passage> passages) => kind switch
{
    "keyword" => new KeywordSearch(passages),
    "vector" => await VectorSearch.CreateAsync(passages, TrigramEmbeddingGenerator.Settings),
    "hybrid" => new HybridSearch(
        [new KeywordSearch(passages), await VectorSearch.CreateAsync(passages, TrigramEmbeddingGenerator.Settings)]),
    _ => null,
};

static string Format(RagResult result) => result switch
{
    RagResult.Answered answer => $"{answer.Text}\n\n{string.Concat(answer.Sources.Select(Describe))}",
    RagResult.NotFound => "Not found: the documents do not hold the answer.\n",
    _ => "Not supported: the model gave no complete answer with a valid source.\n",
};

static string Describe(Source source)
{
    var (number, passage) = source;
    var place = $"[{number}] {passage.Path}";
    return passage.Heading == "" ? $"{place}\n" : $"{place}, \"{passage.Heading}\"\n";
}

static int Fail(string message)
{
    Console.Error.Write($"{message}\n");
    return 2;
}
