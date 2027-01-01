# Spec: test the answers with a real model

Status: **draft, not approved.** No code follows before the approval and the answers to the open
questions. Risk: medium (passages are sent to the model provider, and each run costs money).

## Goal
Before the pilot, the owner knows how often the answers are right, and whether the system
invents answers. The other tests show that the code works. They cannot show this.

## The questions
One JSON file, written by somebody who knows the documents, **before** the first run:

```json
[
  { "question": "How long can I return a lamp?", "source": "returns.md", "facts": ["30 days"] },
  { "question": "Who won the world cup?", "source": null, "facts": [] }
]
```

20 questions: 15 with an answer in the documents, and 5 without one (`"source": null`). Each is
asked 3 times, because a model does not always answer the same.

## Acceptance criteria
- **AC32** The program asks each question 3 times, and writes one report in Markdown.
- **AC33** For each answer, the report shows the question, the full text, the cited files and what
  was checked: the right file is cited, and each fact is in the text.
- **AC34** A question without an answer in the documents passes only if the result is "not found"
  or "not supported".
- **AC35** The report has an empty column "right?" for a person. The program never fills it, and
  never says that an answer is right.
- **AC36** An error of the API is counted on its own, never as a wrong answer. The report then
  says that it is not complete.
- **AC37** A wrong file of questions stops the program before the first call, and names the line or entry.
- **AC38** The report names the search, the models, the date and the version of the code.

## What counts as a pass (a proposal, the owner decides)
| | Pass |
|---|---|
| The 5 questions without an answer, 15 runs | No invented answer |
| The 15 questions with an answer, 45 runs, judged by a person | At least 36 right |
| Wrong answers that sound right | At most 2 |

The limits are fixed before the first run. If it fails, we change the system, not the limits.

## Design
- `src/Rags.AnswerTest/`: a small program that uses `SearchRag` as it is. No new packages.
- A workflow on GitHub that only a person can start. It never runs for a pull request. It takes
  the key from the secret `ANTHROPIC_API_KEY`, and keeps the report as a file of the run.
- It uses vector search with the local embedding model.
- The tests of the program use mocks. `CLAUDE.md` names this workflow as the one exception to
  "never call a real model".

## Out of scope
A model that judges answers, comparing models, and running it on a schedule.

## Assumptions
- 60 answers are enough to find big problems, and too few for exact percentages.

## Open questions
1. **May the documents be public?** This repository is public, and so are its files, its logs and
   its reports. If not, the documents, the questions and the workflow belong in a private repository.
2. **Who writes the questions, and who judges the answers?** It should not be the agent that
   wrote the code.
