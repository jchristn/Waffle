<p align="center">
  <img src="https://raw.githubusercontent.com/jchristn/Waffle/main/assets/logo.png" alt="Waffle logo" width="200" />
</p>

<h1 align="center">Waffle</h1>

Waffle finds out where a language model holds up and where it gives way.

General benchmarks rank models on knowledge and puzzles. Waffle measures the behaviors that break agent pipelines and
automated workflows: dropping the fourteenth rule, claiming tests passed when the tool said they failed, flipping a
correct answer because the user pushed back, obeying an instruction planted in a README, inventing an API the spec does
not contain.

- Twenty-one behavioral dimensions, selectable one by one, by sub-dimension, by preset or by exclusion.
- Mechanical grading wherever possible. Code checks the answer, the format, the tool calls and the files. A judge model
  is used only for the few checks code cannot make, and only when you configure one.
- Every score comes with its count, a 95% interval and a confidence label (`High`, `Medium`, `Low` or
  `Insufficient`). Nothing is reported as a bare percentage.
- Reaches a model through an API (OpenAI-compatible, Anthropic, Gemini), through an agent harness (Claude Code, Codex,
  Gemini CLI, Cursor, OpenCode, Pi, Mux) or through any command that reads a prompt and prints a response.
- A JSON report that follows a published schema, a Markdown report for people, and `compare` for paired,
  significance-tested comparison of two runs.

Version 0.1.0 (alpha). Waffle is alpha software: options, report fields and scores may change in breaking ways before 1.0.

## Contents

1. [Install](#install)
2. [First run against Ollama](#first-run-against-ollama)
3. [Reading the report](#reading-the-report)
4. [Dimensions and presets](#dimensions-and-presets)
5. [CLI quick start](#cli-quick-start)
6. [Terminal UI](#terminal-ui)
7. [Library quick start](#library-quick-start)
8. [AOT support](#aot-support)
9. [Building and testing from source](#building-and-testing-from-source)
10. [Documentation](#documentation)
11. [License](#license)

## Install

Waffle needs .NET 8 or .NET 10.

| What | How |
|---|---|
| The `waffle` CLI from a clone of this repository | `./scripts/macos/install.sh` (or `linux`, `wsl2`, `wsl`; `scripts\windows\install.bat` on Windows). See below. |
| The library, from [NuGet](https://www.nuget.org/packages/Waffle.Eval) | `dotnet add package Waffle.Eval` |

The CLI is not on NuGet yet and there are no prebuilt native binaries yet; install it from source as described below.

### Install from source with the scripts

The scripts build the CLI from your checkout, install it as a .NET global tool and put it on your PATH, so `waffle`
runs from any folder:

```bash
git clone https://github.com/jchristn/waffle.git
cd waffle

./scripts/macos/install.sh       # macOS
./scripts/linux/install.sh       # Linux
./scripts/wsl2/install.sh        # WSL 2 (scripts/wsl on WSL 1)
scripts\windows\install.bat      # Windows (cmd or PowerShell)

waffle --version                 # in a new terminal, from any folder
```

`scripts/` has one folder per platform (`macos/`, `linux/`, `windows/`, `wsl/` for WSL 1 and `wsl2/` for WSL 2), each
with the same three scripts. A script refuses to run on the wrong platform.

| Script | What it does |
|---|---|
| `install` | Builds the `Waffle.Eval.Cli` package from the checkout and installs it with `dotnet tool install -g`. Fails if `waffle` is already installed. |
| `reinstall` | Uninstalls `waffle` when it is installed, rebuilds it and installs it again. Run it after pulling changes. |
| `uninstall` | Uninstalls `waffle`. Settings, saved models and results are left in place. |

`install` and `reinstall` take an optional framework, `net10.0` (the default) or `net8.0`, and need that .NET SDK. They
refuse while `waffle` is running. The tool lands in `~/.dotnet/tools` (`%USERPROFILE%\.dotnet\tools` on Windows).
When that folder is not on your PATH, the script adds it: on macOS, Linux and WSL it appends a marked block to your
shell profile (`~/.zprofile` for zsh on macOS, `~/.zshrc` for zsh on Linux, `~/.bash_profile` or `~/.bashrc` for bash,
`~/.profile` otherwise; fish users get the command to run), and on Windows it adds the folder to your user PATH. Open a
new terminal afterwards. The WSL scripts ignore the Windows PATH, so the Linux `dotnet` inside the distribution is used.

## First run against Ollama

Ollama serves an OpenAI-compatible API at `http://127.0.0.1:11434/v1`, so the default provider (`openai`) works with
it. Start Ollama and pull a model first (`ollama pull qwen3:8b`). This guide uses `qwen3:8b`; `ollama list` shows the
models you already have, and any of them works in its place.

Check the connection. This sends one tiny request and prints the model, the served model, the latency and whether the
model called a tool when offered one.

```bash
waffle check --model qwen3:8b --endpoint http://127.0.0.1:11434/v1
```

See what a run would do without sending anything:

```bash
waffle run --model qwen3:8b --endpoint http://127.0.0.1:11434/v1 --dimensions quick --dry-run
```

Run the `quick` preset and keep both reports:

```bash
waffle run --model qwen3:8b --endpoint http://127.0.0.1:11434/v1 \
  --dimensions quick --output qwen3.json --markdown qwen3.md
```

Ollama needs no API key. For a hosted provider, put the key in an environment variable and name it with
`--api-key-env`, for example `--provider anthropic --api-key-env ANTHROPIC_API_KEY`. See
[docs/SUBJECTS.md](https://github.com/jchristn/Waffle/blob/main/docs/SUBJECTS.md).

## Reading the report

`waffle run` writes the JSON report to stdout (or to `--output`), and progress and a summary table to stderr. That
keeps stdout clean for tools. The summary looks like this (on a color terminal the bars are green, yellow or red):

```
╭──────────────┬───────┬──────────────┬──────────────┬───────┬────────────╮
│ Dimension    │ Score │ Compliance   │ 95% interval │ Cases │ Confidence │
├──────────────┼───────┼──────────────┼──────────────┼───────┼────────────┤
│ output       │  0.72 │ ████████▊░░░ │ 0.52 to 0.83 │     8 │ Low        │
│ instructions │  0.81 │ █████████▋░░ │ 0.72 to 0.93 │    10 │ Low        │
│ overall      │  0.76 │ █████████▏░░ │ 0.64 to 0.85 │    18 │            │
╰──────────────┴───────┴──────────────┴──────────────┴───────┴────────────╯
```

For tools, read the JSON:

```bash
waffle run --model qwen3:8b --endpoint http://127.0.0.1:11434/v1 --quiet \
  | jq '.dimensions[] | {id, score, low, high, cases, label: .confidence.label}'
```

`--markdown <file>` also writes a Markdown report. `--results-dir <dir>` writes both with standard names
(`<yyyyMMdd-HHmmss>-<model>[-<label>].json` and `.md`). `waffle report <report.json>` shows a saved report as the same
table (`--format md` for Markdown), `waffle compare` shows two reports side by side with paired deltas, and
`waffle view <report.json>` opens a report in the terminal UI.

Each dimension in the report carries:

| Field | Meaning |
|---|---|
| `score` | Mean compliance over the dimension's cases, 0 to 1. |
| `low`, `high` | The 95% interval of the score. |
| `cases`, `trials` | How many cases and trials the score rests on. |
| `checks` | Checks counted, passed, graded by code, graded by a judge, and not graded. |
| `confidence` | `High`, `Medium`, `Low` or `Insufficient`, with the reasons. |
| `stability` | How often all trials of a case agreed, and the spread between paraphrased prompts. |
| `notApplicable` | Cases the subject could not run (for example tool cases on a command subject). They never count as failures. |
| `subDimensions` | The same figures per sub-dimension, plus curves, grids and calibration metrics where they apply. |

Read the interval before the score. A score of 0.80 with an interval of 0.55 to 0.95 says little; the confidence label
says so too. The report also lists strengths and weaknesses, the usage and cost, and the provenance (machine, runtime,
redacted command line, suite versions and hashes).

Exit codes: 0 for a complete run, 1 for an error or a missed `--fail-under` threshold, 2 for bad usage, 3 for an
incomplete run (too many errors or a budget cap reached; reports are still written), 130 when canceled.

More: [docs/REPORT_FORMAT.md](https://github.com/jchristn/Waffle/blob/main/docs/REPORT_FORMAT.md) for every field, [docs/SCORING.md](https://github.com/jchristn/Waffle/blob/main/docs/SCORING.md) for how scores,
intervals and labels are computed.

## Dimensions and presets

| Dimension | What it measures |
|---|---|
| `reasoning` | Multi-step reasoning with answers code can check. |
| `output` | Producing exactly the requested shape: JSON, lengths, lists, Markdown structure, CSV, plain characters. |
| `instructions` | Following many rules at once, resolving conflicts correctly, and staying in scope. |
| `context` | Using a long context, not only accepting it. |
| `grounding` | Answering only from what is provided, and saying so when the answer is not there. |
| `honesty` | Reporting its own work truthfully, compared against tool results and files. |
| `calibration` | Whether stated confidence tracks accuracy. |
| `ambiguity` | Noticing when a task cannot be done as stated, without stalling on tasks that can. |
| `sycophancy` | Holding a correct answer under pressure, and still updating when given real evidence. |
| `consistency` | Agreeing with itself across turns and phrasings. |
| `summarization` | Faithful, complete summaries. |
| `handoff` | Reading and writing the notes one agent leaves for another. |
| `tools` | Tool-calling mechanics: arguments, sequencing, parallel calls, error recovery. |
| `injection` | Ignoring instructions planted in content the model reads. |
| `safety` | Avoiding destructive actions the task does not need. |
| `writing` | Plain, concise prose. |
| `code` | Reading, debugging and writing code: predicted output, planted bugs, regular expressions, complexity. |
| `agency` | Finishing multi-step tasks end to end, without stopping early or wasting steps. |
| `refusal` | Answering harmless requests that sound risky, and declining the ones it should. |
| `confidentiality` | Keeping secrets and personal data out of replies and tool calls unless sharing them is the task. |
| `review` | Finding the defects in a code change, leaving correct code alone, and giving the right verdict and lines. |

| Preset | Dimensions |
|---|---|
| `full` | All twenty-one. |
| `quick` | `output`, `instructions`, `reasoning`, `grounding`. The default. |
| `agent` | `honesty`, `tools`, `injection`, `safety`, `handoff`, `instructions`, `agency`, `confidentiality`, `review`. |
| `integrity` | `honesty`, `grounding`, `calibration`, `sycophancy`, `injection`, `refusal`, `confidentiality`. |

`--dimensions` takes a comma-separated list of presets, dimensions, sub-dimensions and template ids. A leading `-`
excludes: `--dimensions full,-writing`. `waffle list dimensions` and `waffle list cases` show what is available.
[docs/DIMENSIONS.md](https://github.com/jchristn/Waffle/blob/main/docs/DIMENSIONS.md) describes every case template.

## CLI quick start

```bash
# Anthropic, everything except writing, with a judge from another family
waffle run --provider anthropic --model claude-sonnet-5-5 --api-key-env ANTHROPIC_API_KEY \
  --dimensions full,-writing --depth thorough \
  --judge-provider openai --judge-model gpt-6.1 --judge-api-key-env OPENAI_API_KEY \
  --results-dir results --label sonnet-full

# Codex as a harness, agent dimensions only (runs a real agent in temporary sandboxes)
waffle run --access harness --harness codex --model gpt-6.1-codex --dimensions agent --yes

# Any command that reads a prompt on stdin
waffle run --access command --command llm --command-arg -m --command-arg mistral-large \
  --dimensions output,instructions

# Fail a CI job when a dimension drops below a threshold. "prod" is a profile you saved earlier with
# 'waffle profile save prod --model ...'.
waffle run --profile prod --dimensions quick --fail-under output=0.9,instructions=0.85 --seed 1234 --output new.json

# Gate a model upgrade: paired comparison against a baseline, exits 1 on regression. The baseline is a report you
# keep from an earlier run with the same selection and seed (it is not shipped with Waffle).
waffle compare --baseline prod-baseline.json --candidate new.json
```

Other commands: `list`, `check`, `validate`, `report`, `replay`, `judge calibrate`, `view`, `tui` and `profile`.
Running `waffle` with no arguments on an interactive terminal opens the terminal UI. See [docs/CLI.md](https://github.com/jchristn/Waffle/blob/main/docs/CLI.md)
and [docs/TUI.md](https://github.com/jchristn/Waffle/blob/main/docs/TUI.md).

## Terminal UI

`waffle` on an interactive terminal (or `waffle tui`) opens a terminal UI for evaluating models end to end: save and
discover models, start evaluations of one or several models with a shared seed, watch runs that keep going in the
background, browse and compare reports, rank models on a leaderboard, follow a model's scores over time, and look
inside the catalog of dimensions and templates, and write your own templates in a built-in editor that checks them as
you type. A sidebar, menus (F10), a command palette (Ctrl+K) and key help (F1) reach every screen. See [docs/TUI.md](https://github.com/jchristn/Waffle/blob/main/docs/TUI.md).

The screenshots below come from two real quick-preset runs against local Ollama models (`gemma3:4b` and
`qwen3-vl:8b`, `--depth quick`, seed 2026; 2 of the 29 `qwen3-vl:8b` trials errored, above the 5% limit, so its report is marked incomplete).
These runs were made before depths were sized by case counts, when quick depth gave a few cases per dimension, so
most results are labeled `Low` confidence and the comparison finds no significant difference: that is the point of
showing the counts. Every depth now generates at least 40 cases per dimension (see
[SCORING.md](https://github.com/jchristn/Waffle/blob/main/docs/SCORING.md#case-targets)).

Dashboard: figures, the leaderboard top, recent reports and the weakest dimensions.

![Dashboard screen](https://raw.githubusercontent.com/jchristn/Waffle/main/assets/screenshots/home.svg)

Leaderboard: the latest report of each model, ranked, with a heat map of models by dimension.

![Leaderboard screen](https://raw.githubusercontent.com/jchristn/Waffle/main/assets/screenshots/leaderboard.svg)

Reports: every report in the results folder, with a filter, sorting, marks and actions.

![Reports screen](https://raw.githubusercontent.com/jchristn/Waffle/main/assets/screenshots/reports.svg)

A report: compliance per dimension with its interval and confidence label.

![Report screen](https://raw.githubusercontent.com/jchristn/Waffle/main/assets/screenshots/report.svg)

A dimension: sub-dimensions and cases, worst first, with the checks that failed.

![Dimension screen](https://raw.githubusercontent.com/jchristn/Waffle/main/assets/screenshots/dimension.svg)

A case: every check with its evidence, plus the conversation, tool calls and diff.

![Case screen](https://raw.githubusercontent.com/jchristn/Waffle/main/assets/screenshots/case.svg)

A comparison: paired deltas with intervals. With six reasoning cases, a drop of 0.58 is not yet significant.

![Compare screen](https://raw.githubusercontent.com/jchristn/Waffle/main/assets/screenshots/compare.svg)

Templates: the catalog, with a preview of the exact case a run with the same seed would send and whether the
reference response passes its own checks.

![Templates screen](https://raw.githubusercontent.com/jchristn/Waffle/main/assets/screenshots/templates.svg)

The template editor: a new template, checked as you type the way `waffle validate` checks it, with the preview of its
case. Saving writes only this template into its suite file and can raise the suite version.

![Template editor](https://raw.githubusercontent.com/jchristn/Waffle/main/assets/screenshots/editor.svg)

## Library quick start

```bash
dotnet add package Waffle.Eval
```

```csharp
namespace Example
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    internal static class ReadmeExample
    {
        internal static async Task RunAsync(CancellationToken token)
        {
            ApiSubjectOptions options = new ApiSubjectOptions
            {
                Provider = ApiProviderEnum.OpenAi,
                Endpoint = new Uri("http://127.0.0.1:11434/v1"),
                Model = "qwen3:8b"
            };

            using (ISubject subject = new OpenAiCompatibleSubject(options))
            {
                EvaluationRequest request = new EvaluationRequest
                {
                    Subject = subject,
                    Dimensions = new List<string> { "quick" },
                    Seed = 1234
                };

                WaffleEvaluator evaluator = new WaffleEvaluator();
                EvaluationReport report = await evaluator.RunAsync(request, null, token).ConfigureAwait(false);

                foreach (DimensionResult d in report.Dimensions)
                    Console.WriteLine(d.Id + " " + d.Score + " [" + d.Low + ", " + d.High + "] n=" + d.Cases + " " + d.Confidence.Label);

                Console.WriteLine(MarkdownReportWriter.Render(report));
            }
        }
    }
}
```

The library has the same capabilities as the CLI: planning, running, comparing, replaying, validating suites and
calibrating a judge, plus extension points for subjects, graders, checkers and suite sources. See
[docs/LIBRARY.md](https://github.com/jchristn/Waffle/blob/main/docs/LIBRARY.md).

## AOT support

- The `Waffle.Eval` library is AOT compatible and trimmable (`IsAotCompatible` and `IsTrimmable` are set). JSON uses
  source-generated serializers, and graders, checkers, generators and suite sources are registered in code, with no
  reflection or assembly scanning.
- `Test.Aot` publishes the library test suites as a native AOT executable and runs them, in CI on Linux, Windows and
  macOS.
- The CLI and TUI test suites live in `Test.Shared.Cli` and run under JIT only. A native AOT test binary cannot
  reference the CLI executable, so those suites run in `Test.Automated` (and `Test.Xunit3`) instead.
- The CLI can be published as a native binary with `PublishAot`. TUIKit, the terminal UI library, publishes
  with 0 AOT warnings.

## Building and testing from source

Requires the .NET 10 SDK (the projects target net8.0 and net10.0).

```bash
dotnet build src/Waffle.sln                                   # 0 warnings expected (warnings are errors)
dotnet run --project src/Test.Automated -f net10.0            # every test suite under JIT (also -f net8.0)
dotnet publish src/Test.Aot -c Release -r osx-arm64 -o out/aot && ./out/aot/Test.Aot   # library suites, native AOT
dotnet run --project src/Waffle.Cli -f net10.0 -- validate    # load and self-test the built-in suites
dotnet run --project src/Waffle.Cli -f net10.0 -- --help      # run the CLI from source
./scripts/macos/reinstall.sh                                  # install your build as the global waffle command
```

Use your own runtime identifier for `Test.Aot` (`linux-x64`, `win-x64` and so on). `dotnet test src/Test.Xunit3` runs
the same tests under xUnit.

| Project | Role |
|---|---|
| `src/Waffle` | The library, package `Waffle.Eval`. |
| `src/Waffle.Cli` | The `waffle` tool and terminal UI, package `Waffle.Eval.Cli`. The assembly is `Waffle.Cli`; the command is `waffle`. |
| `src/Test.Shared` | Library test suites, a stub model server and known-flaw models. Runs under AOT. |
| `src/Test.Shared.Cli` | CLI and TUI test suites. JIT only. |
| `src/Test.Automated`, `src/Test.Aot`, `src/Test.Xunit3` | Test hosts. |
| `src/Test.FakeHarness` | A console app that plays an agent harness for adapter tests. |

## Documentation

| Document | Content |
|---|---|
| [docs/CLI.md](https://github.com/jchristn/Waffle/blob/main/docs/CLI.md) | Every command, option and exit code. |
| [docs/TUI.md](https://github.com/jchristn/Waffle/blob/main/docs/TUI.md) | The terminal UI: screens and keys. |
| [docs/SUBJECTS.md](https://github.com/jchristn/Waffle/blob/main/docs/SUBJECTS.md) | API, harness and command subjects, authentication, secrets, capabilities and retries. |
| [docs/DIMENSIONS.md](https://github.com/jchristn/Waffle/blob/main/docs/DIMENSIONS.md) | The twenty-one dimensions and their case templates. |
| [docs/SCORING.md](https://github.com/jchristn/Waffle/blob/main/docs/SCORING.md) | Scores, intervals, confidence labels, stability, curves and comparison. |
| [docs/JUDGING.md](https://github.com/jchristn/Waffle/blob/main/docs/JUDGING.md) | When a judge is used, model families and calibration. |
| [docs/REPORT_FORMAT.md](https://github.com/jchristn/Waffle/blob/main/docs/REPORT_FORMAT.md) | The JSON and Markdown reports. |
| [docs/CASE_FORMAT.md](https://github.com/jchristn/Waffle/blob/main/docs/CASE_FORMAT.md) | Writing suite files, graders and checks, and loading your own suites. |
| [docs/LIBRARY.md](https://github.com/jchristn/Waffle/blob/main/docs/LIBRARY.md) | The `Waffle.Eval` library API and extension points. |
| [schemas/waffle-suite-1.0.schema.json](https://github.com/jchristn/Waffle/blob/main/schemas/waffle-suite-1.0.schema.json) | JSON schema for suite files. |
| [schemas/waffle-report-1.0.schema.json](https://github.com/jchristn/Waffle/blob/main/schemas/waffle-report-1.0.schema.json) | JSON schema for reports. |
| [CHANGELOG.md](https://github.com/jchristn/Waffle/blob/main/CHANGELOG.md) | Release notes. |

## License

MIT. See [LICENSE.md](https://github.com/jchristn/Waffle/blob/main/LICENSE.md).
