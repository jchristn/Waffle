# Public benchmarks

`waffle benchmark` runs public benchmarks through the same requests, retries and limits as every other run, scores them as
their authors do, and compares the result with published scores of the same model. It answers one question: does Waffle
measure what others measure? If the numbers for a known model are right, the path from the request to the score works.

The [plan](BENCHMARK_PLAN.md) says how Waffle's own dimensions will be compared with public sets. It was written before any comparison.

A benchmark result is a file of its own. It never changes a score, a report or an exit code of `waffle run`.

## Quick start

```sh
waffle benchmark list
waffle benchmark download ifeval
waffle benchmark run ifeval --model phi4:14b --provider ollama --output ifeval-phi4.json
waffle benchmark compare ifeval-phi4.json
```

| Action | What it does |
|---|---|
| `list` | Shows the benchmarks with source, license and citation. |
| `download` | Gets the files of one or more benchmarks from their official source. Files that are there already stay. |
| `run` | Sends every item to a model and scores the replies. |
| `score` | Scores the replies of a result file again, without a model. Useful after a scoring rule was corrected. |
| `compare` | Shows result files beside the published scores of their model, with sources and differences. |
| `correlate` | Takes reports of `waffle run` and result files of several models, and compares the order of the models. See [below](#waffles-dimensions-beside-public-sets). |

Exit codes are those of the [command line](CLI.md#exit-codes). A run in which a request failed exits 3.

## The benchmarks

| Name | Items | Prompts | Scoring |
|---|---|---|---|
| `ifeval` | 541 | The prompts as they are. | 25 kinds of instructions, each checked by a program. Strict and loose, by prompt and by instruction. |
| `mmlu-pro` | 12,032; a run draws 700 | `evaluate_from_local.py` of the authors: chain of thought with five worked examples of the same field. | The authors' three rules to find the letter. |
| `gsm8k` | 1,319 | The English MGSM instruction of simple-evals, without examples. | The last number after `Answer`, compared as a number. |
| `math` | 156 | The prompt for MATH of simple-evals, without examples. | The one whole number in the last line with `Answer:`, or in the last `\boxed`. |
| `bbeh` | 280 | The question and the suffix of the authors. | The authors' comparison, by task. |
| `bfcl` | 1,240 | The question alone, with the functions as tools. | The authors' check of names, types and values of the calls. |
| `graphwalks` | 300 | The prompts as they are, with 14,000 to 55,000 characters. | F1 of the nodes in the last line, as the authors do. |
| `squad2` | 11,873 | Waffle's own: the shortest span of the passage, or `unanswerable`. | Exact match and F1 of the official script. |
| `cruxeval` | 800 | The authors' prompt with step by step reasoning. | The value in `[ANSWER]`, compared as a Python literal. |
| `gpqa-diamond` | 198 | The multiple choice prompt of simple-evals, without examples. | The letter after `Answer:`. |

`math`, `bbeh`, `bfcl` and `graphwalks` are parts of larger sets. `math` has the problems of levels 4 and 5 whose answer is a whole number, from the 500 of
PRM800K. `bbeh` has 14 tasks of logic and bookkeeping in the small selection of the authors. `bfcl` has the single turn tasks for Python functions, and
needs a model and a server that support tools. Their scores are not those of the whole sets, so no published score is compared.

No benchmark that runs code written by a model is included.

### Sources and licenses

| Name | Source and revision | License | Citation |
|---|---|---|---|
| `ifeval` | [google-research](https://github.com/google-research/google-research/tree/master/instruction_following_eval), commit `e6890f85` | Data CC BY 4.0, code Apache 2.0, as the [README of the repository](https://github.com/google-research/google-research/blob/master/README.md) says | Zhou et al. (2023), [arXiv:2311.07911](https://arxiv.org/abs/2311.07911) |
| `mmlu-pro` | [TIGER-Lab/MMLU-Pro](https://huggingface.co/datasets/TIGER-Lab/MMLU-Pro), commit `b189ec76` | Data MIT, code Apache 2.0 | Wang et al. (2024), [arXiv:2406.01574](https://arxiv.org/abs/2406.01574) |
| `gsm8k` | [openai/grade-school-math](https://github.com/openai/grade-school-math), commit `3101c7d5` | MIT | Cobbe et al. (2021), [arXiv:2110.14168](https://arxiv.org/abs/2110.14168) |
| `math` | [openai/prm800k](https://github.com/openai/prm800k), commit `7ecc7947` | MIT | Hendrycks et al. (2021), [arXiv:2103.03874](https://arxiv.org/abs/2103.03874); Lightman et al. (2023), [arXiv:2305.20050](https://arxiv.org/abs/2305.20050) |
| `bbeh` | [BBEH/bbeh](https://huggingface.co/datasets/BBEH/bbeh), commit `08e07a80` | Data CC BY 4.0, code Apache 2.0, as the [README of the authors](https://github.com/google-deepmind/bbeh) says | Kazemi et al. (2025), [arXiv:2502.19187](https://arxiv.org/abs/2502.19187) |
| `bfcl` | [ShishirPatil/gorilla](https://github.com/ShishirPatil/gorilla), commit `6ea57973` | Apache 2.0 | Patil et al. (2025), ICML 2025 |
| `graphwalks` | [openai/graphwalks](https://huggingface.co/datasets/openai/graphwalks), commit `be6cc6ec` | MIT | OpenAI (2025) |
| `squad2` | [rajpurkar/SQuAD-explorer](https://github.com/rajpurkar/SQuAD-explorer), commit `240e165a` | CC BY-SA 4.0 | Rajpurkar et al. (2018), [arXiv:1806.03822](https://arxiv.org/abs/1806.03822) |
| `cruxeval` | [cruxeval-org/cruxeval](https://huggingface.co/datasets/cruxeval-org/cruxeval), commit `b96af045` | MIT | Gu et al. (2024), [arXiv:2401.03065](https://arxiv.org/abs/2401.03065) |
| `gpqa-diamond` | [Idavidrein/gpqa](https://huggingface.co/datasets/Idavidrein/gpqa), a file that you supply | CC BY 4.0, after agreeing not to reveal examples online | Rein et al. (2023), [arXiv:2311.12022](https://arxiv.org/abs/2311.12022) |

IFEval also needs two files for its checkers: the language profiles of [langdetect](https://pypi.org/project/langdetect/) 1.0.9
and the English [Punkt](https://github.com/nltk/nltk_data) model of NLTK. Both come from their own sources too.

Waffle contains none of this data. `waffle benchmark download` gets each file at a pinned revision, checks its SHA-256 and
keeps it in `waffle/benchmarks` in your cache folder (`XDG_CACHE_HOME` or `~/.cache`, on Windows the local application data),
or in the folder of `--data-dir`. The hash is checked again whenever a file is read. Parts of the scoring code were translated
from the authors' Python; [THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md) lists them.

### GPQA Diamond

The authors ask everyone to accept their terms first, and not to show questions online. Waffle therefore does not download
the file. Accept the terms at the source, get `gpqa_diamond.csv`, and name it:

```sh
waffle benchmark run gpqa-diamond --dataset-file gpqa_diamond.csv --model gpt-oss:20b --provider ollama --reasoning-effort low --output gpqa.json
```

The result and the journal have the identifier of each question, the letter and whether it is right, never a question or a
reply. Therefore `score` cannot be used for GPQA. The questions do go to the model you name, so use one that you trust.

## Settings of a run

A run sends one user message for each item, without a system prompt, with temperature 0 and at most 4,096 output tokens.

| Option | Default | Meaning |
|---|---|---|
| `--sample <n>` | all; 700 of `mmlu-pro` | Draws a fixed sample in which each category has its share. |
| `--all-items` | off | Takes every item. |
| `--sample-seed <n>` | 20260601 | Another value draws another sample. |
| `--shots <n>` | 5 | Worked examples before each question of `mmlu-pro`, 0 to 5. |
| `--provider-sampling` | off | Sends no temperature, so that the default of the provider applies. |
| `--max-tokens <n>` | 4096 | Output limit of a reply, reasoning included. Reasoning models need more. |
| `--data-dir <dir>` | cache folder | Folder with the downloaded files. |
| `--dataset-file <file>` | none | The file of `gpqa-diamond`. |
| `--journal <file>` | output file with `.journal` | Keeps each reply. The same command continues an interrupted run from it. |
| `--development <model>` | none | For `correlate`: a model whose replies were used to improve tests. `<model>=<dimension>` limits that to one dimension. Repeatable. |
| `--published-as <model>` | model of the result | For `compare`, when the server uses another name for the model. |

The options for the model, for `--concurrency`, `--max-retries`, `--rpm`, `--max-tokens-total`, `--temperature`, `--top-p`,
`--reasoning-effort`, `--output`, `--format` and `--redact-endpoint` work as in `waffle run`. An agent program cannot be used,
because its own prompt and tools would make the score incomparable.

A run without `--journal` and without `--output` cannot be continued. The journal is removed when its run is complete.

## Result

The JSON file has the pinned files with their hashes, the model that was asked for and the one that answered, the settings,
the metrics with 95% Wilson intervals, the SHA-256 of the weights when the server says it (Ollama does), and for each item the reply, the calls of tools, what was read from it, tokens, duration and finish reason.

| Metric | Benchmark | Meaning |
|---|---|---|
| `promptStrict` | `ifeval` | Prompts whose instructions were all followed. The usual IFEval score. |
| `promptLoose` | `ifeval` | The same, also accepting the reply without its first line, last line or asterisks. |
| `instructionStrict`, `instructionLoose` | `ifeval` | Single instructions that were followed. |
| `meanOfFour` | `ifeval` | Mean of the four, the definition of Meta. |
| `accuracy` | most others | Share of correct answers. |
| `macroAccuracy` | `mmlu-pro`, `bbeh`, `bfcl` | Mean of the accuracy of each category. |
| `f1` | `graphwalks`, `squad2` | Mean F1 of the items, which can earn a part of a point. |
| `exact` | `graphwalks`, `squad2` | Items with the whole point. |
| `answerableF1`, `answerableDeclined`, `unanswerableDeclined` | `squad2` | F1 where there is an answer, and how often the model declined with and without one. |
| `official` | `cruxeval` | Without accepting a block of code around the answer. |
| `category: <name>` | all with categories except `mmlu-pro` and `squad2` | Share of correct answers in one category. |
| `answerLine` | `gsm8k` | Only answers in the line that the prompt asks for. |

An item whose prompt does not fit the context window of the endpoint is left out, by [the same rules](SUBJECTS.md#prompts-that-do-not-fit-the-context-window) as a case of
Waffle: before the request by an estimate, and after it when the input tokens that the endpoint reports leave no room for a reply or show a cut prompt. The result
has the number in `leftOut` and the reason with each item. Without its long prompts a set is another one, so such a result is compared neither
with a published score nor in `correlate`.

A cut-off reply is scored as it is. A reply in which no answer is found is wrong. A failed request is not scored and makes the
run incomplete, and an incomplete result is never compared with a published score. Run the same command again: it asks only the
items without a reply, and the result counts those that had failed before in `repeated`. All of these are counted in the result, and `compare` mentions them when they are more than 1%.

## When scores agree

This rule was committed before the first run: **a published score agrees when it is inside the
measured 95% interval, widened by two points on each side.** Otherwise it deviates, whatever the explanation. `compare` applies
the rule and lists differences that can matter. An incomplete run, another reasoning effort or a missing metric is not comparable.

Keep in mind:

- An interval covers the choice of items, not differences in prompts, quantization or chat templates.
- Many reports do not say which IFEval metric they use. `compare` then assumes `promptStrict`, as most do, and says so.
- Published scores belong to the original weights. Local servers often use 4-bit weights and their own chat template.

## Waffle's dimensions beside public sets

```sh
waffle benchmark correlate reports/*.json results/*.json --development flint --development gemma3:4b=instructions
```

The command pairs dimensions and sets as the [plan](BENCHMARK_PLAN.md) fixes them. It matches models by name, and shows for each pair the rank correlations of Spearman and
Kendall with two intervals, an exact p-value, how many pairs of models agree or contradict, and the models with the largest distance between their ranks.
Confirmation and development models are kept apart. It leaves out, with the reason, runs that `waffle rank` would not rank, incomplete results, and
results with other settings or another quantization. Use it on runs with the profile `ranking`.

With 200 made-up boards of six models whose two orders had nothing to do with each other, "agrees" came up in at most 5% of them.

## Results

Two runs of known models are complete, both `ifeval` on Ollama 0.40.21 with all 541 prompts and temperature 0. In each, one reply
was cut off at the output limit. The official Python code gives the same verdict as Waffle for all 832 instructions of each run that
can be compared.

### IFEval with phi4:14b

The weights have 4 bits (Q4_K_M).

| Metric | Measured | 95% interval | Published | Verdict |
|---|---|---|---|---|
| `promptStrict` | 61.6% | 57.4% to 65.6% | 63.0%, Microsoft, metric not stated | Agrees |
| `promptStrict` | | | 62.1%, Qwen3 report | Agrees |
| `promptStrict` | | | 67.3%, Open LLM Leaderboard, 4 bits | Agrees, near the edge of the rule |
| `promptStrict` | | | 68.8%, Open LLM Leaderboard, 16 bits | **Deviates** |
| `promptLoose` | 69.3% | 65.3% to 73.1% | none | |
| `instructionStrict` | 71.9% | 68.8% to 74.9% | none | |
| `instructionLoose` | 77.8% | 74.9% to 80.5% | none | |
| `meanOfFour` | 70.2% | 66.2% to 73.9% | none | |

8 of the 541 prompts were repeated. At the start of the run the server answered no request within 600 seconds for more than two
hours, probably because of other load, and these 8 ended as errors. After the run exactly these 8 were asked again, with the same
sampling settings, one at a time and with a limit of 1,800 seconds. All got a reply, and 4 of them were right.

The deviation from the leaderboard is not explained. Its two rows and the reports of Microsoft and Qwen also differ from each
other by up to 6.7 points. What we know:

- The chat template is at most a small part of it. That of Ollama adds line breaks that the original does not have. With the original template the score was
  62.8% (58.7% to 66.8%), and the verdicts stay the same. 41 prompts were right only with the original template and 34 only with that of Ollama, which is no clear difference.
- Not tested yet: weights with 16 bits.

### IFEval with gemma3:4b

| Metric | Measured | 95% interval | Published | Verdict |
|---|---|---|---|---|
| `promptStrict` | 77.1% | 73.4% to 80.4% | 90.2%, Google, metric not stated | **Deviates** |
| `meanOfFour` | 82.2% | 78.8% to 85.2% | 76.9%, Liquid AI (LFM2 report) | Agrees, at the very edge of the rule |
| `promptLoose` | 80.2% | 76.7% to 83.4% | none | |
| `instructionStrict` | 84.7% | 82.0% to 86.9% | none | |
| `instructionLoose` | 86.9% | 84.5% to 89.0% | none | |

The deviation from Google's score is not explained. What we know:

- The scoring is not the cause. The official code gives the same verdicts. Other seeds for its language detection move the score by at most 0.2 points.
- The failures we read were real ones. Often the model writes an introduction or an offer to continue where the prompt forbids it.
- Google's score fits only `instructionLoose`, the most lenient of the metrics. The report does not say that it is the one used.
- Sampling is not the cause. With the default sampling of the server (temperature 1, top-k 64, top-p 0.95) the model followed all instructions of
  401 of 541 prompts, 74.1% (70.3% to 77.6%), with a `meanOfFour` of 79.7%.
- Not tested yet: weights with full precision.

The other models have no result yet. Their runs will be compared with these scores. The code (`PublishedScores`) has more, with
the place in each source.

| Benchmark | Model | Published | Metric | Source |
|---|---|---|---|---|
| `ifeval` | phi-4 | 63.0% | not stated | [phi-4 report](https://arxiv.org/abs/2412.08905) |
| `ifeval` | phi-4 | 62.1% | `promptStrict` | [Qwen3 report](https://arxiv.org/abs/2505.09388) |
| `ifeval` | phi-4, corrected copy | 68.8%, with 4 bits 67.3% | `promptStrict` | [Open LLM Leaderboard](https://huggingface.co/datasets/open-llm-leaderboard/contents) |
| `ifeval` | Gemma 3 4B | 90.2% | not stated | [Gemma 3 report](https://arxiv.org/abs/2503.19786) |
| `ifeval` | Gemma 3 4B | 76.9% | `meanOfFour` | [LFM2 report](https://arxiv.org/abs/2511.23404) |
| `ifeval` | Gemma 3 27B | 90.4% | not stated | [Gemma 3 report](https://arxiv.org/abs/2503.19786) |
| `ifeval` | Gemma 3 27B | 80.6% | `promptStrict` | [Qwen3 report](https://arxiv.org/abs/2505.09388) |
| `ifeval` | Llama 3.3 70B | 92.1% | `meanOfFour` | [Meta](https://github.com/meta-llama/llama-models/blob/main/models/llama3_3/MODEL_CARD.md) |
| `mmlu-pro` | phi-4 | 70.4% | not stated | [phi-4 report](https://arxiv.org/abs/2412.08905) |
| `mmlu-pro` | Gemma 3 4B | 43.6% | not stated | [Gemma 3 report](https://arxiv.org/abs/2503.19786) |
| `mmlu-pro` | Gemma 3 27B | 67.5% | not stated | [Gemma 3 report](https://arxiv.org/abs/2503.19786) |
| `mmlu-pro` | Llama 3.3 70B | 68.9% | `macroAccuracy` | [Meta](https://github.com/meta-llama/llama-models/blob/main/models/llama3_3/MODEL_CARD.md) |

The scores from the Qwen3 and LFM2 reports were added after a fifth of the first run (`ifeval` with Gemma 3 4B), and before
every other run. All others were committed before any run.

## Differences from the official code

The C# checkers were compared with the authors' Python code (langdetect with its seed set to 0): 33,280 verdicts on instructions with
real and altered replies, 5,382 texts each for sentences, words and languages, and 2,708 texts for JSON were equal, except one
word count in Hindi, where the newest NLTK counts differently from the version of the time. The MMLU-Pro prompts of all
12,032 questions are identical, and so is the letter found in 80,213 replies.

The sets that were added later were checked with made-up replies, right ones and altered ones, before any model was asked: 12,720 sets of calls for `bfcl`, 3,000
replies for `graphwalks`, 16,800 for `bbeh`, 35,619 for `squad2` and 9,600 for `cruxeval`. All verdicts and points are equal, except for the differences below.
CRUXEval's own code runs the answer. We compared with Python's reader of literals instead, because no code of a model is run on a bare machine.

What differs on purpose:

- langdetect draws random numbers without a seed, so official IFEval scores can change slightly from run to run. Waffle uses seed 0.
- Two IFEval prompts ask for the signs `#` and `!`. The official code replaces them with a random letter; Waffle counts the sign.
  This can change a score by at most 0.4 points.
- The official MMLU-Pro code guesses a letter when it finds none. Waffle counts such a reply as wrong.
- GSM8K numbers are compared as numbers, so `18.00` equals `18`, and a reply without the answer line is read by its `\boxed` or last number.
  `answerLine` shows the score without the second rule.
- An empty reply is wrong in `squad2`. The official script takes an empty text for "no answer", but a model that says nothing has not declined.
- `cruxeval` accepts a block of code around the assertion. It does not accept an expression such as `4 * 2`, which the prompt forbids and the official code would run.
- `math` compares whole numbers. simple-evals asks a second model whether two answers are equal.

## In your own program

```csharp
using Waffle.Benchmarks;
using Waffle.Subjects;
using Waffle.Subjects.Api;

BenchmarkDefinition benchmark = BenchmarkCatalog.Find(BenchmarkCatalog.IfEval)!;
await new BenchmarkStore("benchmarks").DownloadAsync(benchmark, CancellationToken.None);
using ISubject subject = new OllamaSubject(new ApiSubjectOptions { Model = "phi4:14b", Endpoint = new Uri("http://127.0.0.1:11434") });
BenchmarkResult result = await new BenchmarkRunner().RunAsync(
    new BenchmarkRequest { Benchmark = benchmark, Subject = subject, DataDirectory = "benchmarks" }, null, CancellationToken.None);
foreach (BenchmarkMetric metric in result.Metrics) Console.WriteLine(metric.Name + " " + metric.Accuracy);
```
