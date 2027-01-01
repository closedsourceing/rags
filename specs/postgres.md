# Spec: keep the passages in PostgreSQL with pgvector

Status: the owner chose PostgreSQL with pgvector on 2027-01-01. The details below were
written while building and wait for review. Risk: medium (document text is stored in a database).

## Goal
The passages and their embeddings stay in a database between runs, so that only new and
changed passages are embedded again. This matters as soon as a real embedding model costs
time and money.

## Acceptance criteria
- **AC19** `PostgresSearch` keeps every promise of a search in [rag.md](rag.md): AC3 to AC11, AC13, AC14 and AC17.
- **AC20** Passages that were saved once are found later, without saving them again.
- **AC21** An update embeds only new and changed passages, and removes those that are gone.
- **AC22** Collections do not mix: a search sees only the passages of its own collection.
- **AC23** An update works completely or changes nothing.
- **AC24** Command line: `postgres` is a new kind of search. Without `RAG_POSTGRES`, or when the
  database cannot be used, it stops with a message, without the password, and exit code 2.

## Design
- `src/Rags.Postgres/`: `PostgresSearch(database, embeddings, collection)` implements `ISearch`.
  `UpdateAsync(passages)` makes the collection equal to the passages that it gets.
- One table, `rag_passages`. The update creates it, and the extension if the user may do that.
- Exact search by cosine distance, with no index: a pilot does not need one.
- The command line updates the collection on each run. Its name is the full path of the folder.
- Package: `Npgsql` 11.0.0 in `Rags.Postgres`. Vectors are sent as text, so no other package is needed.
- The tests run against a real database that `RAG_TEST_POSTGRES` names. Without it they are skipped, and say so.

## Out of scope
A real embedding model, an index for many vectors, PostgreSQL full-text search, access rights,
and deleting collections from the command line.

## Assumptions
- A collection belongs to one embedding generator. Another generator needs another collection.
- Updates wait for each other. That is fine for a pilot, and too slow for many writers.
- Hybrid search in code can combine it: `new HybridSearch([new KeywordSearch(passages), postgres])`.
