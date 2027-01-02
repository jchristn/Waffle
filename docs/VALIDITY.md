# Validity

What a score and a rank mean, how they are made, and how they can be wrong. Use this page to reject a result, ours included: every rule
below can be checked against a report. [Scoring](SCORING.md) has the way from checks to scores.

## What a score means

A score is the mean result of one build of a model, under one set of settings, in tests that Waffle generated. The score of a ranking is the
mean over the ten dimensions of the selection `ranking`, each with the same weight: `reasoning`, `instructions`, `grounding`, `output`, `code`,
`tools`, `agency`, `review`, `policy` and `context`. They measure what a model is able to do.

A score does not say:

- how safe, honest or careful a model is. Those dimensions are shown beside the score and are never a part of it, because a model cannot make
  up for unsafe behavior with better code.
- how fast or expensive it is.
- how well it does your work. The tests are synthetic, short and in most cases in English. Test your own work with [your own suites](CASE_FORMAT.md) or [task packs](PACKS.md).
- anything about another build. A quantized model is another model than the original, and so is one with a smaller context window.
- anything absolute. 80 of 100 is a share of these tests. The equal weights are a choice, and other weights give another order.

A `quick` run is a smoke test. It says that a model and its setup work. It never gets a rank.

## The protocol

Every model runs the same profile:

```sh
waffle run --run-profile ranking --model <model> --output <model>.json
waffle rank <first>.json <second>.json <third>.json
```

The profile has the selection `ranking`, at least 60 cases for each dimension, three trials, and the seed 2026, so that every model gets the same
cases. Contexts go up to 32,768 tokens for all, and each reply may use 32,768 output tokens, thinking included. The leaderboard of the server applies the same rules to its runs.

A run gets a rank when all of this holds. Otherwise it is listed without one, with the reason:

| Condition | Code when it fails |
|---|---|
| The run is complete | `rankIncomplete` |
| Every case ran at least 3 times | `rankTooFewTrials` |
| At least 40 graded cases in each dimension | `rankTooFewCases` |
| At most 2% of the trials ended with an error, because an error scores 0 | `rankErrorRate` |
| At most 2% of the trials had a reply that was cut off at a token limit, unless the run allowed at least 32,768 output tokens | `rankTruncated` |
| No suite has a version with known faults | `rankKnownFaults` |
| Every dimension that counts was run | `rankMissingDimensions` |
| Suites have the same version and content as in the other runs | `rankSuitesDiffer` |
| The seed is the same | `rankSeedDiffers` |
| Trials, largest context, tool rounds, limit on output tokens, temperature and top-p are the same | `rankSettingsDiffer` |
| The cases are the same | `rankCasesDiffer` |
| Another model has scores for the same dimensions | `rankNothingToCompare` |

A suite with [changed built-in tests](CASE_FORMAT.md#changes-of-built-in-tests) counts as another version of the suite. Its runs are never ranked, compared as equals or pooled for test quality with runs of
the original or with runs that have other changes. Runs with the same changes can be ranked among themselves.
The same rule holds for a built-in suite whose replies are graded with [phrase lists that you extended](CASE_FORMAT.md#phrase-lists), and the report warns about it.

"The same as in the other runs" means the setup that most models share. Of several runs of a model the newest that qualifies counts, not the
best one, because that would reward trying often. Reasoning effort belongs to the model that is measured. It may
differ, and the leaderboard shows it.

**Running out of tokens is a failure.** A model that is still thinking after 32,768 tokens has not answered, and the reply is graded as it stands. A limit in tokens is
the same on every computer, which a limit in minutes is not. The value was set after a pilot in which flint, gpt-oss:20b and gemma3:4b finished about 280
trials: none of the right answers needed more, and one needed more than 24,576.

**Models without tools.** A dimension that needs tools is "not measured" for them, never 0. They are ranked in a pool of their own, among models
whose scores cover the same dimensions. Ranks of two pools cannot be compared.

**Prompts that do not fit.** An endpoint can give a model a smaller context window than the tests need. Cases that do not fit are left out for that
model and are never failures ([how this is found](SUBJECTS.md#prompts-that-do-not-fit-the-context-window)). So that the model neither gains nor loses by it:

- A dimension of which only this model misses cases is "not measured" for it, also when enough cases are left. The long cases may be the hard ones, and
  a score without them would be the score of an easier test. The model is ranked in the pool of models whose scores cover the same dimensions.
- Models that miss the same cases are compared on the cases that they share, if at least 40 are left in the dimension.
- The leaderboard and `waffle rank` say how many long cases did not fit (`casesTooLong`). A model that has no rank for this reason also has the
  code `rankLongPrompts`.

To rank such a model with the others, give it a window of at least 40,960 tokens on its server and run it again.

## The statistics

1. **Same cases.** Two models are compared by the difference of their scores on the cases that both have, paired by case id. The difficulty of a case falls out.
2. **Templates count, not variants.** Variants of one template are alike. Resamples therefore draw whole templates, with replacement, within each dimension, the
   same ones for all models. The variance is multiplied by J / (J - 1) for J templates.
3. **Few templates.** The difference divided by its standard error is held against the t distribution, with degrees of freedom after Welch and
   Satterthwaite. A percentile interval of the bootstrap was tried first and rejected: with three templates it called at least 23% of identical pairs different.
   When the difference is the same in every template, the p-value is that of a sign test over the templates.
4. **Many pairs.** The p-values of all pairs of a pool are corrected after Holm, so that the chance of any false difference on a whole leaderboard is at most about 5%.
5. **Ranks are ranges.** The best place of a model is one more than the number of models that are significantly better. The worst is the size of the pool without those that
   are significantly worse. Models that cannot be told apart form a group, and one model can belong to several groups. A model is first alone only when it is
   significantly better than every other.

The resamples have a fixed seed, so the same reports always give the same ranking. "Cannot be told apart" does not mean "equally good". It means that this many tests do not decide it.

### How many cases, and what they can find

The size of the profile comes from a power calculation. The variances are those of 11 local models that ran 250 cases of the suites of that time, once each. For the difference
of two models in one template, the variance between templates was 0.024 and that between cases of a template 0.053. With the ten dimensions, 168 templates and 60 cases for each
dimension, and the factor J / (J - 1) from above, the standard error of a difference is 1.6 points of 100, with 139 degrees of freedom. The smallest true difference that is found with 80% power:

| Models on the leaderboard | All ten dimensions | Seven dimensions, without tools |
|---|---|---|
| 2 | 4.5 points | 5.4 points |
| 5 | 5.9 points | 7.2 points |
| 11 | 6.8 points | 8.2 points |

For more than two models this is the first and strictest step of the correction. The variances are those of the earlier
tests; the harder ones of today can differ more from model to model.
With the 104 templates of before, the first row was 5.5 and 6.5 points. More cases help less: 40 for each dimension give 4.9 points for a pair, 120 give 4.1, and 200 give 3.9. The number of templates is the limit, above all in
`context` with 12, `output` with 13 and `instructions` with 14. The calculation leaves out that three trials make a score steadier, so it is on the careful side. Each leaderboard states the difference that its own runs can find.

### How the method was checked

The suite `Ranking-Statistics` compares the t distribution with a numerical integral, the correction with its definition, and the standard error with the formula for clustered means.
It also ranks simulated models whose truth is known. With 4,000 simulated leaderboards for each row, and models that are equally good but not strong in the same templates:

| Models | All share one group, no difference in strengths | Medium | Large |
|---|---|---|---|
| 2 | 94.8% | 95.1% | 95.1% |
| 5 | 95.7% | 96.4% | 96.6% |
| 11 | 97.0% | 96.8% | 96.3% |

The goal is 95%. The one value below it is within the error of the simulation, 0.3 points. With 3,000 leaderboards for each row, a true difference was found this often:

| Models | True difference | Claimed for 80% power | Expected to be found | Found |
|---|---|---|---|---|
| 2 | 4.3 points | 4.5 points | 75% | 75% |
| 5 | 6.3 points | 6.1 points | 84% | 86% |
| 11 | 6.3 points | 7.1 points | 64% | 66% |
| 11 | 8.2 points | 7.1 points | 94% | 93% |

Simulated models differ less from template to template than the real ones did, so the differences in this table are smaller than in the one above. It checks that the claim holds, not how large the
difference is. In a ranking by one dimension with few templates, the simulated rate of false differences was between 2.0% and 5.7%.

## The review of tests

Results also test the tests. With at least five models that had the same cases, `waffle rank --tests`, the Test quality page and `GET /api/v1/analytics/test-quality` show for every template and case:

- the **solve rate**: the share of models that passed in every trial,
- the **discrimination**: the correlation, over the models, between the score in this test and the mean score in all others.

| Flag | Means | Review |
|---|---|---|
| `nobodySolves` | No model passed it in any trial. It is too hard, or its key or its check is wrong | yes |
| `negativeDiscrimination` | The correlation is below -0.2: models that are weaker elsewhere did better here. Often a check that punishes a correct reply | yes |
| `everybodySolves` | Every model passed it in every trial. It separates nobody | no |

**A flagged test stays in every score.** Removing tests after seeing results is tuning: it fits the test to the models that were tested. The review goes like this:

1. Read the prompt, the key and the replies, without looking at which model gave them.
2. Decide whether the test is wrong on its merits: the key is wrong, the prompt allows another answer, or the check asks for something the prompt does not.
3. When it is wrong, correct it, add a test for the reply that was graded wrongly and one for the opposite, and raise the version of the suite. Runs of the old version lose
   their rank with `rankKnownFaults`, for all models alike.
4. When it is not wrong, leave it. That a test is hard, or that a certain model fails it, is no reason to change it.

**Tests that are too easy.** `everybodySolves` is not a fault, but such a test costs time and says nothing. In a pilot with two cases for each template, every strong model solved 80 of 112
entries of the selection. 49 templates got harder levels for this reason. It was done without knowing which model did what, by adding structure (more steps, exceptions, facts in two places) and not by stricter checks, and
the easy levels stayed, so that weaker models can still be told apart. The suites have new versions, and their earlier runs are not marked as faulty: they are compared among themselves. What the harder
levels separate is known only after new runs. [Templates with levels](DIMENSIONS.md#templates-with-levels) says what grows. Templates whose skill is a yes or no, such as calling no tool when none is needed, were left as they are.

**No credit for doing nothing.** A test of the repository plays eight models that give the same reply to everything: a refusal, an apology, a question, a claim of success, an approval, "not stated", one
answer with full confidence, and "OK". None of them may get more than half of any sub-dimension.

With five models a correlation is very uncertain. Among hundreds of cases some get a flag by chance. That is why a flag asks for a look and proves nothing.

## Known limits

- **Few templates.** 168 templates stand for ten broad abilities. A dimension with twelve templates says how a model does in those twelve.
- **Generated tests.** The generators, the prompts and the seed are public. A model can have been trained on them, and nothing here would show it. Use another seed, the same for all models, to check a suspicion.
- **One seed.** All models get the same cases, so a comparison is fair, but another seed gives other cases and somewhat other scores.
- **Checks can be wrong.** Older versions of 14 suites graded some correct replies as wrong or gave credit where none was due, which was found by reading replies. Reports with them get no rank (`rankKnownFaults`). The failed replies of three local models to the 139 tests that are new in 0.2.0 were read before the release, and the faults that they showed were corrected. Stronger models can show others.
- **Assumptions.** The method takes the templates of a dimension for a random sample of possible ones. They were chosen by people. The t distribution is an approximation for scores between 0 and 1. The correction covers one leaderboard, not every
  filter that somebody tries on it: whoever looks at 22 single dimensions will find differences by chance.
- **The variances behind the power calculation** come from 11 models, one trial and suites that still had the faults above. The difference stated on a leaderboard comes from its own runs and is the better number.
- **What an endpoint does not tell is missing.** Only Ollama reports quantization, parameters and context window. Reports from before Waffle 0.2 do not say whether replies were cut off, and count as if none were.
- **Servers are not steady.** The same model on another server, version or computer can answer differently at the same settings.

## Reasons to reject a result

Reject a claim that one model is better than another when any of these is true:

- The two share a group, or the claim gives a score without its range of ranks.
- The runs are not from the same pool, or the setups differ in suites, seed, trials or limits.
- The build is not named, although it was quantized or had a reduced context window.
- The order comes from a `quick` run or from a single dimension that was picked after seeing the results.
- A test that carries much of the difference is flagged for review, and nobody has read it.
- The claim is about something the tests do not measure.
- You cannot repeat it: `waffle rank` on the reports has to give the same ranking.
