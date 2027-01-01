# Spec: embeddings that know meaning, from a local model

Status: **draft, not approved.** No code follows before the approval and the answer to the open
question. Risk: medium (a model file from the internet runs in our process).

## Goal
Vector search finds passages that mean the same in other words: "car" finds "vehicle". The
model runs in our own process, so no document text leaves the machine for the embeddings.

## Acceptance criteria
- **AC25** `LocalEmbeddingGenerator` can be used wherever an `IEmbeddingGenerator` is expected: in
  `VectorSearch` and `PostgresSearch`.
- **AC26** The same text always gets the same embedding, alone or together with others.
- **AC27** No text is ignored. The model reads at most 256 word pieces, so a longer text is
  embedded in parts, and the result is the average of the parts.
- **AC28** A text without any word gets a vector of zeros, and so is never found.
- **AC29** A missing or unusable model is an error that names the folder.
- **AC30** Command line: when `RAG_EMBEDDING_MODEL` names the folder of a model, `vector`, `hybrid`
  and `postgres` use it. Without it, everything works as before. An unusable model stops it
  with a message and exit code 2.
- **AC31** In PostgreSQL, embeddings of different models never mix. Changing the model embeds the
  folder again, in a collection of its own.

## Design
- `src/Rags.Local/`: `LocalEmbeddingGenerator(folder)` reads `model.onnx` and `vocab.txt`. The
  embedding is the average over the word pieces.
- Packages in `Rags.Local`: `Microsoft.ML.OnnxRuntime` 1.32.0 and `Microsoft.ML.Tokenizers` 3.0.0.
- Model: `all-MiniLM-L6-v2` (90 MB, 384 numbers for each text), from the copy that the Chroma
  project publishes. It is not in Git. The README says how to download it and check its SHA-256.
  The program never downloads anything.
- Minimum similarity: 0.25, chosen by hand.
- The collection of the command line gets the name of the model added. Without a model, it keeps
  its name.
- Tests use a mock: a tiny ONNX file with fixed numbers and a few words. They need no download,
  and never load the real model.

## What a first try showed
On 2027-01-01, with ten questions about 186 passages. The questions and the expected pages were
chosen before the run, by the agent that also wrote the code. Long passages were still cut off.

| Search | Right page first | In the first 5 |
|---|---|---|
| Keyword | 3 | 5 |
| Vector, built-in | 1 | 6 |
| Vector, this model | 6 | 7 |
| Hybrid, keyword and this model | 4 | 7 |

Three unrelated questions found nothing, as they should. This is a direction, not a proof.

## Out of scope
Other models, a graphics card, a better hybrid ranking, leaving small words out of the keyword
search, and a repeated measurement of quality.

## Assumptions
- `keyword` stays the default, because it needs no download.
- The first run on a large folder is slow: 186 passages took 4 to 6 seconds here. With
  PostgreSQL, later runs embed only changes.
- We use only a model file whose checksum we know.
- The licence of the model is not checked yet. Its page could not be opened while writing this.
  It must be checked before anybody uses the model in a product.

## Open questions
1. In which languages are the real documents? This model is made mainly for English. German or
   mixed documents need a multilingual model. That changes the model, the size of the download,
   probably the tokenizer, and the minimum similarity.
