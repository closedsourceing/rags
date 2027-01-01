# RAGs

Ask a question about a folder of Markdown files, and get a short answer that names its
sources. Several kinds of search share one interface, so that you can swap and compare
them. This is called RAG (retrieval-augmented generation). .NET 10.

```csharp
var search = new KeywordSearch(MarkdownSplitter.ReadFolder("docs")); // any ISearch
IRag rag = new SearchRag(search, chat);                              // any IChatClient
var result = await rag.AskAsync("When do I need a spec?");
```

| `ISearch` | How it searches | Good at | Misses |
|---|---|---|---|
| [`KeywordSearch`](src/Rags/Keyword/KeywordSearch.cs) (default) | Shared words, rare ones count more (BM25) | Names, numbers, exact terms | Other word forms, synonyms |
| [`VectorSearch`](src/Rags/Vector/VectorSearch.cs) | Similar embeddings | Depends on the embeddings | Depends on the embeddings |
| [`HybridSearch`](src/Rags/Hybrid/HybridSearch.cs) | Combines the ranks of other searches | What one of them misses | What all of them miss |
| [`PostgresSearch`](src/Rags.Postgres/PostgresSearch.cs) | Similar embeddings, kept in PostgreSQL with pgvector | Embeds only what is new or changed | Depends on the embeddings |

**The built-in embeddings compare spelling, not meaning.** They find "reservation" for
"reserving", but not "vehicle" for "car", and in general they rank worse than keywords.
They are there so that everything runs without a download. For real use, take a
[local model](#with-embeddings-that-know-meaning), or any other `IEmbeddingGenerator`.

## Use it

```bash
export ANTHROPIC_API_KEY=...   # or: ant auth login
export RAG_MODEL=...           # the id of a Claude model
dotnet run --project src/Rags.Cli -- ./docs "When do I need a spec?" hybrid
```

Model ids: <https://platform.claude.com/docs/en/about-claude/models/overview>.

### With embeddings that know meaning

`all-MiniLM-L6-v2` is a small model, mainly for English. It runs on your machine, and sends
nothing away. Download it once (80 MB, from the Chroma project), and check that the file is the right one:

```bash
curl -o model.tar.gz https://chroma-onnx-models.s3.amazonaws.com/all-MiniLM-L6-v2/onnx.tar.gz
echo "913d7300ceae3b2dbc2c50d1de4baacab4be7b9380491c27fab7418616a16ec3  model.tar.gz" | sha256sum -c
mkdir -p models && tar xzf model.tar.gz -C models

export RAG_EMBEDDING_MODEL=models/onnx
dotnet run --project src/Rags.Cli -- ./docs "Where do I leave my car?" vector
```

It also works with `hybrid` and `postgres`. In our experiment, `hybrid` with this model gave the best answers. Check the licence of the model before you use it
in a product: we have not done that.

### With PostgreSQL

It needs the extension [pgvector](https://github.com/pgvector/pgvector). If the user of the
database may not create extensions, an administrator runs `create extension vector;` once.

```bash
export RAG_POSTGRES="Host=localhost;Database=rags;Username=rags;Password=..."
dotnet run --project src/Rags.Cli -- ./docs "When do I need a spec?" postgres
```

Each run brings the table `rag_passages` up to date with the folder. The full text of the
documents is stored there. Each folder is a collection of its own, and each model makes
another one. They stay until somebody deletes them.

### The result

It is one of three:

- **Answered:** the text, with the file and heading of each passage that it cites
- **Not found:** the search or the model found no answer. If the search finds nothing, the model is not called
- **Not supported:** the model cited nothing, cited a passage that it never got, or did not finish. Its text is withheld

## Limits

- The passages that are found go to the model provider. Use only files that may be sent there.
- The code checks that a cited passage exists, not that it supports the sentence.
- Answers from a real model were tried once, in a small experiment: 69 of 75 were right, and the
  others said "not found" ([how, and how far to trust it](specs/table-rows.md#what-an-experiment-showed)).
  No person has judged them. Test it with your own documents before you rely on it.

## Add a search

1. Write down in [`specs/`](specs/rag.md) what it does differently, and have a person approve it.
2. Implement `ISearch`. `SearchRag` adds the prompt and the citation check. A RAG that does
   not search first implements `IRag` instead.
3. Add it to [`RagContractTests`](tests/Rags.Tests/RagContractTests.cs) and to the command line.

```bash
dotnet build -c Release -warnaserror
dotnet test -c Release
```

The tests of `PostgresSearch` are skipped unless `RAG_TEST_POSTGRES` holds a connection string.
Use a database that may be thrown away. Checked with PostgreSQL 16 and pgvector 0.6.0.
