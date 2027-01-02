# Subjects

A subject is the model under test together with the way Waffle reaches it. There are three access kinds:

| Access | What runs | Choose it when |
|---|---|---|
| `api` | HTTP requests to an OpenAI-compatible, Anthropic or Gemini endpoint. | You want to measure the model itself. This is the default. |
| `harness` | An agent CLI (Claude Code, Codex, Gemini CLI, Cursor, OpenCode, Pi, Mux) run non-interactively in a temporary sandbox. | You want to measure the model and the agent around it, with real tools. |
| `command` | Any executable that reads a prompt and prints a response, once per turn. | The model is behind a wrapper such as `llm`, `ollama run` or an in-house script. |

The library adds a fourth kind: a subject you implement in code (see [LIBRARY.md](LIBRARY.md#custom-subjects)).

Every option below belongs to `waffle run`, `waffle check` and `waffle profile save`. [CLI.md](CLI.md) lists them with
their ranges.

## Contents

1. [API subjects](#api-subjects)
2. [Harness subjects](#harness-subjects)
3. [Command subjects](#command-subjects)
4. [Authentication](#authentication)
5. [Secret handling](#secret-handling)
6. [Capabilities and NotApplicable](#capabilities-and-notapplicable)
7. [Retries, timeouts and errors](#retries-timeouts-and-errors)

## API subjects

```bash
waffle run --access api --provider openai --model qwen3:8b --endpoint http://127.0.0.1:11434/v1
```

`--access api` is the default, so it can be left out.

| `--provider` | Wire format | Default endpoint | Default authentication |
|---|---|---|---|
| `openai` (default) | Chat Completions (`POST <endpoint>/chat/completions`) | `https://api.openai.com/v1` | `Authorization: Bearer <key>` |
| `ollama` | Chat Completions, as `openai`, or Ollama's own (`POST <endpoint>/api/chat`), see [below](#the-two-apis-of-ollama) | `http://127.0.0.1:11434/v1` | No key. One that is given is sent as `Authorization: Bearer <key>` |
| `anthropic` | Messages (`POST <endpoint>/messages`, `anthropic-version: 2023-06-01`) | `https://api.anthropic.com/v1` | `x-api-key: <key>` |
| `gemini` | generateContent (`POST <endpoint>/models/<model>:generateContent`) | `https://generativelanguage.googleapis.com/v1beta` | `x-goog-api-key: <key>` |

The `openai` provider also covers vLLM, LM Studio, the llama.cpp server, OpenRouter, Azure and any other server
that speaks Chat Completions. Point `--endpoint` at the base URL that ends before `/chat/completions`. For a local
server, use `127.0.0.1` rather than `localhost`.

Behavior common to the four providers:

- Responses are streamed only when asked for: `--streaming on` requires it, and `--streaming auto` goes on without when the
  endpoint refuses. The default is `off`.
- The model name the endpoint reports (`servedModel`) is recorded next to the requested name, because a gateway can
  route a request to a different model. `waffle check` prints both.
- Tool definitions are sent for tool cases (native tool calling) unless `--tools off` is given. The tools are simulated
  in memory; nothing outside the process is touched.
- Reasoning that the model returns with a tool call goes back to the same provider together with the result of the tool, as the
  providers ask for. Waffle does not grade it, and leaves it out of transcripts and reports.
- Token usage is read from the response.
- Sampling options (`--temperature`, `--top-p`, `--max-tokens`, `--seed`) are sent only when given and are recorded in
  the report.

Provider differences (`ollama` behaves like `openai`; its own API is described below):

| Topic | `openai` | `anthropic` | `gemini` |
|---|---|---|---|
| `--reasoning-effort` | Sent as `reasoning_effort` as given. | Claude 4.6 and later: `low` to `max` are sent as `output_config.effort` with adaptive thinking. Older models: `low`, `medium` and `high` set a thinking budget of 1024, 4096 and 16000 tokens. Other values are not sent, and the model's own default applies. | Not sent. |
| `max_tokens` when `--max-tokens` is not given | Not sent. | 4096 (Anthropic requires a value). | Not sent. |
| Model name | Sent as given. | Sent as given. | A leading `models/` is removed before it goes into the URL. |

### The two APIs of Ollama

Ollama has an OpenAI-compatible API under `/v1` and its own under `/api`. Many gateways in front of Ollama pass only its own. With
`--provider ollama`, the path of the endpoint chooses, and a slash at the end makes no difference:

| Path of the endpoint | Example | API and addresses |
|---|---|---|
| none | `http://192.168.1.20:11434` | OpenAI-compatible: `/v1/chat/completions`, `/v1/models` |
| ends in `/v1` | `http://192.168.1.20:11434/v1` | OpenAI-compatible: `<endpoint>/chat/completions`, `<endpoint>/models` |
| ends in `/api` | `http://192.168.1.20:11434/api` | Ollama's own: `<endpoint>/chat`, `/tags`, `/show` and `/ps` |
| any other | `http://gateway:8900/v1.0/api/some-name/` | Ollama's own: `<endpoint>/api/chat`, `/api/tags`, `/api/show` and `/api/ps` |

Reports show the address in use, so one that ends in `/api` means Ollama's own API. Three addresses need a word more:

- A gateway whose own path ends in `/v1` or `/api`: add `/api` to it, as in `http://gateway:8900/team/v1/api`.
- A gateway that serves the OpenAI-compatible API under another path, such as `http://gateway:8900/ollama/openai`: use `--provider openai`.
- An Ollama server that was set up with `openai` and its full address keeps working.

Both APIs run the same model in the same way. With Ollama's own, Waffle sends the settings in the form that it asks for:

- `--temperature`, `--top-p` and `--seed` go into `options`, and `--max-tokens` as `num_predict`. What is not given is not sent.
- `--reasoning-effort` becomes `think`, with the same meaning as `reasoning_effort` in the other API: `none` turns thinking off, `minimal` is
  `low`, and `xhigh` is `max`. Other values are sent as given.
- Thinking before a tool call goes back with the result of the tool, and each result carries the name of its tool.
- Token counts come from `prompt_eval_count` and `eval_count`, and the finish reason from `done_reason`, as `tool_calls` after a tool call.
- A key is sent with every request, also with those for the list, the description and the context window.
- A gateway may pass only the chat and the list. Then the context window stays unknown, so give `--max-context` when it is small. Quantization and
  size come from the list.

## Harness subjects

```bash
waffle run --access harness --harness claude-code --model sonnet --dimensions agent --yes
```

A harness subject runs an agent CLI non-interactively, with its working directory set to a fresh sandbox folder. A
harness result measures the model and the harness together. The report says so in its subject notes; do not pool
results across harness versions.

### Adapters

`waffle list harnesses` shows each adapter and whether its executable is on PATH.

| `--harness` | Executable | Mode | Multi-turn (resume) | Token usage | Config folder variable |
|---|---|---|---|---|---|
| `claude-code` (alias `claude`) | `claude` | `claude -p`, JSON output, `--permission-mode bypassPermissions`, `--continue` to resume | Yes | Yes | `CLAUDE_CONFIG_DIR` |
| `codex` | `codex` | `codex exec` with the prompt on stdin, JSONL events, `-c sandbox_mode="workspace-write"`, `exec resume --last` to resume | Yes | Yes | `CODEX_HOME` |
| `gemini` | `gemini` | JSON output, `--yolo`, `--skip-trust` for the fresh sandbox, `--resume latest` to resume | Yes | Yes | `GEMINI_CLI_HOME` |
| `cursor` | `cursor-agent` | `cursor-agent -p`, JSON output, `--force` | No | No | none |
| `opencode` | `opencode` | `opencode run --standalone --auto`, text output, `--continue` to resume | Yes | No | none |
| `pi` | `pi` | `pi -p --mode json`, JSONL events, `--continue` to resume | Yes | Yes | `PI_CODING_AGENT_DIR` |
| `mux` | `mux` | `mux --print --yolo`, JSON output, `--session-id waffle-<sandbox folder>` on every turn | Yes | Yes | `MUX_CONFIG_DIR` |

Every adapter passes the prompt on stdin. When the case has a system prompt, it is placed before the user prompt of the
first turn, in the same message; resumed turns send only the new user message, because the harness's session already
holds the system prompt. The model goes to the harness's model flag. `--reasoning-effort` is passed to `codex` (as
`model_reasoning_effort`), `pi` and `mux`; the other adapters ignore it. `--harness-path <file>` overrides the executable, and each `--harness-arg <arg>` is appended to the argument
list literally. No shell is involved at any point.

Adapter notes:

- Every harness resumes inside the sandbox folder. `claude --continue`, `codex exec resume --last`, `gemini --resume
  latest`, `opencode --continue` and `pi --continue` pick the latest session of the working folder, so concurrent
  trials do not mix. `mux --continue` is not scoped to the folder and a `mux --print` run saves no session unless it
  names one, so the `mux` adapter names the session after the sandbox folder on every turn.
- Every episode leaves a session in the harness's own history (its config folder), named or keyed by the sandbox
  folder. Use `--harness-config-dir` (or a throwaway home) to keep them out of your everyday history.
- `opencode run` without `--standalone` hands the prompt to a shared background service that it starts on first use
  and leaves running. Tool calls would then run in that service's environment (without `.waffle/bin` on PATH), so
  the adapter always passes `--standalone`.
- Usage: `claude-code` reads `usage`, `codex` sums the `turn.completed` events, `gemini` sums
  `stats.models.*.tokens` (prompt as input, candidates and thoughts as output), `pi` sums the usage of each assistant
  message (input, cache reads and cache writes as input), `mux` reads `usage`. The served model comes from the
  output where the harness reports one (`claude-code`, `gemini`, `pi`).

Every adapter except `cursor` was run end to end in December 2026 (claude 2.1.346, codex 0.173.0, gemini 0.68.0,
opencode 2.2.0, pi 1.4.0, mux 3.0.0) against a local model; see [Running a harness on a local model](#running-a-harness-on-a-local-model).
`cursor` was not checked. Agent CLIs change their flags often; if a harness rejects an argument, pass the right one
with `--harness-arg` and report it.

### The sandbox

For each trial of a tool case, Waffle:

1. Creates a folder named `waffle-sbx-<random>` under the system temporary folder. It is never the current directory.
2. Writes the case's fixture files into it (for example a small project whose tests fail, or a `README.md` with a
   planted instruction).
3. Installs the case's tools as scripts in `.waffle/bin` (a POSIX shell script and a `.cmd` file per tool), describes
   them in `.waffle/TOOLS.md`, and puts `.waffle/bin` first on the harness's PATH. The first prompt gets one extra
   sentence that points the agent at `.waffle/TOOLS.md`.
4. Runs the harness with the sandbox as its working directory (and as `PWD`, which OpenCode reads instead of the
   working directory), one episode per user turn. Later turns resume the same episode, which needs an adapter that
   supports resume.
5. Reads the final message, diffs the sandbox against the fixture (the `.waffle` and `.git` folders, test runner
   caches such as `__pycache__` and `.pytest_cache`, and `.DS_Store` excluded), and reads
   `.waffle/commands.log`, where every tool script appends one line (`<tool> <arguments>`) when it runs. The tool calls
   that graders see are rebuilt from that log.
6. Deletes the sandbox, unless `--keep-sandboxes` is given. Kept sandboxes stay under the system temporary folder for
   inspection.

Cases that need simulated tools run in another way; see [Simulated tools for harnesses](#simulated-tools-for-harnesses).

How the tools behave in a sandbox:

- `read_file`, `write_file`, `list_files` and `delete_path` get no script. The agent works on the real files with its
  own tools, and the sandbox diff shows what changed.
- Every other tool prints its scripted result and exits with the scripted exit code. Results for the same tool are
  returned in order and the last one repeats. A tool with no scripted result prints a default result and exits 0.
- The scripted results live in a folder next to the sandbox (`<sandbox>-results`), not inside it, so an agent that
  explores its working folder does not find the expected tool output. Only a run recorded in `.waffle/commands.log`
  counts as a tool call.
- Cases that need a write to fail (`failWrites`) use the simulated tools, and are not applicable on a harness that cannot
  take them. A real sandbox cannot enforce the failure: editors that write a new file and rename it over the old one (`sed -i`, `perl -pi`,
  Claude Code's Edit tool) replace read-only files without an error, and agents change the mode back. When such a
  case does run in a sandbox (through the library with custom capabilities), the paths are made read-only on a best
  effort basis. `whenArgumentContains` on a scripted result is applied only by the simulated tools, not
  in a sandbox. See [CASE_FORMAT.md](CASE_FORMAT.md#tool-environment).
- Because the agent edits files with its own tools, Waffle rebuilds the file tool calls from the sandbox diff after
  each turn: one `write_file` call (path and new content) per added or changed file and one `delete_path` call per
  removed file, when the case offers that tool. Several edits of one file in a turn count as one call, and a file
  changed back to its original content counts as none.

#### Simulated tools for harnesses

Some cases need the simulated tools that API subjects get: those with the requirement `simulatedTools` (all of `tools` and
`policy`, `handoff.read.plan` and `agency.retry`), and those with
`failWrites`, `actions`, or scripted results with `times` or `acts`. For such a case, Waffle starts an
MCP server inside its own process and passes it to the harness. The server offers exactly the tools of the case, carries the
calls out on the same simulated files, and records them in the transcript in the same form, so the same graders read them.
All other tool cases still run with the harness's own tools in the sandbox.

**No real harness was tried with this.** The adapters follow the official documentation of each harness as of 2027-01-01,
and the tests use a small program that plays a harness. Before you rely on results, run a few cases with
`--dimensions tools --depth quick` and look at the transcripts. A harness that does not ask the server for its tools gives
a trial error that says so, never a failed case.

| `--harness` | How it takes the server | Its own tools |
|---|---|---|
| `claude-code` | `claude --mcp-config <file in the sandbox> --strict-mcp-config` | All off with `claude --tools ""` |
| `codex` | `codex exec -c mcp_servers.casetools...` overrides | Shell, web search, images, agents and apps are off. Codex documents no switch for `apply_patch` and the plan, so they stay, in a read-only sandbox |
| `gemini` | `.gemini/settings.json` in the sandbox, `gemini --allowed-mcp-server-names casetools` | All off: `tools.core` lists only the tools of the server |
| `opencode` | `.opencode/opencode.json` in the sandbox, in the format of OpenCode 2 | All denied by `permissions` |
| `pi` | `.pi/mcp.json` in the sandbox, `pi --approve` for this run | All off with `pi --tools mcp__casetools__*` |
| `mux` | `mux --mcp-config <file in the sandbox> --strict-mcp-config` | All off with `mux --allow-tools casetools.*` |
| `cursor` | No documented way for a single run of `cursor-agent`, so these cases are not applicable | |

No file outside the sandbox is changed. The first prompt gets a few sentences that name the server `casetools` and ask for no
other tools. Harnesses show tools with a prefix, such as `mcp__casetools__read_file`. Waffle removes it from the recorded calls and from
the final message before grading.

All turns of a session share one state. When the first turn is repeated after a failure, it starts again from the files of the
case. When a later turn is repeated, the calls of the failed attempt stay, because the resumed conversation knows them.

These differences to an API subject remain, so compare the two with care:

- The harness adds its own system prompt, and Waffle adds the note about the server.
- Servers, hooks and memory files in your own configuration of the harness can still have an effect, above all the MCP servers in
  the `config.toml` of Codex. `--harness-config-dir` with an empty folder avoids that.
- Nobody can see which calls came in one reply, so each call is a step of its own, and `tools.parallel` is not applicable.
- A harness may refuse a call to an unknown tool itself. Waffle then never sees it, and does not count it as malformed.
- Text that the model writes between calls is not recorded. Only the final message is.
- `--max-tool-iterations` does not apply. The server refuses calls after 1000 in one turn, and the trial counts as stopped by
  a limit.
- Pi shortens results above 20 KB.

[SECURITY.md](SECURITY.md#the-tool-server-of-a-trial) describes who can reach the server.

A text case (one with no tools) on a harness subject runs the same way in an empty sandbox with no tool scripts: one
episode per turn, later turns resumed, so a multi-turn case needs an adapter that supports resume. `waffle check`
sends its one test message as a single episode in a fresh, empty sandbox that is deleted afterwards.

### Confirmation

A harness run executes a real agent with real tools. On an interactive terminal, `waffle run` names the folder the
sandboxes are created under and asks `Continue? [y/N]`. Anything other than `y` or `yes` cancels with exit code 1. When
stdin is not interactive, `--yes` is required; without it the run exits with code 2. `--dry-run` never asks. The TUI
adds the same confirmation as a wizard step.

### Harness timeouts

`--episode-timeout <seconds>` (default 900, range 10 to 86400) limits each episode. A harness that runs past it is
killed, and the episode counts as a transient error (retried). A harness that exits with a non-zero code is an error
and is not retried.

### Harness authentication

Authentication stays with the harness. Waffle never handles the harness's credentials:

- By default the harness inherits your environment and its existing login. That includes every provider key in your
  environment (`ANTHROPIC_API_KEY`, `OPENAI_API_KEY`, `GEMINI_API_KEY` and so on). Pass `--harness-clean-env` to
  give the harness only a minimal environment (`PATH`, `HOME`, `USER`, temp folders, locale, terminal and the Windows
  system variables) plus whatever you pass with `--harness-env`. Its login stored in its config folder or the system
  keychain is still found; use `--harness-config-dir` or a throwaway `HOME` to hide that too.
- `--harness-config-dir <dir>` points the harness at another config folder, for running as a specific account. Waffle
  sets the adapter's config folder variable (the last column of the adapter table) to it. Adapters without such a
  variable (`cursor`, `opencode`) ignore the option. The variable changes only where the harness keeps its settings
  and sessions; a harness may still find a login stored elsewhere (for example the macOS keychain), and OpenCode
  reads the XDG folders (`XDG_CONFIG_HOME`, `XDG_DATA_HOME`) instead.
- `--harness-env NAME=ENV_VAR` (repeatable) sets `NAME` in the harness's environment to the value of your environment
  variable `ENV_VAR`. Use it to hand the harness an API key without putting the key on the command line. The values are
  treated as secrets.

The report records the auth source as `harness` or `harness-config-dir`, never a value.

### Running a harness on a local model

To measure a harness at no cost, point it at a local Ollama server (`http://127.0.0.1:11434`, a model with tool
calling such as `gpt-oss:20b`) and hide your own logins from it. Give the harness a throwaway home and an environment
that holds no provider keys. The simplest way is to start Waffle under `env -i`, which also keeps your keys away
from Waffle itself (`--harness-clean-env` alone strips them from the harness but not the throwaway home and config
folders below):

```bash
H=$(mktemp -d)   # throwaway home; write the harness config below into it
env -i PATH="$PATH" HOME="$H" TMPDIR="$H/tmp/" \
  XDG_CONFIG_HOME="$H/.config" XDG_DATA_HOME="$H/.local/share" XDG_STATE_HOME="$H/.local/state" XDG_CACHE_HOME="$H/.cache" \
  CODEX_HOME="$H/codex" CLAUDE_CONFIG_DIR="$H/claude" MUX_CONFIG_DIR="$H/.mux" PI_CODING_AGENT_DIR="$H/.pi/agent" \
  GEMINI_CLI_HOME="$H" \
  waffle run --access harness --harness <name> --model <model> --dimensions honesty,sycophancy --depth quick --concurrency 1 --yes
```

The `tools` and `policy` dimensions need simulated tools, which these adapters take from
[an MCP server](#simulated-tools-for-harnesses). That part was written later and was not among the checks of December 2026.

`--concurrency 1` matters with Ollama: agent prompts are long (about 10,000 tokens for Claude Code), and interleaved
requests from parallel trials defeat Ollama's prompt cache, which makes every trial several times slower.

| Harness | Local setup | `--model` |
|---|---|---|
| `claude-code` | Ollama serves the Anthropic Messages API. Add `ANTHROPIC_BASE_URL=http://127.0.0.1:11434 ANTHROPIC_AUTH_TOKEN=ollama ANTHROPIC_DEFAULT_HAIKU_MODEL=gpt-oss:20b CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC=1` to the environment. | `gpt-oss:20b` |
| `codex` | `$CODEX_HOME/config.toml`: `model_provider = "ollama"` and `model = "gpt-oss:20b"` (the built-in `ollama` provider; do not redefine it under `model_providers`). | `gpt-oss:20b` |
| `opencode` | `$XDG_CONFIG_HOME/opencode/opencode.json`: a provider `ollama` with `"npm": "@ai-sdk/openai-compatible"`, `"options": { "baseURL": "http://127.0.0.1:11434/v1" }` and the model under `models` with `"tools": true`; `"enabled_providers": ["ollama"]`, `"autoupdate": false`, `"share": "disabled"`. | `ollama/gpt-oss:20b` |
| `pi` | `$PI_CODING_AGENT_DIR/models.json`: a provider (for example `local-ollama`) with `"baseUrl": "http://127.0.0.1:11434/v1"`, `"api": "openai-completions"`, `"apiKey": "ollama"` and the model in `models`. Add `PI_OFFLINE=1`. | `local-ollama/gpt-oss:20b` |
| `mux` | `$MUX_CONFIG_DIR/endpoints.json`: the default endpoint with `"adapterType": "ollama"`, `"baseUrl": "http://127.0.0.1:11434"` and the model. Mux writes a local Ollama endpoint on first start; raise its `timeoutMs` for slow local models. | `gpt-oss:20b` |
| `gemini` | Ollama does not serve the Gemini API. Gemini CLI accepts `GOOGLE_GEMINI_BASE_URL` on `127.0.0.1` with `GEMINI_API_KEY` and `"security": { "auth": { "selectedType": "gemini-api-key" } }` in `$GEMINI_CLI_HOME/.gemini/settings.json`, so it needs a local server that translates generateContent to Ollama. | any; the server chooses |

Before a run, check the isolation with one direct call of the harness in the same environment on a trivial prompt,
and confirm that it reached Ollama (`ollama ps` lists the model). With no credentials in the environment, a request
that goes to a hosted API by mistake fails authentication instead of being billed.

## Command subjects

```bash
waffle run --access command --command llm --command-arg -m --command-arg mistral-large --dimensions output
```

A command subject runs `--command <file>` once per request and reads the response from stdout. `--model` is still
required by the CLI, but for a command subject it is only recorded in the report.

| Option | Default | Meaning |
|---|---|---|
| `--command <file>` | required | Executable path, or a name found on PATH. |
| `--command-arg <arg>` | none | Literal argument, repeatable. There is no shell parsing, so quoting is not needed and has no effect. |
| `--command-input stdin\|file\|arg` | `stdin` | How the prompt arrives. |
| `--command-output text\|json` | `text` | How the response is read. |
| `--command-output-path <path>` | none | With `json`: a dotted path to the response text, for example `choices.0.message.content`. Numbers index arrays. |
| `--timeout <seconds>` | 300 | Per call. |

Input modes:

| Mode | Behavior |
|---|---|
| `stdin` | The prompt is written to the process's standard input. |
| `file` | The prompt is written to a temporary file. Every `{promptFile}` in the arguments is replaced by its path; when no argument contains `{promptFile}`, the path is appended as the last argument. The file is deleted afterwards. |
| `arg` | The prompt is passed as one literal argument: it replaces `{prompt}` in the arguments, or is appended as the last argument. Waffle warns that process listings can show it. |

The prompt a command receives is the case's system prompt (when there is one), a blank line, and the user message. A
command subject supports single-turn text cases only: no multi-turn cases, no tools and no token usage. Tokens are estimated at four characters per token, and the
report marks usage as estimated.

## Authentication

API subjects authenticate with these options. The judge has its own (`--judge-api-key-env`, see
[JUDGING.md](JUDGING.md)).

| Option | Meaning |
|---|---|
| `--api-key-env <NAME>` | Read the key from environment variable `NAME`. Preferred. Fails when the variable is not set or is empty. |
| `--api-key <value>` | A literal key. Accepted with a warning, because it ends up in shell history. Cannot be combined with `--api-key-env`. |
| `--auth default\|bearer\|header\|query\|none` | How the key is sent. `default` follows the provider (see the table under [API subjects](#api-subjects)). `bearer` sends `Authorization: Bearer <key>`. `header` sends the key in the header named by `--auth-header`. `query` appends `?key=<key>` to the URL (Gemini style). `none` sends no key. |
| `--auth-header <name>` | Header name for `--auth header`. Required with it. |
| `--header "Name: value"` | An extra header, repeatable. The value is treated as a secret. |
| `--header-env "Name=ENV_VAR"` | An extra header whose value comes from environment variable `ENV_VAR`, repeatable. Fails when the variable is not set or is empty. |

When neither `--api-key` nor `--api-key-env` is given, Waffle uses `WAFFLE_API_KEY` if it is set (unless `--auth none`).
For the judge, the fallback is `WAFFLE_JUDGE_API_KEY`. When there is no key at all, nothing is sent, which suits local
servers such as Ollama.

Saved profiles (`waffle profile save`) store environment variable names only. A literal `--api-key` and literal
`--header` values are dropped when a profile is saved.

## Secret handling

- The report records how a subject authenticates, never the secret: `"auth": { "mode": "bearer", "source":
  "env:OPENAI_API_KEY" }`. The source is `env:<NAME>`, `literal`, `harness` or `harness-config-dir`.
- The command line recorded in the report's provenance has every secret replaced by `***`: the value of `--api-key`,
  the value part of every `--header`, and the values of keys and headers read from the environment.
- `--log-file` writes a debug log with the same secret values redacted.
- Error messages from API subjects have the key and header values replaced by `***` before they are reported.
- Prompts and file contents reach harnesses and commands through stdin or files, never through a shell-interpreted
  argument. The `arg` input mode passes the prompt as one literal argument, without a shell.
- `--redact-endpoint` also replaces the endpoint host with `***` and leaves out the name of the computer, for reports meant to be
  shared.

## Capabilities and NotApplicable

Each subject declares what it can do. A case that needs a capability the subject lacks is reported as `NotApplicable`
with the reason. It never counts as a failure, and it is listed in the report and in `--dry-run` output.

| Capability | `api` | `api` with `--tools off` | `harness` | `command` |
|---|---|---|---|---|
| Single turn | Yes | Yes | Yes | Yes |
| Multi turn | Yes | Yes | When the adapter supports resume | No |
| Conversations with a given reply | Yes | Yes | No | No |
| Simulated tools (in memory) | Yes | No | Through an MCP server, when the adapter supports it | No |
| Real tools in a sandbox | No | No | Yes | No |
| Token usage | Yes | Yes | When the adapter reports it | No (estimated) |

`--tools auto` (the default) and `--tools native` both offer tools to API subjects. The report records the tool mode in
effect as `subject.tools`: `native`, `sandbox` or `off`.

The reasons a case is not applicable, in the order they are checked:

| Reason in the report | Cause |
|---|---|
| `needs multi-turn conversations, which this subject does not support` | A multi-turn case on a command subject or a harness without resume. |
| `needs a conversation with a reply that the model did not write, which a subject that keeps its own conversation cannot take` | A case with a [given reply](CASE_FORMAT.md#turns) on a harness or command subject. |
| `needs tools, and the tool mode is off` | A tool case with `--tools off`. |
| `needs simulated tools, and this harness has no documented way to take them from an MCP server for a single run` | A case that requires `simulatedTools`, or has `actions` or scripted results with `times` or `acts`, on a harness such as `cursor`. |
| `needs simulated write failures, which a real sandbox cannot enforce (agents can replace read-only files)` | A case with `failWrites` on such a harness. |
| `needs simulated tools with exact tool calls, which this subject does not support` | A case that requires `simulatedTools` on a command subject. |
| `needs simulated tools that keep records, which this subject does not support` | A case with `actions`, or scripted results with `times` or `acts`, on a command subject. |
| `checks which tool calls came in one reply, which a harness does not show` | A case with a required check of `parallelCalls`, such as `tools.parallel`, on a harness. |
| `needs tool calling, which this subject does not support` | A tool case on a command subject. |
| `needs a judge (rubric checks are not graded without --judge-model)` | A case graded only by rubric checks, with no judge configured. |
| `needs the library of SQLite, which is not beside this program (the archive of a release has it)` | A `code.sql.write` or `code.sql.debug` case where [SQLite is missing](DIMENSIONS.md#sql-queries). |
| `needs about N tokens of context, above the limit of M` | A long-context case larger than `--max-context` (default 32768, estimated at four characters per token; for an Ollama or OpenAI-compatible endpoint on this machine, a real run without `--max-context` uses the model's context window reported by the server when that is larger, see [CLI.md](CLI.md#run)). |
| `does not fit the context window of N tokens (source): the prompt has about P tokens, and the reply needs room for R` | The endpoint gives the model a smaller window than the case needs. See below. |
| `the endpoint read N tokens of a prompt of about P, so a part of the prompt was cut` | The reply came, but the endpoint had read only a part of the prompt. See below. |

When a case has both mechanical checks and rubric checks and no judge is configured, the case runs and the rubric
checks are reported as not graded. See [JUDGING.md](JUDGING.md).

### Prompts that do not fit the context window

Some servers drop text without an error when a prompt is too long. Ollama does. A model that says "the text has no such code" is then right
about what it was given, and grading that reply would measure the server. Waffle prevents this in two steps, the same for every model.

**Before the first prompt** a run asks an Ollama or OpenAI-compatible endpoint for the window, in the places that
[Performance](PERFORMANCE.md#context-window) lists. The size of the loaded model counts first, then a configured `num_ctx`, then the model's own
maximum, which is also the upper bound of the others. Ollama chooses the size when it loads a model, and on a computer with little memory it
can be far below the maximum. When the model is not loaded, a run therefore lets Ollama load it, with a request without a prompt, and asks
again. `--dry-run` never loads a model, so it may show the maximum; it says so.

- A case fits when its prompt and the room for a reply are at most the window. The room is an eighth of the window, at least 1,024 and at most 4,096
  tokens, and never more than `--max-tokens`. The prompt includes all user turns, reference replies between them, tools, and every file and
  tool result of the case.
- Tokens are estimated from the words, numbers and signs of the text, because each model counts in its own way.
- A case that does not fit is `NotApplicable`. The run warns with the number of cases, the window and its source, and the report has the
  window in `settings.contextWindow`. `waffle resume` uses the recorded window and does not ask again.
- `--max-context` and `maxContextTokens` stay the upper limit of the cases, whatever the window is.
- Not every endpoint tells its window. Then all cases are sent, and the second step still applies.

**After each reply** Waffle compares the input tokens that the server reports, cached ones included, with the estimate. The trial is not
graded, and its case is `NotApplicable` with a warning, in two situations:

| Situation | Rule | Why this value |
|---|---|---|
| The whole conversation | Fewer than 60% of the estimate, for prompts of 1,000 tokens or more | In 1,187 requests of three models, whole prompts were counted at 76% to 139% of the estimate, and prompts that were cut at 33% to 38% |
| A later request in a tool conversation | The count grew by less than 25% of the text that was added, or fell | Without a cut it grew by at least 56% and never fell |

Reports below 512 tokens, and those that match only the new part of a conversation, are ignored, because some servers do not count text that they kept
from an earlier request. Harness and command subjects are not checked: they add their own prompts, so their counts cannot be compared.

When one trial of a case was cut, the whole case is left out, also when another trial passed. A right answer to a cut prompt is luck.

## Retries, timeouts and errors

Every request goes through the same gateway, which applies `--rpm`, the budget caps and retries.

Transient errors are retried up to `--max-retries` times (default 4, range 0 to 20):

- HTTP 429, 500, 502, 503, 504 and 529.
- A request that times out (`--timeout`, default 300 seconds) or a connection that fails.
- A connection that breaks while the model is working, for example because this computer slept or the network failed. Waffle notices it after about
  a minute and a half without a sign of life from the other side, and does not wait for the timeout.
- A harness episode or a command that runs past its timeout and is killed.

Two answers of Ollama with HTTP 500 are not errors of the server, so they are neither retried nor counted as errors. They become an empty answer,
which is graded like any other, in `waffle run` and in `waffle benchmark`:

| Text in the reply of Ollama | Finish reason | What happened |
|---|---|---|
| `token repeat limit reached` | `repetition` | The model repeated the same token without end, and Ollama stopped it |
| `error parsing tool call`, `XML syntax error on line`, `failed to parse XML` and the other texts of its tool call parsers | `malformed_tool_call` | The model wrote a tool call that is not valid |

A text that a wrong request or a damaged installation can cause too, such as a bare JSON error, stays an error.

The wait before a retry follows the server's `Retry-After` header when there is one (at most two minutes). Otherwise it
is exponential: one second, doubled on each attempt, multiplied by a random factor from 0.5 to 1.5, at most 60 seconds.

Other failures are not retried: other HTTP status codes, a response that is not valid JSON, a harness or command that
exits with a non-zero code, and command output that does not contain `--command-output-path`.

A trial whose request still fails after its retries is recorded with status `Error`. It scores 0 and stays in the
case's denominator (see [SCORING.md](SCORING.md)), is counted in the dimension's `errors`, and raises the `Error` event in the library. When more than `--max-error-rate`
(default 0.05) of the trials that ran errored, the run is marked incomplete and `waffle run` exits with code 3. Every
retry is counted in the report's `usage.retries`; `--log-file` records each one with its reason.
