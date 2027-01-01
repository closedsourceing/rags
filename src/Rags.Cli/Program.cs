using Anthropic;
using Anthropic.Exceptions;
using Microsoft.Extensions.AI;
using Microsoft.ML.OnnxRuntime;
using Npgsql;
using Rags;
using Rags.Hybrid;
using Rags.Keyword;
using Rags.Local;
using Rags.Postgres;
using Rags.Vector;

const string Usage = "Usage: dotnet run --project src/Rags.Cli -- <folder> \"<question>\" [keyword|vector|hybrid|postgres]";

if (args.Length is < 2 or > 3) return Fail(Usage);
var (folder, question, kind) = (args[0], args[1], args.Length == 3 ? args[2] : "keyword");
if (string.IsNullOrWhiteSpace(question)) return Fail("The question is empty.");

var model = Environment.GetEnvironmentVariable("RAG_MODEL");
if (string.IsNullOrWhiteSpace(model)) return Fail("Set RAG_MODEL to the id of a Claude model.");

await using var database = kind == "postgres" ? OpenDatabase() : null;
if (kind == "postgres" && database is null)
    return Fail("Set RAG_POSTGRES to a connection string, such as Host=localhost;Database=rags;Username=rags;Password=...");

try
{
    var passages = MarkdownSplitter.ReadFolder(folder);
    using var localModel = kind is "vector" or "hybrid" or "postgres" ? OpenLocalModel() : null;
    var embeddings = localModel?.Settings ?? TrigramEmbeddingGenerator.Settings;

    var search = database is null
        ? await CreateSearchAsync(kind, passages, embeddings)
        : await UpdateAsync(new PostgresSearch(database, embeddings, Collection(folder, localModel)), passages);
    if (search is null) return Fail($"There is no RAG called '{kind}'. {Usage}");

    using var chat = new AnthropicClient().AsIChatClient(model, defaultMaxOutputTokens: 16000);
    var result = await new SearchRag(search, chat).AskAsync(question);
    Console.Out.Write(Format(result));
    return result is RagResult.Answered ? 0 : 1;
}
catch (Exception e) when (e is IOException or UnauthorizedAccessException or AnthropicException or HttpRequestException or NpgsqlException
    or InvalidDataException)
{
    return Fail(e.Message);
}

static async Task<ISearch?> CreateSearchAsync(
    string kind, IReadOnlyList<Passage> passages, EmbeddingSettings embeddings) => kind switch
{
    "keyword" => new KeywordSearch(passages),
    "vector" => await VectorSearch.CreateAsync(passages, embeddings),
    "hybrid" => new HybridSearch([new KeywordSearch(passages), await VectorSearch.CreateAsync(passages, embeddings)]),
    _ => null,
};

static NpgsqlDataSource? OpenDatabase()
{
    try
    {
        return NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("RAG_POSTGRES") ?? "");
    }
    catch (ArgumentException)
    {
        return null; // not set, or not a connection string
    }
}

static LocalEmbeddingGenerator? OpenLocalModel()
{
    var folder = Environment.GetEnvironmentVariable("RAG_EMBEDDING_MODEL");
    if (string.IsNullOrWhiteSpace(folder)) return null;

    // On some machines the library warns about hardware that we do not use. Only errors are for the user.
    var onlyErrors = new EnvironmentCreationOptions { logId = "rags", logLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR };
    OrtEnv.CreateInstanceWithOptions(ref onlyErrors);
    return new LocalEmbeddingGenerator(folder);
}

// Each model has its own collection, because vectors of different models cannot be compared.
static string Collection(string folder, LocalEmbeddingGenerator? localModel) =>
    localModel is null ? Path.GetFullPath(folder) : $"{Path.GetFullPath(folder)} ({localModel.ModelId})";

static async Task<ISearch> UpdateAsync(PostgresSearch search, IReadOnlyList<Passage> passages)
{
    await search.UpdateAsync(passages);
    return search;
}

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
