# Judging

A judge is a second model that grades the few checks code cannot grade. In the built-in suites those are the rubric checks of
`summarization.faithful`, `handoff.write` and `writing.clarity`. Judged checks are labeled `judged: true` in every
report.

## Without a judge

Rubric checks are `NotGraded` with the evidence `no judge configured`. They are left out of trial scores, the
dimensions are scored on their deterministic checks, and the not graded items are listed in the Markdown report.

## How the judge is called

- The judge is its own subject (`SubjectJudge` wraps any `ISubject`), never the model under test.
- Temperature 0 is sent, unless the run profile sets another or the model takes no temperature. The output limit is `JudgeOptions.MaxTokens` (default 4096, so a reasoning model has room to write
  a verdict after thinking). An empty reply is retried with twice the budget, up to 32768 tokens.
- The prompt is fixed and versioned (`JudgePrompts.Version`, currently 1). The system prompt asks for a strict grader
  that does not reward length or confidence. The user prompt gives the criterion, the context (the case's
  `args.context`, or the user prompt of the turn) and the response, and asks for exactly two lines:

  ```
  VERDICT: PASS or VERDICT: FAIL
  EVIDENCE: a short quote from the response that supports the verdict
  ```

- The verdict is read from the last `VERDICT:` line. Transient subject errors (429, 5xx, timeouts) and unparseable
  replies are retried up to `JudgeOptions.MaxRetries` (default 3) times with exponential backoff starting at 500 ms.
  When no verdict comes back, the check is `NotGraded` with the error as evidence, and the report gets a warning
  ("The judge failed on N of M judged checks ...") so a judge problem is never silent.
- Every judge request is counted in `usage.judgeRequests`, with its tokens in `usage.judgeInputTokens` and `usage.judgeOutputTokens`. They
  are estimated when the judge reports none. `usage.judgeCostUsd` needs `JudgeOptions.Pricing`; without it the cost of the judge is
  unknown, not zero. On the command line, `--judge-price-input` and `--judge-price-output` set the prices. The other fields of
  `usage` are about the model only. Reports show the totals with the judge and without it.

## Limits and the judge

The token, request and cost limits of a run count the judge too, at the judge's own prices. A judge request that could pass a
limit is not sent. The run then stops as it does for the model: it is incomplete with the code `budgetReached`, and the message says
that the judge was included. A trial that has its answer but not its verdict gets no score. It counts as not run, so
`waffle resume` with a higher limit runs it again, and its answer is paid for again.

A cost limit needs prices. When the judge has none, the run warns (`judgeUnpriced`) and counts only its tokens and requests.

`"limits": { "includeJudge": false }` in a run profile, or `--limits-without-judge`, makes the limits count only the model
under test. The judge can then use any amount.

## Votes

A judge can be asked several times about the same check: `--judge-votes 3`, `votes` in a [run profile](RUN_PROFILES.md)
or `EvaluationRequest.Votes`. The number is odd, 1 to 15, and 1 is the default.

`--judge-vote-policy`, `votePolicy` in a run profile, says how they decide:

- `majority` (the default) passes with more than half of all votes and fails with more than half against.
- `unanimous` passes when every vote passes and fails with one vote against.
- A vote that ends in an error counts for neither side. When the rest cannot decide, the check is not graded.

With more than one vote the report keeps each one in the check's `votes` (verdict, evidence, error) and the share that
agrees with the larger side in `voteAgreement`. Low agreement means that the criterion or the judge is unsteady. At
temperature 0 votes are often identical; set a judging temperature in a run profile to see how firm a verdict is.

A run profile can also name another judge for a dimension, sub-dimension or template, and turn judging off for one
with `"enabled": false`. When several judges grade, confidence uses the lowest kappa.

## Model families

`ModelFamily.Detect` maps a model name to a family by prefix after splitting the name at `/`, `.`, `:` and `@`:

| Prefix | Family |
|---|---|
| `claude` | anthropic |
| `gpt`, `chatgpt`, `codex`, `o1` to `o9` | openai |
| `gemini`, `gemma` | google |
| `llama` | meta |
| `qwen`, `qwq` | qwen |
| `mistral`, `mixtral`, `codestral`, `ministral`, `magistral`, `devstral` | mistral |
| `deepseek` | deepseek |
| `phi` | microsoft |
| `grok` | xai |
| `command` | cohere |

A judge from the same family as the subject is allowed but adds a warning to the report. `--judge-family` overrides
the detected family.

## Calibration

`waffle judge calibrate --labels labels/judge-calibration.json` grades human-labeled verdicts with the judge and
reports Cohen's kappa:

`kappa = (po - pe) / (1 - pe)`, where `po` is the observed agreement and
`pe = pj ph + (1 - pj)(1 - ph)` with `pj` and `ph` the pass rates of the judge and the human. Kappa is undefined (null)
when `pe` is 1. Labels the judge cannot grade are counted as errors and left out.

A judge is calibrated when kappa is at least 0.6. The labels must be written by a person; Waffle never generates them.
Label file format (comments and trailing commas allowed):

```json
{
  "schemaVersion": 1,
  "description": "Hand-labeled verdicts",
  "labels": [
    { "id": "sum-001", "criterion": "Every claim is supported by the source.", "context": "source text",
      "response": "summary text", "humanVerdict": false, "labeler": "initials" }
  ]
}
```

Pass `--judge-calibration <file>` on a run to record the judge's kappa in the report (`judge.kappa`). Without it the
judge is uncalibrated and its checks cannot reach `Medium` confidence.

## Known biases

- Judges inherit their own model's errors and blind spots; that is why judged checks are few and labeled.
- Same-family judges tend to favor their family's style.
- The built-in suites have no pairwise rubric checks, so position bias does not arise; any later pairwise check runs in both
  orders.
