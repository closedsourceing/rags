# Spec: ask questions about a folder of documents

Status: **draft, not approved.** The code still follows the version before this one.
Risk: medium (document text is sent to a model provider; public types are renamed).

**What is new:** searching and answering become separate parts. Today `HybridRag` needs two
complete RAGs, each with a chat model that it never uses. New or changed: AC3, AC9, AC17,
AC18, Design. AC10 to AC16 were chosen while building the first version, and also still
wait for approval.

## Goal
A developer can ask a question about a folder of Markdown files and get a short answer
that names its sources. When the files do not hold the answer, it says so. Different
kinds of search can be swapped and compared, because all of them implement `ISearch`.

## Acceptance criteria
For every search, and for the answers made from it:
- **AC1** A Markdown file is split at its headings. Each passage keeps its file path and heading.
- **AC2** A section longer than 200 words is split into passages of at most 200 words. No word is lost.
- **AC3** A search returns every passage that matches, best match first. Equal scores are ordered by path, then position. The model gets at most the first 5.
- **AC4** A search with nothing in common with the documents returns nothing.
- **AC5** When the search returns nothing, the result is "not found" and the model is not called.
- **AC6** The model receives only the question, the fixed instructions and the found passages, each with a number.
- **AC7** An answer lists the file and heading of each passage that it cites.
- **AC8** An answer that cites no passage, or a number that was not sent, is returned as "not supported", without its text.
- **AC9** An empty question is an error, for a search and for a RAG. A missing folder is an error that names the folder.
- **AC10** When the model says that the passages do not hold the answer, the result is "not found".
- **AC11** An answer that the model did not finish (cut off or refused) is "not supported".
- **AC17** A search works without a chat model.
- **AC18** The command line behaves as before: same arguments, output and exit codes.

For one search:
- **AC12** Keyword: a passage with a rare word of the question ranks above one with a common word.
- **AC13** Vector: it finds another form of a word ("reserving" finds "reservation").
- **AC14** Vector: a passage below the minimum similarity is not returned.
- **AC15** Hybrid: a passage that several searches find ranks above one that only one of them finds at the same rank.
- **AC16** Hybrid: a passage that only one of the searches finds is still returned.

## Design
```csharp
public interface ISearch
{
    Task<IReadOnlyList<Passage>> SearchAsync(string question, CancellationToken cancellationToken = default);
}
```

- `KeywordSearch` (BM25), `VectorSearch` (cosine similarity) and `HybridSearch` (reciprocal
  rank fusion of other `ISearch`) replace `KeywordRag`, `VectorRag` and `HybridRag`.
- `SearchRag` is no longer a base class. It takes an `ISearch` and a chat client, and holds the
  prompt and the citation check: `new SearchRag(new KeywordSearch(passages), chat)`.
- `IRag` (one method, `AskAsync`) and `RagResult` (answered, not found, not supported) stay. A
  RAG that does not search first, for example with a graph, implements `IRag` directly.
- `VectorSearch` takes any `IEmbeddingGenerator`. `TrigramEmbeddingGenerator` is a local one
  that compares spelling, so that it runs without a second provider.
- `README.md` and `CLAUDE.md` change with the code: a new search is added to the contract tests.
- `src/Rags.Cli/`: `dotnet run --project src/Rags.Cli -- <folder> "<question>" [keyword|vector|hybrid]`.
- `tests/Rags.Tests/`: a scripted chat client replaces the model. The tests move to the new types, and
  no check is dropped.
- Packages: `Microsoft.Extensions.AI.Abstractions` 10.5.1 in `Rags`; `Anthropic` 13.25.0 in
  `Rags.Cli`; `Microsoft.NET.Test.Sdk`, `xunit` and `xunit.runner.visualstudio` in the tests.

## Out of scope
A real embedding model, a vector database, PDF and Word files, chat history, a web page,
access rights per document, and measuring answer quality with a real model.

## Assumptions
- Nobody uses the old type names outside this repository, so they go without a transition.
- Keyword is the default. It misses synonyms, and so does vector with the trigram embeddings:
  they know spelling, not meaning. A real embedding model is the next step for that.
- The index is rebuilt on each run.
- The Anthropic SDK finds the credentials, for example in `ANTHROPIC_API_KEY`. The model
  name must be set in `RAG_MODEL`.
- Passages are data. The instructions tell the model to ignore orders inside them;
  that is a request, not a barrier. The barrier is that the model has no tools.
- AC8 checks that a cited passage exists, not that it supports the sentence.
- Headings are lines that start with `#`. Underlined headings are read as text.
