# Working in this repository

- No change in behaviour without a spec in `specs/` that a person has approved.
- .NET 10. Code is in `src/`, tests are in `tests/`.
- Build: `dotnet build -c Release -warnaserror`. Test: `dotnet test -c Release`.
- Throw for programming errors; return a result for outcomes that the caller should
  expect, such as no answer in the documents.
- Every search implements `ISearch` and is added to `RagContractTests`, so that all of them
  keep the same promises.
- Test names say the behaviour in words and start with the id of the criterion, such as AC1.
- Tests need no key and no network. Those for PostgreSQL need `RAG_TEST_POSTGRES`, and are
  skipped without it. Say so if you did not run them.
- Do not add a NuGet package unless the spec names it.
- Indent private methods one level deeper than public ones. `dotnet format` undoes this, so
  do not run it on whole files.
- At most three parameters, not counting a `CancellationToken`. Put values that belong
  together in a record.
