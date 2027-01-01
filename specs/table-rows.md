# Spec: find what stands in a table, and give the model more passages

Status: the owner approved this version, with AC39 to AC43, on 2027-01-01. AC32 to AC38 belonged
to a spec that was dropped. Risk: medium (every search changes).

## Goal
Questions whose answer stands in a table get an answer. Today a long table is one passage about
ten different things, so the search cannot place it, and the model never sees it.

## Acceptance criteria
- **AC39** Each row of a Markdown table is a passage of its own, with the header row above it. It
  keeps the file path and the heading of its section.
- **AC40** Text before and after a table is split as before, and no word is lost. A table inside a
  code block is code, and stays as it is.
- **AC41** A table row with more than 200 words is split as in AC2, and each part has the header row.
- **AC42** The model gets at most 12 passages instead of 5. This changes AC3.
- **AC43** In PostgreSQL, the next update replaces the old passages. Nobody has to do anything.

## Design
- `MarkdownSplitter` recognises tables: a header row, a line of dashes, and the rows below it.
  The line of dashes itself is left out. A table with more than 100 words in its header is read as text.
- `SearchRag.MaxPassages` becomes 12.
- The README recommends `hybrid` with the local model. `keyword` stays the default, because it
  needs no download.

## What an experiment showed
On 2027-01-01, with 25 questions that have an answer in the documents of another repository, and
10 that have none. Each was asked 3 times, with the local embedding model and a small Claude model.
"Right" means: the expected file is cited, and the expected facts are in the text.

| Setup | Right, of 75 | Invented answers, of 30 |
|---|---|---|
| Today: vector, 5 passages | 48 | 0 |
| Vector, 12 passages | 60 | 1 that ignored the question |
| Vector, 12 passages, table rows | 65 | 0 |
| **Hybrid, 12 passages, table rows** | **69** | **0** |

In the last setup, all 6 other runs said "not found". None of them gave a wrong answer.

**How far to trust it:** an agent wrote the code, the questions and the expected answers. 10 of the
25 questions were written before the second setup was tried, but table rows were chosen after
seeing which of them failed. The documents have many tables, so others may gain less. No person
has judged the answers.

## Out of scope
Table rows of other formats, a limit for weak matches in the keyword search, and the test of the
answers as a part of this repository.

## Assumptions
- More passages cost more for each question: about a third more in the experiment.
- Tables with few words make many small passages. The first update of the database takes longer.
