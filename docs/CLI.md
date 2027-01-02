# Waffle CLI

The `waffle` command evaluates a language model and works with the reports it writes. With no arguments on an
interactive terminal it opens the TUI. With no arguments when stdin or stdout is redirected it prints usage to stderr
and exits with code 2.

To install `waffle` as a command you can run from any folder, use the install script for your platform in `scripts/`
(`./scripts/macos/install.sh`, `./scripts/linux/install.sh`, `./scripts/wsl2/install.sh`, `./scripts/wsl/install.sh`
or `scripts\windows\install.bat`); `reinstall` rebuilds it after a pull and `uninstall` removes it. See
[Install](../README.md#install-from-source-with-the-scripts) in the README.

Every command accepts `--help` (or `-h`). Options take a value as `--name value` or `--name=value`. A value that
starts with `--` is only accepted in the `--name=value` form, so a forgotten value (`--output --dry-run`) is an error
rather than a file named `--dry-run`. `--` ends the options. Arguments a command does not take are an error. Numeric
options are checked against the ranges listed below; a value out of range exits with code 2.

## Contents

1. [Install](#install)
2. [Commands](#commands)
3. [Exit codes](#exit-codes)
4. [run](#run)
5. [check](#check)
6. [list](#list)
7. [validate](#validate)
8. [compare](#compare)
9. [rank](#rank)
10. [report](#report)
11. [replay](#replay)
12. [judge calibrate](#judge-calibrate)
13. [view and tui](#view-and-tui)
14. [profile](#profile)
15. [resume](#resume)
16. [journal](#journal)
17. [run-profile](#run-profile)
18. [Files and environment variables](#files-and-environment-variables)
18. [Examples](#examples)

## Install

The tool is installed from a clone of the repository:

```bash
./scripts/macos/install.sh       # macOS
./scripts/linux/install.sh       # Linux
./scripts/wsl2/install.sh        # WSL 2 (scripts/wsl on WSL 1)
scripts\windows\install.bat      # Windows (cmd or PowerShell)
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

## Commands

| Command | Purpose |
|---|---|
| `waffle run` | Evaluate a subject. Writes the JSON report to stdout (or `--output`), progress to stderr. |
| `waffle resume [<journal>]` | Continue an interrupted run from its journal; without one, list the unfinished runs. |
| `waffle journal list\|delete` | List the journals of unfinished runs with age and size, or delete old ones. |
| `waffle run-profile list\|show\|validate\|resolve` | Run profiles: settings files for `waffle run --run-profile`. |
| `waffle list dimensions` | Dimensions, sub-dimensions, presets, and which access kinds each needs. |
| `waffle list cases [--dimensions ...]` | Case templates with their graders and access needs. |
| `waffle list harnesses` | Built-in harness adapters and whether each executable is found on PATH. |
| `waffle check` | Connects to the subject (and judge) with one tiny request and reports model, served model, tool support and latency. |
| `waffle perf` | Measures latency, throughput, scaling and context window, and suggests timeouts. See [Performance measurements](PERFORMANCE.md). |
| `waffle benchmark list\|download\|run\|score\|compare\|correlate` | Public benchmarks and published scores. See [Public benchmarks](BENCHMARKS.md). |
| `waffle trace <file>` | Summarizes a telemetry trace. `trace list` shows records, `trace export` writes them as JSON lines or CSV, and `trace check` verifies that every record fits into the tree. See [Telemetry](TELEMETRY.md). |
| `waffle pack list\|show\|validate\|convert\|run` | Task packs for agents that edit files. See [Task packs](PACKS.md). |
| `waffle runner <action>` | Connects this computer to a Waffle server and runs evaluations for it. See [Runner](RUNNER.md). |
| `waffle validate [--suite-dir <dir>]` | Validates a suite folder (or the built-in suites) against the case format. |
| `waffle compare --baseline <a.json> --candidate <b.json>` | Paired comparison with significance; exits 1 on regression. |
| `waffle rank <report.json> <report.json> ...` | Ranks the models of several reports. Those that cannot be told apart share a range of ranks. |
| `waffle report <report.json> --format table\|md\|json` | Re-renders a report. |
| `waffle replay <report.json>` | Re-grades stored transcripts with the current graders, without calling the model. |
| `waffle judge calibrate --labels <file>` | Reports the judge's Cohen's kappa against human labels. |
| `waffle view <report.json>` | Opens a report in the TUI. Prints the Markdown report when not interactive. |
| `waffle tui` | Opens the TUI. |
| `waffle profile save\|list\|show\|delete` | Saved subject profiles, without secrets. |
| `waffle --version` | Prints the version. |

## Exit codes

| Code | Meaning |
|---|---|
| 0 | Run complete; no `--fail-under` threshold missed; `compare` found no regression. |
| 1 | Error (including a report, profile or calibration file that does not exist), a `--fail-under` threshold missed, or a regression found by `compare`. |
| 2 | Unknown command or bad usage. The error, the command's usage line and a pointer to `--help` go to stderr. |
| 3 | Incomplete run: too many errors, or a budget cap or time limit reached. Reports are still written. |
| 130 | Canceled with Ctrl+C, SIGTERM or SIGHUP. A partial report is written and marked incomplete. |

The first Ctrl+C cancels the run gracefully: trials in flight finish or stop, and the partial report is written. A
second Ctrl+C stops the process immediately. SIGTERM (`kill`, `docker stop`, a CI job that is canceled) and SIGHUP (the
terminal was closed) act like Ctrl+C, also in the TUI. Under `nohup`, SIGHUP stays ignored. `waffle runner` has
[its own rules](RUNNER.md).

A journal that cannot be written, for example on a full disk, is a warning. The exit code is that of the run.

Before the first request, `run`, `resume`, `perf`, `benchmark run`, `pack run`, `replay` and `judge calibrate` test whether every file they will
write can be written, also with `--dry-run`. If not, they exit 1 and name the option. The test leaves nothing behind and does not
change a file that exists. When a report cannot be written after the run, the others are still written, the exit code is 1, and
the message has the `waffle resume` command that writes the reports from the journal without sending finished trials again.
Without a journal the JSON goes to stdout.

## run

```
waffle run --model <name> [options]
```

### Subject options

These options are shared by `run`, `check` and `profile save`.

| Option | Default | Meaning |
|---|---|---|
| `--profile <name>` | none | Load a saved subject profile. Options given on the command line override it. |
| `--model <name>` | required | Model name sent to the provider or harness. With `--access command` it is only a name for the reports, and defaults to the file name of the command. A harness needs it although it has a default of its own, because that can change and the report must name the model. |
| `--access api\|harness\|command` | `api` | How the model is reached. |
| `--provider openai\|ollama\|anthropic\|gemini` | `openai` | API style. `ollama` needs no key, and its default endpoint is `http://127.0.0.1:11434/v1`. |
| `--endpoint <url>` | provider default | Base URL. Loopback defaults use `127.0.0.1`. With `ollama`, a path other than `/v1` means Ollama's own API below it, see [SUBJECTS.md](SUBJECTS.md#the-two-apis-of-ollama). |
| `--api-key-env <NAME>` | `WAFFLE_API_KEY` when set | Read the key from environment variable NAME (preferred). |
| `--api-key <value>` | none | Literal key. Accepted with a warning about shell history. Cannot be combined with `--api-key-env`. |
| `--auth default\|bearer\|header\|query\|none` | provider default | How the key is sent: bearer for `openai` and `ollama`, `x-api-key` for `anthropic`, the Gemini key header for `gemini`. |
| `--auth-header <name>` | none | Header name when `--auth header`. Required with it. |
| `--header "Name: value"` | none | Extra header, repeatable. The value is treated as a secret. |
| `--header-env "Name=ENV_VAR"` | none | Extra header whose value comes from the environment, repeatable. |
| `--tools auto\|native\|off` | `auto` | Tool calling for agent dimensions. `off` makes tool cases not applicable. |
| `--harness <name>` | none | Harness adapter when `--access harness`: `claude-code`, `codex`, `gemini`, `cursor`, `opencode`, `pi`, `mux`. Required with harness access. |
| `--harness-path <file>` | from PATH | Harness executable. |
| `--harness-arg <arg>` | none | Extra literal harness argument, repeatable. |
| `--harness-config-dir <dir>` | none | Harness config folder (account). |
| `--harness-env NAME=ENV_VAR` | none | Environment for the harness, repeatable. |
| `--harness-clean-env` | off | Give the harness a minimal environment plus `--harness-env`, so API keys and other variables in your shell do not reach it. |
| `--command <file>` | none | Executable for `--access command`. Required with command access. |
| `--command-arg <arg>` | none | Literal argument, repeatable, no shell parsing. `{promptFile}` and `{prompt}` are substituted. |
| `--command-input stdin\|file\|arg` | `stdin` | How the prompt reaches the command. |
| `--command-output text\|json` | `text` | How the response is read. |
| `--command-output-path <path>` | none | Dotted path into JSON output, for example `choices.0.message.content`. |
| `--timeout <seconds>` | 300 | Per request timeout. 1 to 3600. |
| `--episode-timeout <seconds>` | 900 | Per harness episode timeout. 10 to 86400. |

### Selection, depth and sampling

| Option | Default | Meaning |
|---|---|---|
| `--dimensions <list>` | `quick` | Comma-separated dimensions, sub-dimensions, template ids and presets (`full`, `quick`, `ranking`, `agent`, `coding-agent`, `integrity`); `-name` excludes. Repeatable; items apply in order. |
| `--depth quick\|standard\|thorough` | `standard` (or the settings default) | Sets the case targets and trials: at least 40 cases per dimension and 1 trial, 60 and 3, or 120 (and 30 per sub-dimension) and 5. Every depth gives each dimension enough cases for a `High` confidence label. See [SCORING.md](SCORING.md#case-targets). |
| `--cases <n>` | from depth | Minimum distinct applicable cases per dimension, 1 to 5000. Overrides depth. |
| `--sub-cases <n>` | from depth | Minimum distinct applicable cases per sub-dimension, 0 to 1000. Overrides depth. |
| `--variants <n>` | case targets | Give every template exactly n variants (1 to 50) instead of generating up to the case targets; repeated cases are kept. Cannot be combined with `--cases` or `--sub-cases`. |
| `--trials <n>` | from depth | Trials per case, 1 to 50. Overrides depth. |
| `--seed <n>` | random, recorded | Seed for every random choice. Also sent to providers that accept a sampling seed, counted up by one for each further trial of a case; for the others the run warns that answers can differ. |
| `--temperature <t>` | provider default | 0 to 2. |
| `--top-p <p>` | provider default | 0 to 1. |
| `--max-tokens <n>` | provider default | Maximum output tokens per response, at least 1. |
| `--reasoning-effort <level>` | provider default | `none`, `minimal`, `low`, `medium`, `high`, `xhigh` or `max`, where the provider supports it. |
| `--max-context <tokens>` | 32768, or detected | Upper bound for long-context cases, 1024 to 2000000. Longer cases are `NotApplicable`. When it is not given and the subject is an Ollama or OpenAI-compatible endpoint on this machine (127.0.0.1, ::1 or localhost), a real run asks the server for the context window that it gives the model and uses it when it is larger than 32768, printing the value on stderr; otherwise, and on every `--dry-run`, the limit is 32768. Cases that fit this limit but not the window of the server are left out too, see [Prompts that do not fit the context window](SUBJECTS.md#prompts-that-do-not-fit-the-context-window). |

### Run profile, time and journal

| Option | Default | Meaning |
|---|---|---|
| `--run-profile <file or name>` | none | Settings file, see [Run profiles](RUN_PROFILES.md). Options you give replace its run and step values; its values for a dimension, sub-dimension or template still apply. |
| `--pack <pack or pack/task>` | the packs that the profile's `packs` step has settings for | What the packs step runs, repeatable. Needs a profile that turns the step on. See [Which steps run](RUN_PROFILES.md#which-steps-run). |
| `--allow-commands` | off | Let the packs run their commands on this computer. The commands and the content hash are printed first. Without it, a packs step that needs commands is skipped with a warning. |
| `--packs-dir <dir>` | `./packs`, else the packs shipped with Waffle | Folder that holds packs. |
| `--workspace-dir <dir>` | temporary folder | Folder the workspaces of the packs are created in. |
| `--keep-workspaces` | off | Leave the workspaces of the packs behind for inspection. |
| `--streaming off\|on\|auto` | `off` | Stream responses. `auto` streams where the provider supports it. |
| `--attempt-timeout <seconds>` | `--timeout` | Limit for one request, 1 to 7200, for the subject and the judge. |
| `--first-output-timeout <seconds>` | none | Limit until the first output of a streamed response, 1 to 7200. |
| `--idle-timeout <seconds>` | none | Limit between two pieces of a streamed response, 1 to 7200. |
| `--trial-timeout <seconds>` | none | Limit for one trial, 1 to 86400. Waiting for a place does not count. |
| `--on-trial-timeout error\|fail` | `error` | Count a trial that reaches its limit as an error, or as failed. |
| `--run-timeout <seconds>` | none | Limit for the whole run, 1 to 604800. The run stops and is incomplete (exit 3). |
| `--pause <ms>` | `0` | Pause between trials, 0 to 600000. |
| `--journal <file>` | a file in the configuration folder | Journal for [resume](#resume). A file you name is kept after the run. |
| `--no-journal` | off | Keep no journal; an interrupted run cannot be resumed. |
| `--tag <name=value>` | none | A name and value kept in the report, repeatable. |

### Limits and budget

| Option | Default | Meaning |
|---|---|---|
| `--concurrency <n>` | 4 | Trials in flight, 1 to 64. |
| `--rpm <n>` | unlimited | Requests per minute cap. |
| `--max-retries <n>` | 4 | Transient error retries, 0 to 20. |
| `--max-tool-iterations <n>` | 12 | Tool loop limit per episode, 1 to 100. A case may raise the limit for itself (for example the long `agency` tasks), up to 100; it never lowers it. |
| `--max-error-rate <0..1>` | 0.05 | Above this the run is incomplete (exit 3). |
| `--stop-after-errors <n>` | 5 | Stop early when the first n trials all fail with the same error (for example a wrong model name or endpoint); 0 never stops. |
| `--max-tokens-total <n>` | none | Token budget, checked before each request with the most it may use (its prompt and `--max-tokens`, or an estimate). A request without room waits for those in flight. When none is in flight and there is still no room, the run stops cleanly and is marked incomplete. `--dry-run` warns when the estimate is near or above the limit. |
| `--max-cost-usd <x>` | none | Cost budget, checked the same way; needs `--price-input` or `--price-output`. |
| `--limits-without-judge` | off | Let these two budgets, `--max-requests` and the limits of a run profile count only the tested model. By default they count the judge too, and a judge request that could pass a limit is not sent. |
| `--price-input <usd per MTok>` | none | Enables cost estimates. |
| `--price-output <usd per MTok>` | none | Enables cost estimates. |
| `--keep-sandboxes` | off | Keep harness sandboxes for inspection. |
| `--yes` | off | Skip the confirmation of a harness run and of task packs with a harness or a command. Required for them when stdin is not interactive. |

### Judge

| Option | Default | Meaning |
|---|---|---|
| `--judge-model <name>` | none | Judge model. Without it, judged checks are `NotGraded`. |
| `--judge-provider openai\|ollama\|anthropic\|gemini` | `openai` | Judge API style. |
| `--judge-endpoint <url>` | provider default | Judge base URL. |
| `--judge-api-key-env <NAME>` | `WAFFLE_JUDGE_API_KEY` when set | Environment variable holding the judge key. |
| `--judge-votes <n>` | 1 | Votes for each judged check, an odd number from 1 to 15. See [Votes](JUDGING.md#votes). |
| `--judge-vote-policy majority\|unanimous` | `majority` | How the votes decide. |
| `--judge-price-input <usd per MTok>` | none | Input price of the judge. Without prices its cost is unknown, and `--max-cost-usd` counts only the tested model, with a warning. |
| `--judge-price-output <usd per MTok>` | none | Output price of the judge. |
| `--judge-family <family>` | detected | Override the judge's model family (used for the same-family warning). |
| `--judge-calibration <file>` | none | A calibration result written by `waffle judge calibrate --output`; its kappa is recorded in the report. |

### Output

| Option | Default | Meaning |
|---|---|---|
| `--output <file>` | stdout | JSON report path. `-` means stdout. |
| `--markdown <file>` | none | Markdown report path. |
| `--results-dir <dir>` | none | Write both reports as `<yyyyMMdd-HHmmss UTC>-<model slug>[-<label>].json` and `.md`. When given without `--output`, nothing is written to stdout. |
| `--label <text>` | none | Added to file names and the report. |
| `--transcripts none\|failed\|all` | `failed` | Transcript retention. `replay` needs `all`. |
| `--redact-endpoint` | off | Replace the host of the subject and judge endpoints with `***` everywhere in the reports, including the recorded command line, and leave out the name of this computer. |
| `--fail-under <id=score,...>` | none | Exit 1 when a listed dimension, sub-dimension or `overall` scores below its threshold (0 to 1). An id that the run does not evaluate is an error before the first request, also with `--dry-run` (exit 2). Repeatable. |
| `--suite-dir <dir>` | none | Extra suites, repeatable (holdout cases). |
| `--dry-run` | off | Print the case count, the case target and the dimension with the fewest cases, context limit, request estimate, token estimate and cost estimate to stdout, plus a warning for any dimension whose templates cannot reach the target, then exit 0. Sends no prompts to the model. An Ollama or OpenAI-compatible endpoint is asked for its context window, without loading the model (for a harness subject the harness is run once with `--version` to record its version; no episode starts). |
| `--quiet` | off | No progress or summary on stderr. |
| `--no-color` | off | No ANSI colors. Colors are also off when stderr is redirected or `NO_COLOR` is set. |
| `--log-file <file>` | none | Debug log through SyslogLogging. Secrets are redacted. |
| `--trace <file>` | none | Write a telemetry trace for `waffle trace`, compressed with gzip. Usual name: `<name>.trace.jsonl.gz`. A new run replaces the file, `resume` adds to it. See [Telemetry](TELEMETRY.md). |
| `--telemetry-level summary\|standard\|full` | `standard`, or the run profile | How much the trace holds. Needs `--trace`. |
| `--capture-content on\|off` | failed trials at `standard`, all at `full` | Keep prompts, responses and other content in the trace, or leave them out. Needs `--trace`. |

`waffle perf` and `waffle pack run` take the three trace options too.

### Console output

Only the JSON report goes to stdout, so `waffle run ... | jq '.dimensions[] | {id, score}'` works. Progress goes to
stderr: when stderr is a terminal, the dimension in progress has a single updating line and each finished dimension
gets a final line; when stderr is redirected, only plain lines are written. After the run a summary table goes to
stderr, followed by strengths, weaknesses, warnings and the paths of any files written:

```
╭──────────────┬───────┬──────────────┬──────────────┬───────┬────────────╮
│ Dimension    │ Score │ Compliance   │ 95% interval │ Cases │ Confidence │
├──────────────┼───────┼──────────────┼──────────────┼───────┼────────────┤
│ output       │  0.72 │ ████████▊░░░ │ 0.52 to 0.83 │     8 │ Low        │
│ instructions │  0.81 │ █████████▋░░ │ 0.72 to 0.93 │    10 │ Low        │
│ overall      │  0.76 │ █████████▏░░ │ 0.64 to 0.85 │    18 │            │
╰──────────────┴───────┴──────────────┴──────────────┴───────┴────────────╯
```

Cases counts cases (a template variant), not trials; each case runs `--trials` times. Confidence says how far the
score can be trusted, not how good it is: `High` needs at least 30 cases and a 95% interval no wider than plus or minus
0.08, `Medium` at least 20 cases and plus or minus 0.15, and `Low` is anything less (`Insufficient` means under 5
graded cases or too many errors). Every depth generates at least 40 cases per dimension, so the case count does not
hold a label back; a label below `High` then comes from a wide interval (the model is inconsistent on that dimension),
errors, or an uncalibrated judge. The report's JSON lists the reasons for each label, for example
`indicative: 18 cases (Medium needs 20)`. A `Strong:` line is a dimension or sub-dimension that scored 0.90 or more with
`Medium` or `High` confidence; a `Weak:` line one that scored 0.60 or less. Low-confidence results are never listed,
however high or low they score. "N of M cases fully compliant" counts cases where every trial passed every check, so
it can be lower than the score suggests: the score gives partial credit. See [SCORING.md](SCORING.md#confidence-labels).
The summary ends with a blank line.

The table is drawn with TUIKit. On a color terminal the bar is green at 0.90 and above, red at 0.60 and below and
yellow between, and the confidence label is colored as in the TUI. When the output encoding cannot show box drawing
characters (for example an old Windows code page), the same columns are printed in plain ASCII with `#` bars.
`--no-color` and `NO_COLOR` turn colors off.

The command line recorded in the report has every secret replaced by `***`: the value of `--api-key`, the value part
of every `--header`, and any key or header value read from the environment.

### Harness confirmation

A harness run executes a real agent with real tools in temporary sandboxes. On an interactive terminal, `run` asks for
confirmation and names the folder the sandboxes are created under. When stdin is not interactive, `--yes` is required;
without it the run exits with code 2. `--dry-run` never asks; it runs the harness executable once with `--version` to
record its version, which starts no agent episode.

## check

```
waffle check --model <name> [subject options] [judge options]
```

Sends one tiny request to the subject and prints the model, the served model, the latency, the response and the
token usage. When tools are enabled and the subject supports simulated tools, a second request offers one tool and
reports whether the model called it. An empty reply is a failed probe with its own explanation, because a connection that
returns nothing would look like a weak model. With `--judge-model`, the judge is probed the same way, and a warning is
printed when the judge is from the same model family as the subject. Exits 0 when the subject and the judge answered with
text, 1 otherwise. A model or endpoint that rejects a request with tools gets a note, not a failure: a run reports the
cases that need tools as not applicable and runs all others. Failures go to stderr.

With `--access harness`, `check` runs one short real agent episode in a temporary sandbox, so it asks for
confirmation first, like `run`; pass `--yes` when stdin is not interactive.

## list

```
waffle list dimensions [--suite-dir <dir>]
waffle list cases [--dimensions <list>] [--suite-dir <dir>]
waffle list harnesses
```

`list dimensions` prints every dimension with its description, sub-dimensions and access needs, then the presets.
`list cases` prints each template with its kind, graders and access needs, limited by `--dimensions` (default `full`). For a template with own cases or
changes it adds in parentheses whether it is off or changed, how many own cases it has and how many generated ones it leaves out.
`list harnesses` prints each adapter, its default executable, whether it supports multi-turn resume, and where it was
found on PATH.

## validate

```
waffle validate [--suite-dir <dir>]...
```

Validates each folder (positional paths are accepted too), or the built-in suites when none is given: the format,
references, and a self-test that every generated case's reference response passes its own checks. Prints `VALID` or
`INVALID` per target; `VALID` lines go to stdout, and `INVALID` lines, errors and warnings go to stderr. A folder that
holds no suite file is invalid. A folder can also [change built-in tests](CASE_FORMAT.md#changes-of-built-in-tests); these are then tested too. Exits 1 when any target is invalid.

## compare

```
waffle compare --baseline <a.json> --candidate <b.json> [options]
```

| Option | Default | Meaning |
|---|---|---|
| `--tolerance <0..1>` | 0.02 | Drops smaller than this are never a regression. |
| `--resamples <n>` | 2000 | Paired bootstrap resamples, 100 to 1000000. |
| `--seed <n>` | 1234 | Bootstrap seed. |
| `--allow-partial` | off | Compare the matched cases when the case sets differ, instead of failing. |
| `--output <base>` | none | Write `<base>.md` and `<base>.json`. |
| `--format table\|md\|json` | `table` on a terminal, else `md` | Format printed to stdout. `table` shows the dimensions and the sub-dimensions whose change is significant; `md` has every sub-dimension. Both end with `RESULT: PASS` or `RESULT: REGRESSION`. |
| `--no-color` | off | No ANSI colors in the table. |

Exits 1 on a regression, or when the case sets differ without `--allow-partial`. `too few cases to tell` means that no
change could be significant with so few matched cases. It is a warning and does not change the exit code
(`docs/SCORING.md`). `not certain` means that the score moved by more than the tolerance, but too few cases changed in one
direction to rule out chance. `md` and `json` also list every case that changed, with both scores.

## rank

```
waffle run --run-profile ranking --model <model> --output <model>.json     # once for each model
waffle rank <report.json> <report.json> ... [options]
```

| Option | Default | Meaning |
|---|---|---|
| `--dimension <id>` | the ten of the selection `ranking` | Rank by this dimension alone. |
| `--tests` | off | Check the tests instead of the models: the share of models that solve each template, its discrimination and its flags. Needs reports of at least five models. |
| `--format md\|json` | `md` | Output format. `json` also has every pair of models with its p-value, and with `--tests` every case. |
| `--output <file>` | stdout | Write to a file. |

A rank is a range, such as 2 to 5: models that cannot be told apart share it, and a model is first alone only when it is better than every
other one beyond chance. A report that does not qualify is listed without a rank and with the reason, for example too few trials. A `quick` run
never qualifies. [Validity](VALIDITY.md) explains the statistics, the conditions, and what a rank does not say. The exit code is 0 whatever the ranking is.

## report

```
waffle report <report.json> [--format table|md|json] [--output <file>] [--no-color]
```

Re-renders a report. On a terminal the default format is `table`: the model, run details and the summary table that
`run` prints. When stdout is redirected or `--output` is given, the default is `md`. `json` writes the report itself.

## replay

```
waffle replay <report.json> [--output <file>] [--markdown <file>] [judge options]
```

Re-grades the stored transcripts with the current graders without calling the model. The report must have been
written with `--transcripts all`; otherwise replay exits 1 with a message saying so. The paths of files written go to
stderr.

## judge calibrate

```
waffle judge calibrate --labels <file> --judge-model <name> [judge options] [--output <file>] [--timeout <seconds>]
```

Grades human-labeled verdicts (see `labels/README.md`) with the judge and prints the agreement and Cohen's kappa.
`--output` writes the result as JSON; pass that file to `run --judge-calibration` to record the kappa in a report.
A labels file with no labels, or labels from which no kappa can be computed, is an error (exit 1) with a message
saying so; the shipped `labels/judge-calibration.json` is empty until a person writes labels. A kappa below 0.6 is
reported with a note and exits 0. `run --judge-calibration` refuses a result file that records no kappa.

## view and tui

```
waffle view <report.json> [--results-dir <dir>]
waffle tui [--results-dir <dir>]
```

`view` opens a report in the TUI; when the terminal is not interactive it prints the Markdown report instead. A file
that is not a Waffle report exits 1. `tui` opens the home screen; it needs an interactive terminal and exits 2
otherwise. `--results-dir` chooses the folder the home screen lists (for `view`, the one you return to); it defaults
to the `resultsDirectory` setting (`results`).

## profile

```
waffle profile save <name> --model <name> [subject options]
waffle profile list
waffle profile show <name>
waffle profile delete <name>
```

A profile stores a subject (access, provider, endpoint, model, auth mode, header and key environment variable names,
harness and command settings). It never stores secrets: a literal `--api-key` and literal `--header` values are dropped
on save, with a note. Use a profile with `run --profile <name>` or `check --profile <name>`; options given on the
command line override the profile. Names may contain letters, digits, dots, dashes and underscores. `profile save`
over an existing name replaces it and says so; `profile list` with no profiles says where it looked.

## resume

```
waffle resume [<journal>] [options that differ from the first run]
```

Every run keeps a journal: its plan, each finished trial and each request's usage. When a run is canceled, crashes or
reaches a limit, `waffle resume` continues it. Finished trials are not sent again, earlier usage counts toward the
limits, and the scores are those of an uninterrupted run. A trial that was under way starts again.

```bash
waffle resume                                     # list the unfinished runs
waffle resume 20261225-182936-m-04ce717e          # by name, or by path
waffle resume run.jsonl --max-tokens-total 9000000
waffle resume run.jsonl --retry-errors            # after the endpoint came back
```

A trial that ended with an error is finished too: it counts as failed and is not sent again. When errors ended the run
(it stopped after identical errors, or passed `--max-error-rate`), `--retry-errors` runs those trials again. It is off by
default, because the extra attempts can raise the scores. The report counts them in `repeatedTrials` and has a warning,
and usage includes the first attempts. Graded trials and trials that ran out of their own time are never repeated.

The options of the first run are in the journal, with their paths in full, so a run can be resumed from any folder. An
option you give replaces the stored one. Limits, time limits, concurrency, retries, output and trace options may change. Anything that
changes the result (model, seed, trials, sampling, suites, the run profile, the Waffle version) is refused, and the
message names the difference.

Only one process can continue a run. `waffle resume` refuses a journal that a run or another resume has open, and names that
process. Without a journal name it lists such runs as `STILL RUNNING`. Lines of a journal that cannot be read are skipped with a warning, and
their trials run again; everything else counts once. The damaged lines stay in the file. Only the first line, with the plan,
must be whole. When a report file of the first run cannot be written any more, give another `--output`, `--markdown` or
`--results-dir`: the old one is then left out with a warning.

The [performance and packs steps](RUN_PROFILES.md#which-steps-run) of a run profile run after the remaining trials. A run that
was stopped during such a step can be resumed too, and sends no case again. A complete performance result is in the journal and is
not measured again. A measurement that was stopped starts over, and what it had used counts toward its limits. The packs step
is not in the journal: it runs from its start each time, and its limits count from zero again. `--retry-errors` runs both
steps once more.

Journals never keep the permission to run commands. When the first run had `--allow-commands`, `waffle resume` exits with
2 and asks you to give it again. The commands are printed before anything runs.

Journals are in `journals` in the configuration folder and are deleted when the run is complete. They hold the
transcripts the run retains, and only the owner can read them (on Windows, the folder's rights apply). API keys and
header values are never stored: give `--api-key` or `--header` again, or use `--api-key-env` from the start. An option
that contains a secret is left out too. `--redact-endpoint` applies to the report; the journal needs the endpoint.

## journal

```
waffle journal list [--older-than <age>]
waffle journal delete --older-than <age> [--dry-run] [--yes]
```

A run that is never resumed leaves its journal behind. Waffle does not delete such journals by itself. `list` shows the
files in the `journals` folder with age, size and model, the oldest first. `delete` removes those last written longer ago
than the age, after it lists them and asks. When it cannot ask, it needs `--yes`. `--dry-run` only lists them. An age is a
whole number of days or hours, such as `30d` or `12h`, from `1h` to `3650d`.

```bash
waffle journal delete --older-than 30d --dry-run
waffle journal delete --older-than 30d --yes
```

`delete` keeps, and names with the reason:

- a journal that a run or `waffle resume` has open, on file systems that support file locks,
- a file whose first line is not the plan of a run,
- a symbolic link. If the `journals` folder or the configuration folder is itself a link, it deletes nothing and exits
  with 1,
- a file that it cannot open for writing.

It looks only at `*.jsonl` files directly in that folder. A journal you placed elsewhere with `--journal` is yours to
delete. The runner's journals are not included: a [runner](RUNNER.md) keeps them with the run and deletes them when the
server has confirmed the results.

## run-profile

```
waffle run-profile list | show <file or name> | validate <file or name> | resolve <file or name> [run options]
```

`list` shows your own profiles and those that come with Waffle. `show` prints the JSON. `validate` prints each problem
on a line and exits 1 when there is one. `resolve` prints the settings a run would use and where each comes from;
`--all` includes defaults, `--format json` prints JSON. See [Run profiles](RUN_PROFILES.md).

## Files and environment variables

| Item | Meaning |
|---|---|
| `profiles.json`, `settings.json` | In the config folder: `%APPDATA%\waffle` on Windows, `$XDG_CONFIG_HOME/waffle` or `~/.config/waffle` elsewhere. |
| `run-profiles/`, `journals/` | In the config folder: your own run profiles, and the journals of unfinished runs. |
| `WAFFLE_CONFIG_DIR` | Overrides the config folder. |
| `WAFFLE_API_KEY` | Fallback subject key when neither `--api-key` nor `--api-key-env` is given. |
| `WAFFLE_JUDGE_API_KEY` | Fallback judge key when `--judge-api-key-env` is not given. |
| `NO_COLOR` | Disables colors. |

`settings.json` holds `resultsDirectory`, `defaultDepth` (used by `run` when `--depth` is not given), `theme`,
`defaultProfile`, `runConcurrency` and `suiteDirectories` (the suite folders the TUI loads; `run` uses only
`--suite-dir`). The TUI Settings screen edits it.

## Examples

```bash
# Local model through Ollama, the quick preset, JSON to a file and Markdown beside it
waffle run --provider ollama --model qwen3:8b \
  --dimensions quick --output qwen.json --markdown qwen.md

# Anthropic, everything except writing, with a judge from another family
waffle run --provider anthropic --model claude-sonnet-5-5 --api-key-env ANTHROPIC_API_KEY \
  --dimensions full,-writing --depth thorough \
  --judge-provider openai --judge-model gpt-6.1 --judge-api-key-env OPENAI_API_KEY \
  --results-dir results --label sonnet-full

# Codex as a harness, agent dimensions only
waffle run --access harness --harness codex --model gpt-6.1-codex --dimensions agent --yes

# Any command that reads a prompt on stdin
waffle run --access command --command llm --command-arg -m --command-arg mistral-large \
  --dimensions output,instructions

# Estimate first, then gate on two dimensions
waffle run --provider ollama --model qwen3:8b --dimensions full --dry-run
waffle run --provider ollama --model qwen3:8b --fail-under instructions=0.8,output=0.9 > report.json

# Save a profile and reuse it
waffle profile save ollama --provider ollama --model qwen3:8b
waffle check --profile ollama
waffle run --profile ollama --dimensions integrity --results-dir results

# Gate a model upgrade in CI (the baseline is a report you kept from an earlier run with the same selection and seed)
waffle compare --baseline prod-baseline.json --candidate results/new-model.json --output results/compare
```
