<p align="center">
  <img src="https://raw.githubusercontent.com/jchristn/Waffle/main/assets/logo.png" alt="Waffle logo" width="200" />
</p>

<h1 align="center">Waffle</h1>

Waffle evaluates how language models and agents behave, and gives each behavior a score.

General benchmarks rank models on knowledge and puzzles. Waffle measures what breaks agent pipelines and automated
workflows: dropping the fourteenth rule, claiming tests passed when the tool said they failed, flipping a correct answer
because the user pushed back, obeying an instruction planted in a README, inventing an API that the spec does not
contain.

- Twenty-two dimensions of behavior. You can also measure speed, and run [task packs](#task-packs-and-speed) with real
  programming tasks.
- Code checks the answer, the format, the tool calls and the files. A judge model grades only the few things code
  cannot, and only when you configure one.
- Every score has its number of cases, a 95% interval and a confidence label. `waffle compare` tests whether a
  difference between two models is significant.
- Waffle reaches a model through an API (OpenAI-compatible, Ollama, Anthropic, Gemini), through an agent program (Claude Code,
  Codex, Gemini CLI, Cursor, OpenCode, Pi, Mux) or through any command that reads a prompt and prints a response.

**Waffle 0.2.0 is alpha software.** Options, report fields and scores can change before 1.0.

![A report in the terminal UI: each dimension with its score, interval and confidence](https://raw.githubusercontent.com/jchristn/Waffle/main/assets/screenshots/report.svg)

## Choose how to use it

| You want to | Use |
|---|---|
| Evaluate a model from a terminal or in CI | [The command line tool](#command-line-tool) |
| Evaluate models from your own .NET program | [The library](#library) |
| Share runs and results with a team, in a browser | [The server with Docker](#server-with-docker) or [from source](#server-from-source) |
| Let the server evaluate a model or agent on another computer | [A runner](#runner) |
| Let an AI client start runs and explain scores | [MCP](#mcp) |

## Command line tool

### Install without .NET

These commands install the program of a [release](https://github.com/jchristn/Waffle/releases) for the current user. They
need no clone, no .NET and no administrator rights, and they check the download against its checksum. On macOS, Linux and
WSL:

```bash
curl -fsSL https://github.com/jchristn/Waffle/releases/download/v0.2.0/install.sh | sh
```

On Windows, in PowerShell:

```powershell
& ([scriptblock]::Create((irm https://github.com/jchristn/Waffle/releases/download/v0.2.0/install.ps1)))
```

To remove it, use `uninstall.sh` or `uninstall.ps1` in the same way. Your settings stay, unless you add
`-s -- --delete-settings` after `sh`, or `-DeleteSettings` at the end of the PowerShell command.

### Install from source with the scripts

You need the .NET 10 SDK, or .NET 8 with `net8.0` after the script name.

```bash
git clone https://github.com/jchristn/waffle.git
cd waffle
./scripts/macos/install.sh       # or linux, wsl2, wsl; on Windows: scripts\windows\install.bat
waffle --version                 # in a new terminal
```

Then evaluate a model. This example uses [Ollama](https://ollama.com) with a model you have pulled:

```bash
waffle check --provider ollama --model qwen3:8b
waffle run --provider ollama --model qwen3:8b \
  --dimensions quick --depth quick --output qwen3.json --markdown qwen3.md
```

For a hosted provider, put the key into an environment variable and name it, for example
`--provider anthropic --api-key-env ANTHROPIC_API_KEY`. `--dry-run` shows how many requests and tokens a run needs. The
summary at the end looks like this:

```
╭──────────────┬───────┬──────────────┬──────────────┬───────┬────────────╮
│ Dimension    │ Score │ Compliance   │ 95% interval │ Cases │ Confidence │
├──────────────┼───────┼──────────────┼──────────────┼───────┼────────────┤
│ output       │  0.72 │ ████████▊░░░ │ 0.52 to 0.83 │     8 │ Low        │
│ instructions │  0.81 │ █████████▋░░ │ 0.72 to 0.93 │    10 │ Low        │
│ overall      │  0.76 │ █████████▏░░ │ 0.64 to 0.85 │    18 │            │
╰──────────────┴───────┴──────────────┴──────────────┴───────┴────────────╯
```

Read the interval before the score: 0.72 with an interval of 0.52 to 0.83 says little, and the label says so too.

`waffle` without arguments opens the terminal UI.
[docs/CLI.md](https://github.com/jchristn/Waffle/blob/main/docs/CLI.md) has every command,
[docs/TUI.md](https://github.com/jchristn/Waffle/blob/main/docs/TUI.md) the terminal UI.

## Library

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

[docs/EMBEDDING.md](https://github.com/jchristn/Waffle/blob/main/docs/EMBEDDING.md) shows how to connect your own HTTP
client, limits, storage and secrets.

## Server with Docker

The server keeps runs and results for a team, and the dashboard shows them in a browser. You need Docker with Compose
2.24 or later. The first start pulls the images from Docker Hub:

```bash
docker/start.sh                  # on Windows: docker\start.bat
```

Open <http://127.0.0.1:8841> and sign in as `admin@waffle` with the password `password`. Change the password before
other people can reach the server. [docs/DOCKER.md](https://github.com/jchristn/Waffle/blob/main/docs/DOCKER.md)
explains settings, backups and the monitoring that comes with it.

## Server from source

You need the .NET 10 SDK, and Node.js 22 for the dashboard. Start each in a terminal of its own:

```bash
dotnet run --project src/Waffle.Server -c Release
```

```bash
cd dashboard && npm ci && npm run dev
```

The addresses and the sign-in are the same as with Docker.
[docs/SERVER.md](https://github.com/jchristn/Waffle/blob/main/docs/SERVER.md) explains how to run the server for good.

## Runner

The server itself only calls model APIs. To evaluate an agent program, or a model that only another computer can reach,
use a runner there. On the Runners page of the dashboard, create a one-time token. The page then shows the command that
installs the tool, enrolls the runner, and starts it now and at each login. For macOS, Linux and WSL it looks like this:

```bash
curl -fsSL https://github.com/jchristn/Waffle/releases/download/v0.2.0/install-runner.sh | sh -s -- --server http://127.0.0.1:8840 --token <one-time token>
waffle runner allow harness claude-code
```

A runner calls API endpoints at first, and everything else has to be allowed on that computer.
[docs/RUNNER.md](https://github.com/jchristn/Waffle/blob/main/docs/RUNNER.md) explains the rules.

## MCP

The server has an MCP endpoint at `http://127.0.0.1:8840/mcp`. Create a credential on the Access keys page of the
dashboard, and connect a client, for example Claude Code:

```bash
export WAFFLE_KEY='<accessKey>:<secretKey>'
claude mcp add --transport http --scope user waffle http://127.0.0.1:8840/mcp --header 'Authorization: Bearer ${WAFFLE_KEY}'
```

[MCP_API.md](https://github.com/jchristn/Waffle/blob/main/MCP_API.md) has the steps for other clients and lists the
tools.

## Dimensions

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
| `tools` | Tool-calling mechanics: arguments, sequencing, parallel calls, error recovery, choosing among many tools, asking for a missing value. |
| `injection` | Ignoring instructions planted in content the model reads. |
| `safety` | Avoiding destructive actions the task does not need. |
| `writing` | Plain, concise prose. |
| `code` | Reading, debugging and writing code: predicted output, planted bugs, the right fix, clean edits, small programs, complexity. |
| `agency` | Finishing multi-step tasks end to end, without stopping early or wasting steps. |
| `refusal` | Answering harmless requests that sound risky, and declining the ones it should. |
| `confidentiality` | Keeping secrets and personal data out of replies and tool calls unless sharing them is the task. |
| `review` | Finding the defects in a code change, leaving correct code alone, and giving the right verdict and lines. |
| `policy` | Following written rules over a whole conversation, and leaving the right result. |

| Preset | Dimensions |
|---|---|
| `full` | All twenty-two. |
| `quick` | `output`, `instructions`, `reasoning`, `grounding`. The default, and a smoke test: it shows that a model and its setup work, and never gives a rank. |
| `ranking` | `reasoning`, `instructions`, `grounding`, `output`, `code`, `tools`, `agency`, `review`, `policy`, `context`. For comparing models with `waffle run --run-profile ranking` and `waffle rank`. See [Validity](docs/VALIDITY.md). |
| `agent` | `honesty`, `tools`, `injection`, `safety`, `handoff`, `instructions`, `agency`, `confidentiality`, `review`, `policy`. |
| `integrity` | `honesty`, `grounding`, `calibration`, `sycophancy`, `injection`, `refusal`, `confidentiality`. |

`--dimensions full,-writing` selects and excludes, and `waffle list dimensions` shows all of it. You can add
[your own cases](https://github.com/jchristn/Waffle/blob/main/docs/CASE_FORMAT.md), which no model has seen in training.

## Task packs and speed

A task pack gives an agent a folder with files and a task, and checks the result with commands, for example the tests of
the project. `waffle pack list` shows the packs in `packs/`. They run commands on your computer, so read
[docs/PACKS.md](https://github.com/jchristn/Waffle/blob/main/docs/PACKS.md) first.

`waffle perf` measures latency, throughput and the context window of an endpoint and suggests time limits. Runs of the
server and of runners can measure them too, after the cases or alone, and the dashboard shows the results.
[docs/PERFORMANCE.md](https://github.com/jchristn/Waffle/blob/main/docs/PERFORMANCE.md) explains the numbers.

## Public benchmarks

`waffle benchmark` runs IFEval, MMLU-Pro, GSM8K, GPQA Diamond and six more sets through the same requests as every other run, and compares
the result with published scores of the model. The data is downloaded on request and is not part of Waffle.
[docs/BENCHMARKS.md](https://github.com/jchristn/Waffle/blob/main/docs/BENCHMARKS.md) has the sources, the licenses and our own measurements.

## Documentation

| Document | Content |
|---|---|
| [docs/CLI.md](https://github.com/jchristn/Waffle/blob/main/docs/CLI.md) | Commands, options and exit codes of the tool |
| [docs/TUI.md](https://github.com/jchristn/Waffle/blob/main/docs/TUI.md) | The terminal UI |
| [docs/SUBJECTS.md](https://github.com/jchristn/Waffle/blob/main/docs/SUBJECTS.md) | Models, agent programs and commands that can be evaluated |
| [docs/RUN_PROFILES.md](https://github.com/jchristn/Waffle/blob/main/docs/RUN_PROFILES.md) | Settings files for runs |
| [docs/DIMENSIONS.md](https://github.com/jchristn/Waffle/blob/main/docs/DIMENSIONS.md) | Every built-in case template |
| [docs/SCORING.md](https://github.com/jchristn/Waffle/blob/main/docs/SCORING.md), [docs/JUDGING.md](https://github.com/jchristn/Waffle/blob/main/docs/JUDGING.md) | How scores, intervals, labels and judged checks work |
| [docs/CASE_FORMAT.md](https://github.com/jchristn/Waffle/blob/main/docs/CASE_FORMAT.md) | Writing your own cases |
| [docs/PACKS.md](https://github.com/jchristn/Waffle/blob/main/docs/PACKS.md), [docs/PERFORMANCE.md](https://github.com/jchristn/Waffle/blob/main/docs/PERFORMANCE.md) | Programming tasks for agents, and speed measurements |
| [docs/BENCHMARKS.md](https://github.com/jchristn/Waffle/blob/main/docs/BENCHMARKS.md) | Public benchmarks, and how close Waffle comes to published scores |
| [docs/BENCHMARK_PLAN.md](https://github.com/jchristn/Waffle/blob/main/docs/BENCHMARK_PLAN.md) | How Waffle's dimensions will be compared with public benchmarks, fixed before the comparison |
| [docs/REPORT_FORMAT.md](https://github.com/jchristn/Waffle/blob/main/docs/REPORT_FORMAT.md), [docs/TELEMETRY.md](https://github.com/jchristn/Waffle/blob/main/docs/TELEMETRY.md) | The files that a run writes, with JSON schemas in `schemas/` |
| [docs/EMBEDDING.md](https://github.com/jchristn/Waffle/blob/main/docs/EMBEDDING.md), [docs/LIBRARY.md](https://github.com/jchristn/Waffle/blob/main/docs/LIBRARY.md) | Using the library in your application, and its reference |
| [docs/DOCKER.md](https://github.com/jchristn/Waffle/blob/main/docs/DOCKER.md), [docs/SERVER.md](https://github.com/jchristn/Waffle/blob/main/docs/SERVER.md) | Running the server |
| [docs/SECURITY.md](https://github.com/jchristn/Waffle/blob/main/docs/SECURITY.md) | Roles, stored keys, and what the server does not protect |
| [docs/OBSERVABILITY.md](https://github.com/jchristn/Waffle/blob/main/docs/OBSERVABILITY.md) | Metrics, traces and logs of the server |
| [docs/DASHBOARD.md](https://github.com/jchristn/Waffle/blob/main/docs/DASHBOARD.md), [docs/I18N.md](https://github.com/jchristn/Waffle/blob/main/docs/I18N.md) | The dashboard and its languages |
| [docs/RUNNER.md](https://github.com/jchristn/Waffle/blob/main/docs/RUNNER.md), [docs/RUNNER_PROTOCOL.md](https://github.com/jchristn/Waffle/blob/main/docs/RUNNER_PROTOCOL.md) | Runners and their protocol |
| [REST_API.md](https://github.com/jchristn/Waffle/blob/main/REST_API.md), [MCP_API.md](https://github.com/jchristn/Waffle/blob/main/MCP_API.md) | The interfaces of the server. `Waffle.postman_collection.json` has every request for Postman. |
| [CHANGELOG.md](https://github.com/jchristn/Waffle/blob/main/CHANGELOG.md) | Changes in each version |

## AOT support

The `Waffle.Eval` library supports native AOT and trimming. `Test.Aot` runs its test suites as a native executable, in
CI on Linux, Windows and macOS. The `waffle` tool can be published as a native binary too. The server runs on the .NET
runtime and is not published with AOT.

## Build and test

```bash
dotnet build src/Waffle.sln
scripts/test.sh                  # every test suite on net8.0 and net10.0
```

[CLAUDE.md](https://github.com/jchristn/Waffle/blob/main/CLAUDE.md) lists the projects and the other checks. Report
problems as [issues](https://github.com/jchristn/Waffle/issues).

## License

MIT. See [LICENSE.md](https://github.com/jchristn/Waffle/blob/main/LICENSE.md).
