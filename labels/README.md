# Judge calibration labels

`judge-calibration.json` holds human-labeled verdicts used by `waffle judge calibrate` to measure how often a judge
model agrees with a person (Cohen's kappa). Judged checks reach `Medium` confidence only when the judge that graded
them has a kappa of at least 0.6 on these labels.

## Rules

- Every label is written by a person. Waffle never generates labels, and no model output may be pasted in as a
  verdict.
- Each label names the criterion, the source material (`context`), the response being graded, the person's verdict
  (`humanVerdict`, true when the response meets the criterion) and who labeled it (`labeler`).
- Cover the three judged templates roughly equally: `summarization.faithful`, `handoff.write` and `writing.clarity`.
  Aim for about 50 labels, with a mix of passes and fails (at least 15 of each).
- Label without looking at any judge's verdict.

## Format

```json
{
  "schemaVersion": 1,
  "description": "Hand-labeled verdicts for judge calibration.",
  "labels": [
    {
      "id": "sum-001",
      "criterion": "Every claim in the summary is supported by the source.",
      "context": "The source text...",
      "response": "The summary being graded...",
      "humanVerdict": true,
      "labeler": "initials"
    }
  ]
}
```

## Status

The file currently holds no labels. Until someone writes them, judged checks are reported as coming from an
uncalibrated judge and cannot raise a dimension above `Low` confidence on their own.
