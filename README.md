# RAGs

Ask a question about a folder of Markdown files, and get a short answer that names its
sources. Several kinds of RAG (retrieval-augmented generation) share one interface, so
that you can swap and compare them. .NET 10.

```csharp
public interface IRag
{
    Task<RagResult> AskAsync(string question, CancellationToken cancellationToken = default);
}
```

| Implementation | How it searches | Good at | Misses |
|---|---|---|---|
| [`KeywordRag`](src/Rags/Keyword/KeywordRag.cs) (default) | Shared words, rare ones count more (BM25) | Names, numbers, exact terms | Other word forms, synonyms |
| [`VectorRag`](src/Rags/Vector/VectorRag.cs) | Similar embeddings | Depends on the embeddings | Depends on the embeddings |
| [`HybridRag`](src/Rags/Hybrid/HybridRag.cs) | Combines the ranks of other searches | What one of them misses | What all of them miss |

**The built-in embeddings compare spelling, not meaning.** They find "reservation" for
"reserving", but not "vehicle" for "car", and in general they rank worse than keywords.
They are there so that everything runs without a second provider. For real use, give
`VectorRag` other `EmbeddingSettings`: an `IEmbeddingGenerator` and a minimum similarity that fits it.

## Use it

```bash
export ANTHROPIC_API_KEY=...   # or: ant auth login
export RAG_MODEL=...           # the id of a Claude model
dotnet run --project src/Rags.Cli -- ./docs "When do I need a spec?" hybrid
```

Model ids: <https://platform.claude.com/docs/en/about-claude/models/overview>.

The result is one of three:

- **Answered:** the text, with the file and heading of each passage that it cites
- **Not found:** the search or the model found no answer. If the search finds nothing, the model is not called
- **Not supported:** the model cited nothing, cited a passage that it never got, or did not finish. Its text is withheld

## Limits

- The passages that are found go to the model provider. Use only files that may be sent there.
- The code checks that a cited passage exists, not that it supports the sentence.
- Answer quality with a real model: not run.

## Add an implementation

1. Write down in [`specs/`](specs/rag.md) what it does differently, and have a person approve it.
2. If it searches first and answers then, derive from `SearchRag` and rank the passages. You
   get the prompt and the citation check. Otherwise implement `IRag`.
3. Add it to [`RagContractTests`](tests/Rags.Tests/RagContractTests.cs) and to the command line.

```bash
dotnet build -c Release -warnaserror
dotnet test -c Release
```
