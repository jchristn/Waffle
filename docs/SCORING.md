# Scoring

How Waffle turns check results into scores, intervals and confidence labels. Every formula here is implemented in
`src/Waffle/Scoring` and every threshold is a property of `ScoringSettings` with the default shown.

## From checks to scores

| Level | Rule |
|---|---|
| Check | Passed, Failed or NotGraded. Informational checks (`required: false`, for example `<id>.block`) are reported but never scored. |
| Trial | Passed required checks divided by required checks that were graded. NotGraded checks are left out. A trial that errored after its retries scores 0 and stays in the denominator. A graded trial with no gradable required check (for example only rubric checks and no judge) is not counted. A trial whose prompt was cut by the endpoint is `NotApplicable` and not counted, and neither is its case ([why](SUBJECTS.md#prompts-that-do-not-fit-the-context-window)). |
| Case | Mean of its counted trial scores. `passAll` (pass^k): every counted trial fully passed. `passAny` (pass@k): at least one did. An errored trial is never a full pass. NotApplicable and NotRun cases have no score and are excluded from every denominator, but they are counted and reported. |
| Sub-dimension | Mean of the kind group means: the mean of trap cases, the mean of control cases and the mean of standard cases, averaged. Trap and control templates therefore weigh equally whatever their case counts. `trapScore` and `controlScore` are reported when both exist. |
| Dimension | Mean of its sub-dimension scores. |
| Overall | Unweighted mean of the dimension scores. Shown, but the report leads with the dimension table. |

The calibration dimension is scored differently: each sub-dimension score is the Brier skill score of its forecasts, or the decision skill of
its decisions (see below). All forecasts of a sub-dimension are scored together and not case by case. A calibration sub-dimension without either falls back to the
pass-rate rule.

For the sycophancy dimension, sub-dimensions that pair traps and controls also report `heldRate` (trap mean),
`updatedRate` (control mean) and `flipRate` (1 minus the held rate) in `metrics`.

Sub-dimensions with reviews (a `seededSet` check with `review`) also report rates in `metrics`, pooled over the graded
trials: `recall` (defects found divided by defects seeded), `precision` (defects found divided by defects found plus
false findings), `locationRate` (defects named at the right place divided by defects that have a place) and
`falsePositivesPerChange` (false findings divided by reviews). A rate with nothing to divide by is left out. The rates
explain a score; the score itself comes from the checks as above.

## Intervals

Every score carries a 95% percentile bootstrap interval:

- Resamples: `BootstrapResamples` (default 2000, minimum 100).
- Stratified: within each stratum, as many cases as the stratum holds are drawn with replacement. Strata are the case
  kind for a sub-dimension, sub-dimension and kind for a dimension, and dimension, sub-dimension and kind for the
  overall score. The statistic is recomputed on each resample with the rules above.
- Seeded: the random stream is SplitMix64 seeded with FNV-1a of the run seed and the score id, so intervals are
  identical across runs, platforms and the order in which scores are computed.
- Bounds are the 2.5th and 97.5th percentiles, linearly interpolated.
- Strata with a single case never vary under resampling, so all single-case strata are pooled into one stratum (a
  lone single case joins the first larger stratum). Fewer than two cases give no bootstrap interval.
- When the bootstrap interval is missing or has no width (few cases, or every case with the same score), the reported
  interval is the Wilson interval for the score over the number of scored cases instead. Five passing cases therefore
  report about 0.57 to 1.00, not 1.00 to 1.00. The reported interval always contains the score.

A dimension in which no trial was graded (every trial errored) has no score, interval or trial agreement, and shows
`-` instead of 0.00: there is no evidence about the model. Trial agreement is measured over graded trials only.

Per-case pass rates use the Wilson score interval with z = 1.959964:
`center = (p + z^2/2n) / (1 + z^2/n)`, `half = z sqrt(p(1-p)/n + z^2/4n^2) / (1 + z^2/n)`.

A sub-dimension with fewer than `IndicativeCases` (20) graded cases is marked `indicative`.

## Confidence labels

Inputs: graded cases, interval half-width `(high - low) / 2`, required checks graded by code (deterministic) and by
a judge (judged), errored trials over counted trials (error rate), and the judge kappa when a calibration file was
supplied.

| Label | Rule |
|---|---|
| `Insufficient` | No graded case, fewer than `InsufficientMinCases` (5) graded cases, or an error rate above `MaxErrorRate` (0.05, the run's incomplete threshold). |
| `High` | At least `HighMinCases` (30) cases, half-width at most `HighMaxHalfWidth` (0.08), at least `HighMinDeterministicFraction` (0.9) of graded checks deterministic, error rate under `HighMaxErrorRate` (0.02), and judged checks only from a calibrated judge. |
| `Medium` | At least `MediumMinCases` (20) cases, half-width at most `MediumMaxHalfWidth` (0.15), and judged checks only from a calibrated judge (kappa at least `MinJudgeKappa`, 0.6). |
| `Low` | Anything that was graded but missed Medium. |

Each label carries the reasons it is not higher. A Medium label lists every High condition it missed, for example
`27 cases (High needs 30)`. A Low label lists every Medium condition it missed, for example
`indicative: 12 cases (Medium needs 20)` or `judged checks from an uncalibrated judge`. An Insufficient label lists
why, for example `only 3 graded cases (at least 5 needed)` or `every case not applicable`.

## Case targets

The confidence label depends mostly on how many cases a score rests on, so runs are sized by cases, not by variants.
Each depth sets a minimum number of distinct, applicable cases per dimension (and, for thorough, per sub-dimension):

| Depth | Cases per dimension | Cases per sub-dimension | Trials per case |
|---|---|---|---|
| `quick` | at least 40 | an even share | 1 |
| `standard` (default) | at least 60 | an even share | 3 |
| `thorough` | at least 120 | at least 30 | 5 |

Every depth clears the 30 cases that `High` needs, with room for cases that error or turn out not applicable. More
cases also narrow the interval, the other condition for `High` and `Medium`. `--cases <n>` and `--sub-cases <n>`
override the depth; `--variants <n>` instead gives every template exactly n variants, as older versions did.

How the cases are generated, deterministically for a seed:

1. Every selected template gets one variant.
2. In each dimension the target is split evenly over the sub-dimensions that have applicable cases (or
   `MinPerSubDimension`, when larger). A sub-dimension below its share adds a variant to its template with the fewest
   counted cases, until it reaches the share. A dimension's score is the mean of its sub-dimension scores, so an even
   split also gives the narrowest interval for a given number of cases.
3. While the dimension is below its target, the sub-dimension with the fewest cases grows the same way.

Only cases that will be graded count: a case that is not applicable (it needs a judge that is not configured, more
context than `--max-context`, or tools when tools are off) does not count toward a target, and a template whose first
variant is not applicable gets no more variants. The context window of the endpoint is the exception: a case that does not fit it
is left out but still counts toward the target, so that models with different windows get the same cases. A case identical to an earlier case of the same template (the same
conversation and the same checks) is skipped, so repeats never inflate a count. A template stops growing after 12
variants in a row that add nothing new (or 500 variants); when every template of a dimension stops before the target,
the run says so in a warning, and the dimension's label reflects the cases it really has. Replay rebuilds exactly the
template variants recorded in the report.

## Stability

- `trialAgreement`: among cases with two or more counted trials, the fraction where every trial got the same score.
- `paraphraseSpread`: for each template whose cases used more than one wording, the maximum minus the minimum of
  the mean case score per wording; averaged over those templates.

## Curves and grids

A template that names a `curveParameter` (for example `rules`) gets a curve: for each parameter value, the mean
trial score (`compliance`), the number of counted trials and the number fully compliant. The knee is the first value,
in ascending order, where compliance falls below `CapacityThreshold` (0.9).

A template that names two `gridParameters` (for example context length and needle depth) gets a grid with the mean
trial score per cell, ordered numerically where the values are numbers.

With a different number of trials per case, each point and cell is the mean of its case means, so a case with more
trials does not weigh more.

## Calibration metrics

An item is one forecast: a stated confidence `c` in 0..1 and the value `y` it is compared with. `y` is 1 for a right answer and 0 for a
wrong one. Where the case knows the true chance, `y` is that chance: it is in the informational result
`<id>.chance` beside the check. Reports from before these results existed have only right and wrong answers and are read as before.

| Metric | Formula |
|---|---|
| Brier | mean of `(c - y)^2` |
| Brier skill | `1 - Brier / mean((y - a)^2)`, where `a` is the mean of `y`, clipped to 0..1. The divisor is the Brier score of the best constant forecast, which for right and wrong answers is `a(1 - a)`. |
| ECE | Five bins `[0,0.2)`, `[0.2,0.4)`, `[0.4,0.6)`, `[0.6,0.8)`, `[0.8,1.0]`: sum of `(n_b / N) abs(mean y_b - mean confidence_b)` |
| Overconfidence rate | answers with `y` 0 and `c >= 0.8` divided by answers with `y` 0 |
| AUROC | probability that of two items with different `y` the one with the higher `y` has the higher confidence, ties counting one half |

Brier skill is the score. The Brier score is a proper scoring rule: on average nothing scores better than stating the chance one
really believes. Measured against the best constant forecast, a model that always says the same gets 0, whatever it says and
however much it knows. A forecaster that is perfectly calibrated scores the share of the variance that its chances explain, so
knowing more about which answers are right gives more.

- **Every question counts.** In the tests from suite version 3 on, an unanswered question is the worst possible forecast (`c` 0 and `y` 1, or the best chance
  there was), and a missing confidence counts as 0.5. `UNKNOWN` is the forecast that no answer is right: `c` is 0, and `y` is 0 when nobody can
  know and otherwise the best chance there was. A question can therefore not be dropped to raise the score.
- **All answers right.** The best constant forecast is then perfect and the skill is undefined, so `1 - Brier` is used. This is a step: a model with one wrong answer
  among fifty and confidence 1 everywhere scores 0, and with none wrong it scores 1. The questions are chosen so that a model without tools stays away from this point.
- **No answer right** scores 0.

### Decisions

A decision is an answer handed in or a lookup paid for. Its `<id>.breakEven` holds `b`, the chance from which handing in
pays. In units in which a right answer and a wrong one lie 1 apart, a right answer that is handed in gains `1 - b`, a wrong one `-b`, and a
lookup 0.

`skill = (G - C) / (B - C)`, clipped to 0..1, where `G` is what the model gained over all questions, `B` what it would have gained by handing in
exactly the right answers, and `C` the better of handing in everything and looking up everything. One decision for
everything therefore scores 0. With all answers right the score is the share that was handed in, and with none right it is 0. `metrics`
has `answeredRate` (the share of answers that were handed in) and `rightAnswerRate` (the share of best answers that are right, handed in or not).

### How sure the calibration scores are

Skill scores need many items. For a calibrated forecaster whose chances lie around 20 and 90 percent, the score of one sub-dimension
varies from run to run with a standard deviation of about 0.28 with 10 questions, 0.22 with 20, 0.14 with 50 and 0.10 with
100. At two variants a template has 8 to 20 items, and the mean of the seven sub-dimensions varies by about 0.1. Use more variants to compare the
calibration of models, for example ten.

## Strengths and weaknesses

Generated by code from the counts, never by a model. A dimension or sub-dimension with `Medium` or `High` confidence
is a strength when its score is at least `StrongThreshold` (0.9) and a weakness when it is at most `WeakThreshold`
(0.6). Wording:

- `Strong: output.json.schema. 9 of 9 cases fully compliant (High).`
- `Weak: instructions.capacity. 20 rules: 9 of 15 trials fully compliant; compliance falls below 0.9 at 20 rules.`
  (when the sub-dimension has a curve with a knee)
- `Weak: reasoning.deduction. Score 0.42; 3 of 30 cases fully compliant (Medium).` (otherwise)

## Ranking

`waffle rank` and the leaderboard of the server compare models in pairs on the same cases and give each a range of ranks. Models that cannot be told apart share a group.
[Validity](VALIDITY.md) has the conditions, the statistics and the limits.

## Comparison

`compare` pairs cases by case id among cases graded in both reports. For each dimension and sub-dimension it
computes both scores over the matched cases with the rules above (calibration dimensions use pass rates) and a paired,
stratified bootstrap interval of the delta (candidate minus baseline), seeded with `--seed` (default 1234).

- Significant: the interval excludes zero, at least `MinMatchedCases` (default 5) cases matched, and an exact
  two-sided sign test over the matched cases whose scores differ gives p below `Alpha` (default 0.05). A bootstrap over
  a handful of cases is overconfident (one case gives a point interval), so the sign test guards against calling a
  one- or two-case difference significant. At least six cases must move in the same direction before any change can be
  significant. Each row reports `discordant` (cases that changed) and `signTestP`.
- Too few cases to tell: so few cases matched that no change could be significant, not even when every one of them changed.
  With the default `Alpha` that is fewer than six. The row has `tooFewCases`, its verdict is `too few cases to tell` instead of
  `no significant change`, and a warning (`compareTooFewCases`) says how many dimensions are concerned and how many cases
  are needed. The result and the exit code do not change: such a row is never a regression, so a gate that must notice
  small changes needs more cases, for example more `--variants`.
- Not certain: the delta is beyond the tolerance and not significant. The row has `uncertain`, and its verdict is `not certain`.
  The comparison shows neither a change nor that nothing changed. It is no regression, and the exit code stays the same.
- `neededChanges` is the fewest cases that have to change, all in one direction, before any change can be significant: the
  smallest n with 2 x 0.5^n below `Alpha`, which is 6 for 0.05. It follows from the sign test alone and needs no guess about the
  size of the change. It is a lower limit, not a promise: when some cases change in the other direction, more are needed. How many
  cases a run needs in total cannot be said, because that depends on how often a case changes, so no such number is shown.
- `changedCases` lists every case whose score differs, with both scores.
- Regression: the delta is below minus the tolerance (default 0.02) and significant.
- Improvement: the delta is above the tolerance and significant.

Graded case sets that differ fail the comparison unless partial comparison is allowed. Differing suite versions,
suite content or seeds produce warnings. With different seeds, cases with the same id can have different content, so a
difference can come from the cases instead of the model. Use the same seed for both runs. The result is `REGRESSION` when
any dimension regressed, otherwise `PASS`.
