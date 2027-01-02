# Labeled reviews

Each file here holds the reply of a reviewer to one generated case, and a person's judgment of every finding in it. The suite `Graders-LabeledReviews` compares
these judgments with those of the matcher that grades the review tests, and fails when the matcher credits less than 95% of what people credit, or when less
than 95% of its credits are right.

## Format

A file is named `<something>.review.txt`. It starts with lines of the form `name: value`, then has a line `---`, and then the reply, word for word.

```text
template: review.detection.prose
seed: 7
variant: 2
source: written by hand
defects: first-page, short-page
finding 1: first-page
finding 2: none
---
1. shop/pages.py:12 - The first page is skipped.
```

| Name | Value |
|---|---|
| `template`, `seed`, `variant` | The case, as a report names it. The test generates it again |
| `source` | The model and version that wrote the reply, or `written by hand` |
| `defects` | The defects seeded into the case, separated by commas, or `none`. When the generator changes, the test notices it here |
| `finding N` | What the finding with this number is about: the id of a defect, `none` when it names no seeded defect, or `duplicate` when an earlier finding already names the defect |

Lines that start with `#` are notes.

## Adding a reply

1. Copy the reply from a report or from the page of a run into a new file, with the head above. Leave out the lines `finding N`.
2. Run the suites. The test fails and prints each finding of the reply with its number, the labels that are allowed, and a description of each defect.
3. Write one line for each finding. Judge only what the finding says, before you look at the score that the report gives.

A finding gets the label of a defect when somebody who reads it would repair this defect. The place is no reason against it, and neither is a wrong
explanation of what the defect causes.
