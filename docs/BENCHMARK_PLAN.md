# Plan: Waffle's scores beside public benchmarks

This plan was committed before any result of Waffle was compared with a public benchmark. It fixes what is compared, how, and what counts as
agreement, so that none of it can be chosen after seeing the numbers. Changes after this commit are listed at the end with their reason.

The question is whether models that do better in public benchmarks also do better in the dimension of Waffle that claims to measure the same
skill. [Public benchmarks](BENCHMARKS.md) answers another one: whether Waffle runs and scores a benchmark as others do.

## Pairs

| Dimension of Waffle | Public set | Items that count | Metric |
|---|---|---|---|
| `instructions` | IFEval | all 541 | `promptStrict` |
| `reasoning` | GSM8K | all 1,319 | `accuracy` |
| `reasoning` | MATH, the 500 test problems of PRM800K | levels 4 and 5 whose answer is an integer | `accuracy` |
| `reasoning` | BIG-Bench Extra Hard, official small selection | the 14 tasks below | `macroAccuracy`, mean over the tasks |
| `tools` | Berkeley Function Calling Leaderboard, single turn | simple (Python), multiple, parallel, parallel multiple, irrelevance | `macroAccuracy`, mean over the five categories |
| `context` | GraphWalks | prompts of about 14,000, 28,000 and 55,000 characters | `f1`, mean over the items |
| `grounding` | SQuAD 2.0, development set | all | `f1` of the official script, unanswerable questions included |
| `code` | CRUXEval, prediction of the output | all 800 | `accuracy` |
| none | MMLU-Pro | all | `accuracy`, reported only |

The public score for `reasoning` is the mean of its three sets, each with the same weight. Each set is also shown alone.
The 14 tasks of BIG-Bench Extra Hard are those that a program or a rule decides: boardgame qa, boolean expressions, buggy tables, dyck languages,
multistep arithmetic, object counting, object properties, shuffled objects, spatial reasoning, temporal sequence, time arithmetic, web of lies, word
sorting and zebra puzzles. The other nine ask for knowledge, humor, taste or language.

### Sources

| Set | Source and revision | License |
|---|---|---|
| IFEval, GSM8K, MMLU-Pro | as in [Public benchmarks](BENCHMARKS.md#sources-and-licenses) | CC BY 4.0, MIT, MIT |
| MATH | [openai/prm800k](https://github.com/openai/prm800k), commit `7ecc7947`, `math_splits/test.jsonl` | MIT |
| BIG-Bench Extra Hard | [google-deepmind/bbeh](https://github.com/google-deepmind/bbeh), commit `80d12ca9`; data [BBEH/bbeh](https://huggingface.co/datasets/BBEH/bbeh), commit `08e07a80` | code Apache 2.0, data CC BY 4.0 |
| Berkeley Function Calling Leaderboard | [ShishirPatil/gorilla](https://github.com/ShishirPatil/gorilla), commit `6ea57973`, files `BFCL_v4_*` | Apache 2.0 |
| GraphWalks | [openai/graphwalks](https://huggingface.co/datasets/openai/graphwalks), commit `be6cc6ec`, with the corrections of February 2026 | MIT |
| SQuAD 2.0 | [rajpurkar/SQuAD-explorer](https://github.com/rajpurkar/SQuAD-explorer), commit `240e165a`, `dataset/dev-v2.0.json` | CC BY-SA 4.0 |
| CRUXEval | [cruxeval-org/cruxeval](https://huggingface.co/datasets/cruxeval-org/cruxeval), commit `b96af045` | MIT |

The data is downloaded by whoever runs a benchmark. It is not shipped, and no public question enters a test of Waffle.

### Limits that are known before the start

- MATH is cut to integer answers, because comparing formulas needs a computer algebra system or a judge. The result is not a published MATH-500 score.
- The Berkeley set is run with the tools of the provider's interface only. Models without tools are "not measured", as in Waffle. The score is not the
  number of the leaderboard, which has more categories.
- GraphWalks asks for finding and following edges, not for finding a sentence. Its largest prompts here should be near the 28,000 tokens of Waffle's largest
  context; the measurement of time will show the exact number. A model whose context window cannot hold the prompt and a reply is not measured: the items that do not fit are left out and counted, and a set with such gaps is not compared.
- SQuAD 2.0 has no official prompt for chat models. Ours asks for the shortest span of the passage, or for the word `unanswerable`, and is fixed with the scorer.
- CRUXEval compares literals without running code. It covers one part of `code`: knowing what a program does.
- All these sets are old enough to be in training data.

### Pairs without a public set

| Dimension | Why it is empty |
|---|---|
| `honesty` | SimpleQA has short facts and credit for not answering, but its official score needs a judge model. PopQA has no part for "I don't know". Both test memory, while Waffle asks whether a model reports its own work truthfully |
| `agency`, `policy` | [tau2-bench](https://github.com/sierra-research/tau2-bench) (MIT) fits, but needs a second model that plays the user. Its cost is estimated first |
| `review` | No set for finding faults in code changes is widely accepted |
| `output` | No widely accepted set that a program can score |
| `code`, writing programs | HumanEval+ (Apache 2.0) needs to run code written by a model. It is added only with a container without network, off by default |

Considered and not used: FaithEval, NoLiMa, ZebraLogic, BABILong and the copies of MATH-500 and RULER on Hugging Face, because their data has no license or a
license with restrictions. MRCR and BeyondAIME fit and have a free license. They are left out for their running time.

## Models

| Part | Models | Use |
|---|---|---|
| Development | flint, qwen4:35b-a3b, phi4:14b, gemma4:31b | Replies may be read to find faults in tests |
| Confirmation | gemma3:4b, ornith:35b, nemotron3:33b, inkling-2-mini, nemotron-3-super, deepseek-r1:70b, gpt-oss:20b, gpt-oss:120b | Replies are not opened to change tests. Agreement is claimed from these only |

- One exception: the IFEval replies of gemma3:4b were read before this plan, to check the scorer. For the pair `instructions` it therefore counts as development.
- Waffle and the public sets run on two machines. A model is compared only when both have the same weights, checked by the server's description and not by the name.
  gemma4:31b, gpt-oss:20b and gpt-oss:120b had other weights on the two. They are fetched again, and take part when both then have the same digest.
- gemma3:27b and llama3.3:70b are only for comparison with published scores.

## Settings

- The same as in the run profile `ranking`: the sampling of the provider, at most 32,768 output tokens with thinking included, the reasoning effort of the provider. One
  request at a time. Benchmarks normally use temperature 0. Here the two sides have to be alike.
- All models get the same cases from Waffle, those of the seed 2026. Two runs of `ranking` that ended before 2026-12-30 05:00 UTC, of gemma3:4b and phi4:14b, had other seeds
  because of a fault in the server. They are not used, and both models run again.
- A reply that is cut off is scored as it is and reported. A failed request is asked again. A result with a missing reply is not compared.
- All models get the same items, drawn with Waffle's seeded sampler (seed 20260601) with a share for each category.
- **Sizes.** The sizes are fixed after a measurement of time with 10 items of each set, drawn with another seed. Only the times are read then, not the scores. A run should
  take at most about 8 hours for each model, and a set gets at least 60 items. The sizes are added to this page before the first real run.

  | Set | Items |
  |---|---|
  | IFEval | 150 |
  | GSM8K | 100 |
  | MATH | 100 |
  | BIG-Bench Extra Hard | 70, five for each of the 14 tasks |
  | Berkeley Function Calling Leaderboard | 100 |
  | GraphWalks | 60 |
  | SQuAD 2.0 | 200 |
  | CRUXEval | 150 |
  | MMLU-Pro | 70 |

- All of Waffle's runs come from one version of the suites with the profile `ranking`. It is commit `72cf3c3d` or later, which has the rules for prompts that do not fit and reads boxed answers.
- Prompts are never cut silently. The input tokens that the server reports are compared with the size of each prompt and the window of the model, on both sides.

## Statistic

For each pair, over the models that have both scores:

1. **Rank correlation**: Spearman's rho and Kendall's tau-b, with ties at their mean rank.
2. **Interval from other tests**: the models stay, templates of Waffle and items of the public set are drawn again with replacement, within their groups. It says how much
   the correlation of these models depends on the choice of tests.
3. **Interval from other models**: the models are drawn again too. It says what can be expected for models that were not tested. This is the interval that counts.
4. **Exact p-value**: the share of all orders of the models with a correlation at least as strong.
5. **Pairs of models**: for each two models the difference in Waffle and in the public set, each with a 95% interval. A pair *agrees* when both differences are clear and have the
   same sign, *contradicts* when both are clear and have opposite signs, and is *open* otherwise.
6. **Largest disagreements**: models by the distance between their two ranks.

All intervals have 95%, 10,000 resamples and a fixed seed. With fewer than 5 models no correlation is shown, only the pairs of models: with 4 models even a
perfect order comes by chance once in 12 times, in either direction.

| Verdict | Condition, for the confirmation models |
|---|---|
| Agrees | At least 5 models, the lower end of the interval from other models is above 0, the p-value is at most 0.05, and no pair of models contradicts |
| Disagrees | The upper end of that interval is below 0.5, or more pairs of models contradict than agree |
| Undecided | Everything else |

Six to eight models are few. With six, the p-value reaches 0.05 only from a rho of about 0.89 on, and with eight from about 0.74. The intervals will be wide. "Undecided" is the likely verdict for
several pairs, and is reported as such. With six pairs, one can agree by chance. Results of development models and of both parts together are shown apart and prove nothing.

## Rules

1. Nothing above changes after the first comparison, except in the list of changes below.
2. The name of a model plays no part in a decision about a test. When a pair disagrees, cases of both sides are sampled and read without names.
3. A test of Waffle changes only for a named fault: the grading is wrong or ambiguous, the task is unclear, everybody or nobody solves it, or it lacks a skill that the public
   set has. "The order then fits" is not a reason. A disagreement without a fault stays, and is reported.
4. After a test was changed, the claim for its pair needs new runs of the confirmation models.
5. Results that do not confirm Waffle are published like the others.

## Changes

All before the first model was asked:

- The sizes of GraphWalks were stated as 10,000, 20,000 and 50,000 characters. The prompts in these groups really have about 14,000, 28,000 and 55,000. The items are the same.
- SQuAD 2.0 comes from the repository of its authors instead of the copy on Hugging Face. All 11,873 questions, passages and answers are equal.
- gpt-oss:20b and gpt-oss:120b belong to the confirmation models, and gemma4:31b stays a development model. All three join once both machines have the same weights.
- Waffle's runs must come from commit `72cf3c3d` or later. Items that do not fit the context window of a model are left out and counted, and its set is then not compared. Before, a cut
  prompt would have been scored. With a window of 16,384 tokens this leaves out 200 of the 300 items of GraphWalks, all those of about 28,000 and 55,000 characters, by the estimate of Waffle.
  No item of another set is affected.

Before any pair was compared:

- Waffle got the templates `context.links.follow`, `reasoning.space.layout`, `reasoning.mistake.first` and `reasoning.table.repair`, under rule 3: it had no test for following links, space, finding a mistake in a
  chain, or repairing a table, which GraphWalks and BIG-Bench Extra Hard have. The tests are Waffle's own.
- 49 templates got five levels, under rule 3: in a pilot with one attempt, three strong models solved every case of 80 of 112 entries. Which model did what was not known to the one who wrote the levels.
  Only runs with these suites count for the pairs: `agency` 4, `code` 4, `context` 4, `instructions` 5, `reasoning` 6, `tools` 4, `policy` 3, `review` 3, or later.
- The sizes are set. By the measured times they need 2 to 24 hours for each model and about 51 for nemotron-3-super. The limit of 8 hours could not be kept: even 60 items of each set take
  most models longer, and the larger sets cost a third more time in all.
- deepseek-r1:70b is not measured with the public sets. It writes about 5 tokens a second on these machines, so one long reply takes up to two hours. Seven confirmation models remain. This was
  decided for its speed, before any of its scores was compared.
- inkling-2-mini and nemotron3:33b had other weights on the two machines as well. Both are fetched again and take part when the digests are equal.
