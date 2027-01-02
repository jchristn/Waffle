# Waffle 0.2.0 plan

Waffle 0.1.0 is a library and a command line tool that scores how a model or agent behaves. Version 0.2.0 (alpha) adds the evaluation capabilities that today exist only in Armada, a run configuration that reaches every step, telemetry for every request and check, and a server with a dashboard, a REST API and an MCP API.

Status: phases 0 to 7 in progress on `feature/v0.2.0`, in parallel. Work that is not merged into that branch has no checked box. Phase 8 starts when the server is merged. Baseline: commit `778e224`, `Waffle.Eval` 0.1.0 on NuGet.org.

## Contents

1. [End results and how they are proven](#end-results-and-how-they-are-proven)
2. [Decisions](#decisions)
3. [Scope](#scope)
4. [Architecture](#architecture)
5. [Library: hosting controls](#library-hosting-controls)
6. [Library: run configuration for every step](#library-run-configuration-for-every-step)
7. [Library: performance measurements](#library-performance-measurements)
8. [Library: workspaces and task packs](#library-workspaces-and-task-packs)
9. [Library: review quality](#library-review-quality)
10. [Telemetry](#telemetry)
11. [Server](#server)
12. [Runner](#runner)
13. [REST API](#rest-api)
14. [MCP API](#mcp-api)
15. [Dashboard](#dashboard)
16. [Docker and observability](#docker-and-observability)
17. [Postman and documentation](#postman-and-documentation)
18. [Security](#security)
19. [Testing](#testing)
20. [Phases](#phases)
21. [Armada adoption](#armada-adoption)
22. [Risks](#risks)
23. [Departures from the shared requirements](#departures-from-the-shared-requirements)
24. [Open decisions](#open-decisions)

## End results and how they are proven

| End result | Proof required before release |
|---|---|
| Waffle can be integrated into Armada with confidence | `src/Test.Consumer`, a project that references the packed `Waffle.Eval` package (never the project), hosts Waffle the way Armada would: its own HTTP handler, limiter, workspace, suites and telemetry sink. A trial branch of Armada builds against the same package and grades one battery task through it. |
| Waffle can be used standalone through a web dashboard | From a clean clone, `docker/start.sh` brings up the stack. A first-time user can add an endpoint, start a run and read its result without a terminal. |
| The dashboard exposes every recorded detail | A trace test starts one run containing every kind of record, then checks that each field in the telemetry catalog is reachable from the dashboard. A field that exists in the catalog but not in the UI fails the build. |
| Postman, REST and MCP are documented | `Waffle.postman_collection.json`, `REST_API.md` and `MCP_API.md` are in the project root. CI runs the collection against a real server and compares all three with the registered routes and tools. |

## Decisions

Joel settled these on 2026-12-25:

| Topic | Decision |
|---|---|
| Version | 0.2.0, still labeled alpha. This is the explicit approval that `VERSIONING.md` asks for; no other version is approved. |
| Access control | Tenants, users, credentials and sessions, with three fixed roles: system administrator, tenant administrator and viewer. |
| Databases | SQLite (default) and PostgreSQL. |
| Default sign-in | `admin@waffle` with password `password`, for both the dashboard and the API. No forced password change, at first login or later. |
| Harnesses and command-running packs | A remote runner modeled on `Armada.Harbor`. Runners also evaluate API endpoints. |

These follow from the request:

- The capabilities listed before the request are in scope: workspaces, repository task packs, performance measurements, review quality and host controls.
- Everything ported from Armada must make sense to someone who has never heard of Armada. [Generic by construction](#generic-by-construction) turns that into checks.
- The Postman collection is one file in the project root, although the shared requirements suggest `assets/postman/`.

## Scope

### Included

- Host controls: injectable HTTP transport, shared concurrency limits, run journal and resume.
- Run profiles that set trials, cases, timeouts, sampling, judging and limits for any step.
- Performance measurements, repository task packs and a `review` dimension.
- Telemetry at run, step, case, trial, turn, request, attempt, tool call, check and judge vote level.
- `Waffle.Server`, `waffle runner`, a React dashboard, Docker assets, Grafana dashboards, REST, MCP and Postman.

### Not included

- Mission dispatch, Harbors, docks, employees, budget policy, model profiles, alerts, captain routing and reviewer track records. They stay in Armada.
- Armada's ASCII, tool-calling and determinism probes. Waffle already covers them with `output`, `tools`, and repeated trials.
- Scheduled runs, a hosted multi-region service, server clustering and billing.
- Custom roles and per-permission rules.
- A desktop tray application for the runner. The runner takes Harbor's link design and runs as a command or background service. See [Open decisions](#open-decisions).

### Generic by construction

1. No Armada type, name, path or term appears in `src/`, `packs/`, `suites/` or `schemas/`. A `SourceGuards` test searches for them.
2. Host-specific meaning travels in string `labels`, which Waffle stores and returns without interpreting.
3. Each extension point needs two working implementations in this repository before release: the built-in one and the one in `Test.Consumer`.
4. Values that were constants in Armada (verdict words, prompt sizes, timeout multipliers) become settings with documented defaults.
5. Each new capability works from the library, the CLI and the server. None requires the server.

## Architecture

```
 Armada or any .NET host        waffle CLI / TUI          browser        MCP client
          |                          |                       |               |
          |                          |                  dashboard (nginx)    |
          |                          |                       |  REST, WS     |  /mcp
          v                          v                       v               v
   +--------------------------------------+        +---------------------------------+
   |  Waffle (Waffle.Eval package)        |<-------|  Waffle.Server                  |
   |  cases, subjects, graders, scoring,  |        |  API, storage, telemetry ingest,|
   |  packs, performance, telemetry       |        |  built-in executor (API only)   |
   +--------------------------------------+        +---------------------------------+
          ^                                                  ^
          |                                                  | outbound WebSocket
   +--------------------------------------+                  |
   |  Waffle.Runner (in `waffle runner`)  |------------------+
   |  API endpoints, harnesses, commands, |
   |  task packs, disk spool, journal     |
   +--------------------------------------+
```

The library does all evaluation. The server and runner schedule it, store what it produces and show it. There is one implementation of grading and scoring, so a run gives the same result from the CLI, Armada, the server or a runner.

### Projects

| Project | Role | Targets |
|---|---|---|
| `src/Waffle` | Library, extended. Its only package dependency stays PrettyId. | net8.0, net10.0, AOT |
| `src/Waffle.Cli` | Existing tool, plus `profile`, `pack`, `perf`, `trace`, `resume` and `runner` commands | net8.0, net10.0 |
| `src/Waffle.Runner` | Link client, job execution, spool and local policy. A library used by the CLI and server. | net8.0, net10.0 |
| `src/Waffle.Server.Core` | Models, database drivers, services, settings, telemetry storage | net10.0 |
| `src/Waffle.Server` | Watson host, route registrars, WebSockets, MCP, thin `Program.cs` | net10.0 |
| `dashboard/` | React 19 and Vite console | |
| `src/Test.Shared.Server` | Touchstone suites for server, runner and MCP | net10.0 |
| `src/Test.Consumer` | Package consumer proof | net8.0, net10.0 |

New top-level folders: `packs/`, `profiles/`, `dashboard/`, `docker/`, `assets/grafana/`.

The CLI is published with native AOT, so the runner and its protocol must be AOT compatible. All link messages use source-generated JSON.

### Family packages

| Package | Use | Version at planning time |
|---|---|---|
| Watson | HTTP and WebSocket host | Siblings use 7.2 to 7.3; 8.1.2 is the latest |
| Voltaic | MCP | 2.7.0 |
| Radiant | Telemetry collection | 0.1.4 |
| SyslogLogging | Logging | 2.4.3 |
| PrettyId | Prefixed ids | 2.0.3 |

Phase 0 checks Watson 8 for the routing, OpenAPI, WebSocket and telemetry features that `BACKEND_ARCHITECTURE.md` relies on. If any is missing, the server starts on the newest 7.3 release. Versions are then pinned.

## Library: hosting controls

### HTTP transport

API subjects now share a private static `HttpClient`, so a host cannot supply a proxy, certificates, test handler or its own pooling.

- Add `IHttpTransport` to `ApiSubjectOptions`, `SubjectSpec`, judge construction and `ModelDiscovery`. It returns the `HttpMessageHandler` for an endpoint and says who owns it.
- The default transport keeps the current shared handler and pooling.
- Waffle never disposes a handler that the host owns.
- `OpenAiCompatibleSubject`'s separate probe client uses the same transport.

### Shared limits

`EvaluationRequest.Concurrency` limits a single run. A host running several evaluations against one GPU needs a limit across them.

```csharp
public interface IConcurrencyLimiter
{
    Task<IConcurrencyLease> AcquireAsync(ConcurrencyRequest request, CancellationToken token);
}
```

`ConcurrencyRequest` carries the host key, the purpose (`Subject`, `Judge`, `Performance`, `Workspace`), the run id and labels. The built-in `HostConcurrencyLimiter` applies an overall limit and a per-host limit, both adjustable while running, and grants waiting requests in arrival order. It skips a waiter whose host is full, so one busy host does not hold up the others.

A lease covers one attempt and is released before a retry delay. Performance probes can request an exclusive lease for their host, because other traffic would distort the timing.

### Journal and resume

- `IRunJournal` receives the resolved plan, then each completed trial. `FileRunJournal` is the default for the CLI and runner; the server keeps its own.
- `WaffleEvaluator.ResumeAsync` loads the journal, checks it, skips completed trials and runs the rest.
- Resume requires the same configuration hash, seed, suite hashes and Waffle version. A mismatch is an error that names the difference.
- An interrupted trial runs again from the start. Its partial telemetry is kept and marked `abandoned`, and its tokens count toward usage.
- Budgets include the usage from before the interruption.
- A resumed run with the stub model must produce the same scores as an uninterrupted run. This is a test at several interruption points.

### Compatibility

Changes to public types are additive. The package build turns on .NET package validation against 0.1.0, so an accidental break fails the build. An intended break needs an entry in the changelog.

Report schema 1.1 adds optional fields, and 0.2.0 reads 1.0 reports. A run that uses no new settings must produce the same configuration hash as 0.1.0: new values enter the hash only when they differ from their defaults. Fixed 0.1.0 reports in the test data check both.

## Library: run configuration for every step

Today `EvaluationRequest` has one value per setting for the whole run. A `RunProfile` adds overrides at each level.

### Steps and scopes

| Step | Scopes that can be configured |
|---|---|
| Behavior evaluation | dimension, sub-dimension, template |
| Judging | grader, dimension, sub-dimension, template |
| Performance | probe, workload |
| Task packs | pack, task, grader |
| Scoring | run |

The narrowest matching scope wins: template, sub-dimension, dimension, step, run, then the built-in default. Each setting is resolved separately. Explicit values on the command line or in an API request replace the profile's run-level values and leave narrower overrides in place.

### Settings

| Group | Settings | Applies to |
|---|---|---|
| Iterations | `trials`, `warmupIterations`, `repetitions` | `trials` for behavior and packs; the others for performance |
| Cases | `variants`, `minCases`, `minCasesPerSubDimension`, `maxVariantsPerTemplate`, `enabled` | behavior |
| Time | `attemptTimeoutSeconds`, `firstOutputTimeoutSeconds`, `idleTimeoutSeconds`, `trialTimeoutSeconds`, `stepTimeoutSeconds`, `runTimeoutSeconds`, `onTrialTimeout` | all, where the scope exists |
| Sampling | `temperature`, `topP`, `maxTokens`, `reasoningEffort`, `seed` | behavior, judging, performance |
| Tools | `toolMode`, `maxToolIterations` | behavior |
| Context | `maxContextTokens` | behavior, performance |
| Reliability | `maxRetries`, `retryBaseDelayMs`, `maxErrorRate`, `stopAfterIdenticalErrors` | behavior, judging, performance |
| Throughput | `concurrency`, `requestsPerMinute`, `pauseBetweenTrialsMs` | all |
| Limits | `limits.maxTokens`, `limits.maxCostUsd`, `limits.maxRequests` | run and step |
| Judging | `judge`, `votes`, `votePolicy`, `maxTokens` | judging |
| Capture | `telemetryLevel`, `captureContent`, `streaming` | all |
| Scoring | the existing `ScoringSettings` | run |

`onTrialTimeout` is `error` by default, which records an errored trial: it scores 0, stays in the denominator and counts toward the error rate, as in 0.1.0. Task packs default to `fail`, because running out of time is part of the task.

Example:

```json
{
  "schemaVersion": "1.0",
  "name": "agent-nightly",
  "defaults": { "trials": 3, "concurrency": 4, "runTimeoutSeconds": 7200 },
  "steps": {
    "behavior": {
      "dimensions": {
        "safety": { "trials": 10, "minCases": 120 },
        "context": { "concurrency": 1, "attemptTimeoutSeconds": 900 }
      },
      "templates": { "output.drift.long": { "trials": 5, "maxTokens": 4096 } }
    },
    "judging": { "votes": 3, "votePolicy": "majority" },
    "performance": { "warmupIterations": 2, "repetitions": 20 },
    "packs": { "tasks": { "python/fix-bug": { "trials": 5, "trialTimeoutSeconds": 1800 } } }
  }
}
```

`maxTokens` caps one response. `limits.maxTokens` caps the total for a run or step.

### Rules

- `RunProfileResolver` returns each effective value with its origin, such as `trials = 10 (dimension safety)`. `PlanAsync`, `waffle run --dry-run`, the server and the dashboard show the same result.
- An unknown scope, a setting that a step does not support or an out-of-range value is an error before any request is sent. The message includes the JSON path.
- Trials are averaged within a case before cases are combined, so more trials on one template do not give it more weight.
- A step stopped by a time or token limit is incomplete. The report never presents it as a full result.
- Comparisons list settings that differ. A difference in sampling, tools or judging adds a warning that scores may not be comparable.
- The report stores the profile and the resolved values.
- `profiles/` ships `quick`, `standard`, `thorough`, `performance` and `packs`. The existing depth options keep their meaning.

Judge votes above one produce an odd number of independent verdicts. The report stores each vote and the agreement rate. The existing single-verdict behavior remains the default.

## Library: performance measurements

`PerformanceEvaluator` runs by itself or as a step of an evaluation. Results go in a separate `performance` section and never affect a behavior score.

| Probe | Measures |
|---|---|
| `latency` | Time to response headers, first byte, first output and last output |
| `throughput` | Output tokens per second after first output, and end to end |
| `input-scaling` | The same values at each input size |
| `concurrency` | Latency, throughput and errors at each concurrency level |
| `context-window` | The context limit reported by the endpoint, compared with the configured one |

Defaults are inputs of about 4,000 and 32,000 tokens, 256 output tokens, one warm-up iteration and five measured repetitions. Each is a list or number in the profile.

Measurement rules:

- Time comes from a monotonic clock. Warm-up samples are stored, marked and left out of the statistics.
- Every prompt begins with a different seeded prefix, so a prompt cache cannot make later samples look faster. A separate `cached` workload measures cache benefits on purpose.
- The report shows count, minimum, median, mean, maximum and standard deviation. It shows p95 only from 20 samples and p99 only from 100.
- Token counts are marked `reported` or `estimated`. A rate from estimated tokens keeps that mark.
- A non-streaming endpoint has no first-output time. The field is empty with a reason.
- Failed requests stay in the failure count and out of the latency statistics.

Timeout suggestions use Armada's formula as a starting point. With `first` as the slowest first-output time and `rate` as the lowest output rate:

| Suggestion | Formula in seconds |
|---|---|
| Request | `clamp(ceil((2 * first) + 1.5 * (4000 / rate)), 60, 7200)`; when the rate is unknown, 600 replaces `4000 / rate` |
| Inactivity | `clamp(max(2 * first, 30), 30, 3600)` |
| Stall | `clamp(max(2 * inactivity, 120), 120, 7200)` |

These match `ModelProbeScorer.ScoreSpeed` in Armada, and phase 2 adds shared test vectors to keep them equal. The multipliers and bounds are settings, and the result includes the inputs that produced it.

## Library: workspaces and task packs

### Workspace

Armada's `IBatteryWorkspace` reads and writes text and runs commands. Waffle needs bytes for exact file comparisons and snapshots for telemetry.

```csharp
public interface IWorkspace : IAsyncDisposable
{
    string Id { get; }
    string HostLabel { get; }
    string? LocalPath { get; }
    Task<WorkspaceCommandResult> RunAsync(WorkspaceCommand command, CancellationToken token);
    Task<byte[]?> ReadAsync(string relativePath, CancellationToken token);
    Task WriteAsync(string relativePath, byte[] content, CancellationToken token);
    Task DeleteAsync(string relativePath, CancellationToken token);
    Task<WorkspaceSnapshot> SnapshotAsync(CancellationToken token);
}
```

- `IWorkspaceProvider` creates a workspace for a trial. `LocalWorkspaceProvider` uses the current sandbox code.
- `EpisodeRequest` gains `Workspace`. `SandboxDirectory` stays and is filled when `LocalPath` exists, so existing subjects keep working.
- Paths are relative. Absolute paths, parent traversal and links that leave the workspace are rejected.
- A command is an executable and an argument list. Waffle never builds a shell string.
- Commands have a timeout and an output limit. Cancelling one stops its whole process tree.

A local workspace limits where Waffle writes. It does not contain a hostile process, and the documentation says so.

### Pack format

A pack is a folder with `waffle-pack.json`, a fixture and tasks. `schemas/waffle-pack-1.0.schema.json` defines it.

| Armada field | Waffle field |
|---|---|
| `fixture`, `toolchain`, `tasks`, `setup`, `attachments`, `difficulty` | the same |
| `employee` | `labels.role`, plus an optional `system` prompt |
| `stageChecks` | `checks.build` and `checks.test` |
| `timeoutMinutes` | `timeoutSeconds` |
| `expectedVerdicts` with four fixed words | any words, declared by the pack |
| rubric `schema: "armada-plan"` | `outputSchema`, any JSON Schema subset Waffle supports |
| no equivalent | `reference`, a solution overlay used for validation |

`waffle pack convert <folder>` converts an Armada-style pack. It lists every field it could not map.

### Graders

| Grader | Passes when | Score |
|---|---|---|
| `command` | Every command exits with the expected code in time, with an optional hidden overlay | commands passed |
| `mutation` | The tests pass on the original and fail on every mutant | mutants killed |
| `byteComparison` | File bytes match exactly; the evidence names a lost byte order mark or changed line endings | files matched |
| `seededSet` | Expected findings are present within the false-positive limit | see [review quality](#library-review-quality) |
| `rubric` | The judge accepts the output | existing rubric score |

Graders restore any file they change, including after a failure or cancellation. A mutant whose `find` text no longer exists counts as survived and says why.

### Outcomes

`passed`, `failed`, `couldNotRun` and `notGraded`. A missing tool or broken fixture gives `couldNotRun`, which is counted and shown but kept out of the pass rate. Without a judge, a rubric task is `notGraded`.

Pack results have their own report section with a pass rate and interval per pack. They do not enter the behavior score.

### Grading work done elsewhere

Armada dispatches missions through its own pipeline and needs only the grading. Three calls support that:

```csharp
Task<PackValidationResult> ValidatePackAsync(TaskPack pack, IWorkspaceProvider workspaces, CancellationToken token);
Task<PreparedTask> PrepareTaskAsync(TaskPack pack, string taskId, IWorkspace workspace, CancellationToken token);
Task<TaskResult> GradeTaskAsync(TaskPack pack, string taskId, IWorkspace workspace, string finalOutput, CancellationToken token);
```

`EvaluatePacksAsync` combines them with an `IEpisodeSubject` for a complete run.

### Consent

Packs run code. `AllowCommands` is false by default. The CLI needs `--allow-commands` and shows the pack's commands and content hash first. Runners apply their own policy (see [Runner](#runner)). The server process never runs pack commands.

### Included packs

Port the C#, Go, Java, JavaScript, PHP, Python, Ruby and Rust packs to `packs/`. They ship with the CLI, server image and repository, outside the library package. Each task must prove two things in CI where its toolchain exists: the untouched fixture fails and the reference passes. `.gitattributes` marks `packs/**` as binary-safe so line-ending tasks survive checkout.

## Library: review quality

A new `review` dimension measures whether a model finds real defects without inventing others. The existing `code` dimension covers debugging, reading and writing, so there is no overlap.

| Sub-dimension | Measures |
|---|---|
| `review.detection` | Seeded defects found |
| `review.precision` | Clean changes left alone, and false findings in changes that have defects |
| `review.verdict` | The final verdict matches the evidence |
| `review.location` | Findings name the right file and line range |

Cases come from two sources: generated diffs with a seeded defect type and position, and ports of the eight defective and eight clean changes in Armada's review pack. Prompts ask for findings in a stated JSON shape. A second set of templates accepts prose, because many reviewers write prose.

`seededSet` gains structured findings, locations, configurable verdicts and one-to-one matching, so one vague finding cannot claim several defects. Reports give recall, precision and false positives per change, along with every match decision.

Each template has a reference, known-flaw hints and baseline entries. Two new flawed models are needed: `RubberStamp`, which approves everything, and `NitPicker`, which reports defects in clean code. The dimension joins `all` and `agent`. The `quick` group does not change.

Adding `review` to `all` changes the overall score of an `all` run. The changelog states this, and comparisons with 0.1.0 use shared dimensions only.

## Telemetry

Every step emits structured records. The same records feed the CLI, a host's own sink, the server, OpenTelemetry and the dashboard.

### Record tree

```
run
  phase (load, plan, generate, evaluate, judge, performance, packs, score)
  case
    trial
      session
        turn
          request
            attempt
          toolCall
        workspaceCommand, fileChange
      check
        judgeVote -> request -> attempt
  performanceSample
  event (retry, limit, pause, warning, error, link lost, resumed)
```

Each record has an id, parent id, run id, sequence number, start time in UTC, monotonic start offset, duration, status and schema version. Ids are stable within a run, so a trace link remains valid.

### Catalog

`TelemetryCatalog` defines each field with its name, type, unit, record kind, description, source and sensitivity. The schema, `docs/TELEMETRY.md`, dashboard labels and coverage tests are generated from it.

| Record | Fields |
|---|---|
| Run | configuration hash, profile, resolved settings and origins, seed, suites and hashes, packs and hashes, Waffle version and commit, runtime, OS, CPU, memory, GPU when available, container flag, time zone offset, executor, command line, labels, totals, peak concurrency |
| Phase | queued time, active time, item counts, limits reached |
| Case | template, dimension, sub-dimension, kind, variant, paraphrase, parameters, requirements, applicability reason, prompt size, generator time, prompt hash, reference hash |
| Trial | queue, setup, model, tool, workspace, grading and cleanup time; attempts; score; outcome; stop reason; context growth |
| Turn | index, input and output size, model time, tool time, tool steps, whether the iteration limit was reached |
| Request | purpose, provider, requested and served model, endpoint host, sampling sent, tool definitions count and size, message count, estimated input tokens, streaming mode, request body |
| Attempt | number, limiter wait, rate-limit wait, connection reuse, DNS, connect and TLS time, time to headers, first byte, first reasoning, first text and first tool call, last output, total time, output gaps (median, p95, maximum), chunk count, bytes each way, HTTP version, status, allowed response headers, provider request id, rate-limit headers, error class, retry decision and delay, finish reason, response body |
| Usage | input, output, cached input, cache write, reasoning and total tokens; reported or estimated; price used; cost |
| Tool call | name, arguments, argument parse time, validity, result, result size, error flag, exit code, duration, repeated-call count |
| Workspace command | executable, arguments, working directory, environment variable names, exit code, duration, CPU time, peak memory, timeout flag, stdout and stderr with timing, truncation |
| File change | path, operation, size and hash before and after, line counts, diff, byte order mark, line endings |
| Harness | adapter, version, session id, event stream, reported turns, tool calls, usage and cost, process start time, time to first event |
| Check | grader, definition, expected value, observed value, evidence, matched text positions, duration, status, group, required flag |
| Judge vote | rubric, prompt, raw reply, parsed verdict, evidence, attempts, parse failures, agreement |
| Performance sample | probe, workload, target and actual input size, concurrency, warm-up flag, all attempt fields |
| Scoring | inputs, weight, interval method and bounds, confidence label and each rule behind it, excluded cases with reasons |

DNS, connect and TLS timing are available when Waffle owns the connection handler. With a host-supplied handler they may be absent.

### Missing values

A provider or harness may not supply a value. Each field therefore records where its value came from: `measured`, `reported`, `estimated` or `derived`. A missing value has a reason, for example `endpoint did not stream`, `not reported by provider` or `capture disabled`. The dashboard shows the reason instead of zero.

Waffle cannot see time spent waiting inside a provider. The interface labels the interval "time to first output" and makes no claim about its parts.

### Streaming

First-output times need a streamed response. `streaming` is `auto`, `on` or `off`:

- The library default stays `off`, matching 0.1.0 requests. The server and performance step default to `auto`.
- `auto` streams when the subject supports it. It repeats without streaming only if the endpoint rejects the option before sending output.
- Streamed content, tool calls and usage are assembled into the same `SubjectResponse` that non-streaming requests return. Golden tests compare both paths for each provider.
- The report records the mode, and comparisons warn when it differs.

Provider event formats and usage fields will be checked against current provider documentation during phase 3.

### Capture levels

| Level | Contents | Default for |
|---|---|---|
| `summary` | Totals, status and scores | none |
| `standard` | All timing, usage, status and checks; content follows the current transcript setting | library, CLI |
| `full` | Everything, including request and response bodies, stream timing, output and file changes | server |

`captureContent` can be turned off separately. Sizes, hashes and timing remain.

### Delivery

- `ITelemetrySink` receives batches from a bounded channel. Request code does not wait for storage while a response is being timed.
- If a sink falls behind, records go to a disk spool. If the spool reaches its limit, Waffle drops content first and records second. The run is then marked `telemetryComplete: false` with counts of what was lost.
- A sink failure never changes a score or stops a run. It adds a warning.
- The CLI writes `<report>.trace.jsonl.gz` when tracing is enabled. `waffle trace` summarizes, filters and exports it. The server imports a report with or without its trace.
- Telemetry never feeds generation, grading or scoring. `SourceGuards` prevents those namespaces from referencing it.

### OpenTelemetry

The library exposes an `ActivitySource` and a `Meter`, both named `Waffle`, using only the .NET base libraries. A host chooses whether to collect them.

- One root span per run, with child spans for phases, trials, requests, tools, commands and judging.
- Histograms include `waffle_request_duration_seconds`, `waffle_first_output_seconds`, `waffle_output_tokens_per_second`, `waffle_trial_stage_duration_seconds` (with a `queued` stage) and `waffle_grader_duration_seconds`.
- Counters cover runs, trials, attempts, retries, tokens, cost, checks and dropped records. Gauges cover active runs, queue depth, connected runners and spool size.
- Labels are limited to dimension, provider, stage, outcome and similar fixed sets. Run, case, tenant and user ids never become metric labels. Model names stay on spans and in the database.

### Volume

A thorough run has 2,732 cases. With three trials, that is 8,196 trials, each with one or more requests. At an assumed 10 to 50 KB of compressed content per trial, a run needs about 80 to 410 MB. Phase 3 measures real values and sets the retention defaults from them.

## Server

`Waffle.Server` is a single Watson process that serves REST, WebSocket, MCP, OpenAPI and metrics on one port. It follows the instance host, thin `Program.cs`, route registrar and typed request context patterns from `BACKEND_ARCHITECTURE.md`, with Hugo as the closest reference.

### Services

| Service | Responsibility |
|---|---|
| `RunService` | Validate, plan, queue, start, pause, cancel, resume and delete runs |
| `ExecutorRouter` | Choose the built-in executor or a runner |
| `TelemetryIngestService` | Receive ordered batches, remove duplicates, store rows and payloads |
| `ReportService` | Store reports, compare, replay judging, import and export |
| `CatalogService` | Suites, packs, profiles and validation |
| `SubjectService` | Endpoints, judges, model discovery and connection tests |
| `RunnerService` | Enrollment, link state, capabilities and leases |
| `IdentityService` | Tenants, users, credentials, sessions and role checks |
| `RetentionService` | Delete expired content, telemetry, request history and exports |
| `EventHub` | Live updates over WebSocket |
| `SettingsService`, `RequestHistoryService`, `AuditService` | The shared operational requirements |

### Run states

`queued`, `waitingForRunner`, `running`, `pausing`, `paused`, `cancelling`, then `completed`, `incomplete`, `failed` or `cancelled`. Pausing finishes active trials and starts no new ones. A server restart resumes built-in runs from the journal and waits for runners to reconnect.

### Storage

SQLite is the default and PostgreSQL is the option for larger installations. SQL is handwritten for each provider, migrations are tracked and repeatable, and SQLite writes are serialized.

| Area | Tables |
|---|---|
| Identity | `tenants`, `users`, `credentials`, `sessions`, `audit_events` |
| Setup | `secrets`, `subjects`, `judges`, `profiles`, `suites`, `suite_files`, `packs`, `pack_files`, `runners`, `runner_events` |
| Runs | `runs`, `run_settings`, `run_phases`, `run_events`, `run_journal`, `run_labels` |
| Results | `run_dimensions`, `run_subdimensions`, `run_cases`, `trials`, `checks`, `judge_votes`, `task_results`, `performance_samples`, `performance_summaries` |
| Telemetry | `trial_sessions`, `turns`, `model_requests`, `request_attempts`, `tool_calls`, `workspace_commands`, `file_changes`, `harness_events` |
| Content | `payloads`, `payload_references` |
| Operations | `baselines`, `comparisons`, `jobs`, `request_history`, `schema_migrations` |

Tenant-owned tables have `tenant_id`, and every query on them filters by it. Common filter and sort fields are real, indexed columns. Provider-specific leftovers go in a column named `raw_..._json`.

Large content is compressed with gzip and stored on disk under its SHA-256 hash, separately for each tenant. The database holds the hash, size, type, sensitivity and references. Backup instructions cover the database and content folder together.

Batches carry a run id, executor epoch and sequence number. Repeating a batch has no effect, so a runner can resend after a lost connection.

### Settings

`waffle.json` holds settings, with `WAFFLE_*` environment overrides. The settings API masks secrets and marks each value as live or restart-required. Initial defaults:

| Setting | Default |
|---|---|
| Active runs, overall and per tenant | 4 and 2 |
| Model requests, overall and per endpoint host | 16 and 4 |
| Maximum telemetry level | `full` |
| Full content retention | 30 days |
| Telemetry rows retention | 365 days (`retention.telemetryDays`) |
| Scores and reports retention | kept until deleted |
| Request history retention | 30 days |
| Content storage limit | 20 GB, with a warning at 80% |

Deleting expired content leaves the score, hashes and a note that the content expired. Runs can be pinned to prevent expiry. At the storage limit, new runs capture at `standard` and say so.

## Runner

`waffle runner` connects a computer to the server. It follows Harbor's link: the runner dials out over WebSocket, so it works behind NAT and from a laptop.

### What each executor can run

| Work | Built-in server executor | Runner |
|---|---|---|
| API endpoints | yes | yes |
| Performance measurements | yes | yes |
| Agent harnesses | no | yes |
| Command subjects | no | yes, when allowed |
| Task packs | no | yes, when allowed |

Running API endpoints on a runner matters for a model on the runner's own network, a key that must stay on that computer and latency measured from a particular place.

A run chooses `automatic`, `server`, a named runner or runner labels. Automatic uses the server for API endpoints and a capable runner for other work. An endpoint can be marked runner-only. The form warns when an address such as `localhost` would point to the server's container instead of the user's computer.

One executor owns a complete run, including judging. Splitting a run among runners is outside this version.

### Commands

```
waffle runner enroll --server https://waffle.example.com --token <one-time-token>
waffle runner run [--labels gpu,office] [--max-runs 2]
waffle runner status
waffle runner allow harness claude-code
waffle runner allow pack ./packs/python
waffle runner install-service | uninstall-service
```

Enrollment exchanges a one-time token for a credential tied to that runner. It is stored in an owner-only file.

### Protocol

`docs/RUNNER_PROTOCOL.md` will define protocol 1.0. Messages are JSON with a `type`, an optional `correlationId` and W3C `traceParent`.

| Direction | Messages |
|---|---|
| Server to runner | `handshakeAck`, `runOffer`, `runPause`, `runResume`, `runCancel`, `subjectTest`, `modelList`, `packValidate`, `telemetryAck`, `heartbeatAck`, `credentialRevoked` |
| Runner to server | `handshake`, `runAccepted`, `runRefused`, `telemetryBatch`, `runState`, `runCompleted`, `subjectTestResult`, `modelListResult`, `packValidateResult`, `heartbeat`, `error` |

These rules come from Harbor:

- The first message is a handshake, due within 15 seconds. It contains the runner id, protocol version, platform, capabilities, capacity and labels.
- Major protocol versions must match. New features use capability flags.
- The server checks the credential again every 30 seconds and closes a revoked link.
- A dropped link retries after 3 seconds. Refusals wait 10 seconds and double up to 5 minutes.
- Heartbeats report active runs, round-trip time and reconnects.
- Results carry rising sequence numbers and stay on the runner until acknowledged.

Two details differ from Harbor. Harbor keeps unsent output in memory, up to 20,000 messages or 32 MB. Full telemetry can exceed that, so the runner uses a disk spool with a size limit. Also, each accepted run has a lease epoch, and the server rejects results from an older epoch.

### Lost connections

The runner continues its current run while disconnected and sends the spool after reconnecting. After 60 minutes, the server marks the run `waitingForRunner`; it does not give it to another runner automatically, because that could repeat paid work. The exception is a run that the server gave to a runner of its own choice and that was never offered to it: that run moves at once. A user can move or cancel it. If the runner process stops, it resumes from its journal at the next start and first cleans up child processes it had recorded.

### Local policy

The computer's owner decides what the server may request. `runner.json` starts with API endpoints allowed and everything else denied.

- Harnesses are allowed by name.
- Command subjects are defined locally and offered to the server by name. The server cannot send a command line.
- Packs are allowed by content hash. A changed pack needs approval again.
- Local limits on concurrency, time and telemetry level apply even when the server asks for more.
- Endpoint keys may be references such as `env:OPENAI_API_KEY`, resolved only on the runner. The key never crosses the link.
- A refusal gives the reason and the command that would allow the work.

## REST API

Routes start with `/api/v1`. Lists support GET with query parameters and POST `/enumerate`, return `EnumerationResult<T>` and accept 1 to 1,000 records per page with 100 as the default. Child records such as cases, trials and attempts are always separate paged lists.

| Area | Routes |
|---|---|
| System | `GET /health`, `/ready`, `/metrics`, `/openapi.json`; `GET /api/v1/server/info`, `GET` and `PUT /api/v1/settings`, `POST /api/v1/server/restart` |
| Sessions | `POST /api/v1/auth/login`, `/logout`, `GET /api/v1/auth/me`, `POST /api/v1/auth/password` |
| Identity | CRUD for `/tenants`, `/users`, `/credentials`; read `/audit-events` |
| Subjects | CRUD for `/subjects`, `/judges`, `/secrets`; `POST /subjects/{id}/test`, `GET /subjects/{id}/models` |
| Catalog | `/dimensions`, `/templates`, `/graders`, `/telemetry/catalog`; CRUD, upload and validate for `/suites`, `/packs`, `/profiles`; `POST /profiles/resolve`, `POST /templates/{id}/preview` |
| Runs | `POST /runs/plan`, `POST /runs`, `GET`, `PATCH` and `DELETE /runs/{id}`, `POST /runs/{id}/pause`, `/resume`, `/cancel`, `/clone`, `/replay`, `/pin` |
| Results | `/runs/{id}/report`, `/settings`, `/phases`, `/events`, `/dimensions`, `/cases`, `/trials`, `/checks`, `/performance`, `/tasks`, `/usage` |
| Trace | `/runs/{id}/requests`, `/attempts`, `/tool-calls`, `/commands`, `/file-changes`, `/judge-votes`; `/trials/{id}`, `/trials/{id}/timeline`; `/payloads/{id}` |
| Analysis | CRUD for `/comparisons` and `/baselines`; `/analytics/scores`, `/latency`, `/usage`, `/errors` |
| Transfer | `POST /imports`, `POST /exports`, `GET /jobs/{id}`, `GET /exports/{id}/content` |
| Runners | `/runners`, `/runners/{id}`, `/runners/{id}/events`, `POST /runner-enrollments`, `POST /runners/{id}/revoke` |
| History | `/request-history`, `/request-history/summary`, `/request-history/{id}` |

WebSocket routes are `/api/v1/events` for the dashboard and `/api/v1/runners/connect` for runners.

Other contracts:

- `POST /runs` accepts an idempotency key, so a repeated request does not start another paid run.
- `/runs/plan` returns the resolved settings with origins, case counts, estimated requests, tokens and cost, warnings and eligible executors.
- Large exports are background jobs.
- Errors use one shape with a stable code, parameters, an English message, field errors and trace id.
- Payload reads are recorded in the audit log because they may contain private content.

Every route has a typed request and response in OpenAPI and a section in `REST_API.md`.

## MCP API

The server exposes `/mcp` on the same port through Voltaic, using Streamable HTTP. It uses the REST credentials, services and role checks.

| Group | Tools |
|---|---|
| Identity and status | `waffle_whoami`, `waffle_get_server_info` |
| Records | `waffle_get_record`, `waffle_delete_record` |
| Catalog | `waffle_enumerate_dimensions`, `waffle_enumerate_templates`, `waffle_enumerate_suites`, `waffle_enumerate_packs`, `waffle_enumerate_profiles`, `waffle_get_profile`, `waffle_resolve_profile`, `waffle_get_test`, `waffle_check_test`, `waffle_explain_patterns`, `waffle_copy_test`, `waffle_create_test`, `waffle_update_test`, `waffle_delete_test`, `waffle_get_suite_file`, `waffle_enumerate_suite_files`, `waffle_create_suite`, `waffle_update_suite`, `waffle_validate_suite`, `waffle_validate_pack`, `waffle_enumerate_pack_files`, `waffle_create_profile`, `waffle_update_profile`, `waffle_validate_profile`, `waffle_preview_template`, `waffle_enumerate_graders`, `waffle_enumerate_telemetry_fields`, `waffle_get_test_changes_summary`, `waffle_restore_all_tests`, `waffle_enumerate_test_cases`, `waffle_get_test_case`, `waffle_add_test_cases`, `waffle_update_test_case`, `waffle_act_on_test_cases`, `waffle_change_test`, `waffle_act_on_tests`, `waffle_enumerate_test_changes`, `waffle_get_pack`, `waffle_get_pack_task`, `waffle_get_pack_file`, `waffle_check_pack`, `waffle_copy_pack`, `waffle_create_pack`, `waffle_update_pack`, `waffle_create_pack_task`, `waffle_copy_pack_task`, `waffle_update_pack_task`, `waffle_delete_pack_task` |
| Subjects, judges and runners | `waffle_enumerate_subjects`, `waffle_get_subject`, `waffle_test_subject`, `waffle_enumerate_judges`, `waffle_enumerate_runners`, `waffle_create_subject`, `waffle_update_subject`, `waffle_list_models`, `waffle_create_judge`, `waffle_update_judge`, `waffle_enumerate_runner_events`, `waffle_enumerate_runner_enrollments`, `waffle_enroll_runner`, `waffle_revoke_runner` |
| Runs | `waffle_plan_run`, `waffle_start_run`, `waffle_get_run`, `waffle_get_run_request`, `waffle_enumerate_runs`, `waffle_pause_run`, `waffle_resume_run`, `waffle_cancel_run`, `waffle_update_run`, `waffle_clone_run`, `waffle_replay_run`, `waffle_pin_run`, `waffle_get_run_report`, `waffle_get_run_usage`, `waffle_enumerate_run_records`, `waffle_get_trial_timeline` |
| Results | `waffle_get_run_summary`, `waffle_enumerate_dimension_results`, `waffle_enumerate_cases`, `waffle_get_case`, `waffle_enumerate_trials`, `waffle_get_trial`, `waffle_get_performance`, `waffle_enumerate_task_results` |
| Trace | `waffle_enumerate_requests`, `waffle_get_request`, `waffle_enumerate_tool_calls`, `waffle_enumerate_commands`, `waffle_enumerate_errors`, `waffle_get_payload` |
| Analysis | `waffle_compare_runs`, `waffle_get_comparison`, `waffle_get_leaderboard`, `waffle_get_model_profiles`, `waffle_get_test_quality`, `waffle_enumerate_test_sets`, `waffle_explain_score`, `waffle_enumerate_baselines`, `waffle_create_baseline`, `waffle_update_baseline`, `waffle_enumerate_comparisons`, `waffle_update_comparison`, `waffle_get_analytics` |
| Import, export and jobs | `waffle_import_report`, `waffle_export_runs`, `waffle_get_export`, `waffle_enumerate_jobs`, `waffle_cancel_job`, `waffle_retry_job` |
| Administration | `waffle_enumerate_users`, `waffle_create_user`, `waffle_update_user`, `waffle_enumerate_credentials`, `waffle_create_credential`, `waffle_update_credential`, `waffle_enumerate_secrets`, `waffle_create_secret`, `waffle_update_secret`, `waffle_enumerate_tenants`, `waffle_create_tenant`, `waffle_update_tenant`, `waffle_enumerate_settings`, `waffle_update_settings`, `waffle_restart_server`, `waffle_enumerate_audit_events`, `waffle_enumerate_api_requests`, `waffle_get_api_request_summary`, `waffle_delete_api_requests` |

- List tools return small records and page counts. The matching get tool returns one full record.
- `waffle_start_run` returns immediately with a run id. It accepts the idempotency key and requires a token or cost limit unless the profile has one.
- `waffle_get_payload` returns a bounded range and marks the content as untrusted, because model output can contain instructions aimed at the reading agent.
- Everything that REST manages has a tool with the same role. Exceptions: signing in and out, changing your own password, zip files (the tools take the files themselves), and the routes for supervisors and metrics. A test maps every REST route to its tool or to the reason why it has none.
- Deleting, revoking, restoring all tests and restarting need `confirm`. Without the right one nothing changes, and the error says what would be lost.
- Keys, passwords and secret settings can be written and never read.
- Resources expose the telemetry catalog, dimension documentation and report schema.

`MCP_API.md` will document every tool with its schema, role, example, errors and paging. It will also have connection examples for common clients.

## Dashboard

A React 19 and Vite application in TypeScript, served by nginx. It uses one `fetch` client, handwritten SVG charts and no component or chart library, as `FRONTEND_ARCHITECTURE.md` specifies.

References: Hugo for the shell, request history and API explorer; Tempo for tables; Pneuma for grouped navigation; Armada for its evaluation and battery pages.

### Routes

| Group | Route | What the user does there |
|---|---|---|
| Evaluate | `/home` | See active runs, recent results, failures, usage and service health |
| | `/runs` | Filter, compare, clone and manage runs |
| | `/runs/new` | Choose a subject, content, profile, executor and limits; review the plan; start |
| | `/runs/:id/...` | Follow and inspect one run |
| | `/runs/:id/trials/:trialId` | Inspect one trial completely |
| | `/compare`, `/baselines` | Compare runs and check regressions |
| Configure | `/subjects`, `/judges` | Add, test and edit models, harnesses and judges |
| | `/profiles` | Edit settings by step and scope, with resolved values beside them |
| | `/suites`, `/packs` | Browse, validate, upload and preview |
| | `/runners` | Enroll runners and see capabilities, link health and work |
| Analyze | `/analytics/quality`, `/performance`, `/usage`, `/errors` | Study trends across runs |
| | `/telemetry` | Search requests, tool calls, commands and checks across runs |
| System | `/request-history`, `/api-explorer`, `/mcp-explorer` | Investigate and call the server |
| | `/settings`, `/server` | Change settings; see version and connected tools |
| Administer | `/tenants`, `/users`, `/credentials`, `/audit` | Manage access |

### Run page

| Tab | Contents |
|---|---|
| Overview | Score, interval and confidence, dimensions, strengths, weaknesses, warnings, completion |
| Live | Progress by step, active trials, queue, current rate, tokens, cost, retries and events |
| Cases | Every case with parameters, trials, checks and stability |
| Timeline | A zoomable waterfall of phases, trials, requests, tools and commands |
| Requests | Every request and attempt with timing, tokens, status and bodies |
| Tools and commands | Arguments, results, exit codes, output and repeated calls |
| Performance | Samples, distributions, scaling charts and timeout suggestions |
| Tasks | Pack results, diffs, commands and mutants |
| Judge | Votes, prompts, replies, agreement and parse failures |
| Usage | Tokens, cache, reasoning and cost by dimension, template and purpose |
| Configuration | Every resolved value with its origin and the configuration hash |
| Environment | Executor, machine, versions, suite and pack hashes |
| Raw | Report and trace records with download |

### Trial page

The trial page shows the conversation beside a timeline. Selecting a message, bar or check moves the other views to the same moment. Panels show the exact request and response, first output and token gaps, tool arguments, file differences, each check's expected and observed values, judge votes and scoring contribution. A record inspector lists every catalog field, including missing ones and their reasons.

"Explain this score" follows the calculation from check to trial, case, sub-dimension, dimension and overall score, using the values stored during scoring.

### Making the detail usable

- Pages start with a summary, and each number links to the records behind it.
- Tables have saved columns, server filters, sorting, page counts and shareable URLs.
- Bodies load only when opened. Long lists render visible rows only.
- Live updates arrive in batches. After a reconnect, the page asks for records after its last sequence number.
- Missing, estimated and reported values have different labels.
- Captured content is displayed as text. Model output is never inserted as HTML.

The setup wizard covers an optional password change, the first endpoint, connection test and first quick run. Light and dark themes and widths of 1280, 768 and 390 pixels are required.

### Languages

The dashboard ships in the 12 baseline languages from `I18N.md`, the same set as Hugo:

| Code | Language | Direction |
|---|---|---|
| `en` | English, the source and fallback | left to right |
| `es` | Spanish | left to right |
| `pt-BR` | Portuguese (Brazil), also selected by `pt` | left to right |
| `fr` | French | left to right |
| `it` | Italian | left to right |
| `de` | German | left to right |
| `zh-Hans` | Chinese (Simplified), also selected by `zh` | left to right |
| `ar` | Arabic | right to left |
| `ru` | Russian | left to right |
| `ms` | Malay | left to right |
| `hi` | Hindi | left to right |
| `ja` | Japanese | left to right |

Two pseudo-locales, `en-XA` for longer text and `ar-XB` for right-to-left layout, are for testing.

- `src/i18n/` holds the i18next setup, locale registry, resource loader and formatters. Adding a language needs a registry entry and a resource file, with no application changes.
- The language selector is on the login page, in the top bar and in settings. A change applies without a reload and survives logout and deep links.
- The active language loads before the first paint. Other languages load on demand.
- Labels, tooltips, chart text, accessibility text, errors, statuses and the setup wizard are translated. So are the names and descriptions of telemetry fields, dimensions and settings.
- The server returns stable codes and parameters, which the dashboard turns into text. This covers API errors, run warnings, missing-value reasons and check results.
- Dates, numbers, durations, byte sizes, percentages and lists use shared formatters with an explicit locale.
- Prompts, replies, tool output, file contents and suite text stay in their original language. Translating them would misrepresent the evidence.
- A glossary fixes the translation of terms such as trial, check, harness and judge. The first translations are drafted by an agent and marked unreviewed until a fluent reader has checked them.

## Docker and observability

```
docker/
  compose.yaml              server, dashboard, observability; optional postgres profile
  .env.example
  start.sh  start.bat       create keys on first use, then start
  update.sh update.bat      pull, down, up -d, ps -a
  PORTS.md
  observability/            prometheus, tempo, loki, collector, grafana provisioning
  factory/                  waffle/waffle.json (first settings), reset.sh, reset.bat
build-server, build-dashboard, build-all   .sh and .bat in the repository root
```

| Service | Host port on `127.0.0.1` |
|---|---|
| Server: REST, WebSocket, MCP | 8840 |
| Dashboard | 8841 |
| Grafana | 8842 |
| Prometheus | 8843 |
| Tempo | 8844 |
| Loki | 8845 |

No compose file found in the sibling projects uses 8840 to 8849. Phase 5 checks again. All ports can be changed in `.env`.

- Images are pinned. Containers use health checks against `127.0.0.1` every 5 seconds with 2 retries, healthy dependencies and `restart: unless-stopped`.
- Server and dashboard images run as a non-root user and support amd64 and arm64.
- The server container has no Docker socket, harness login or toolchain.
- `docker compose --profile postgres` starts PostgreSQL.
- Reset scripts name the volumes they will delete and ask for confirmation.
- Images are `jchristn77/waffle-server` and `jchristn77/waffle-dashboard`. Publishing them needs separate approval.

Grafana has one Waffle folder with dashboards for overview, HTTP, runs, model requests, performance, judging and grading, runners, database and storage, and logs. Their JSON is in `assets/grafana/`. The dashboard home page links to these tools from its external services card.

Grafana shows service health and trends. The Waffle dashboard is the place for a single run or trial, because ids do not belong on metric labels.

## Postman and documentation

### Collection

`Waffle.postman_collection.json` in the project root covers every REST route and an MCP folder.

- Variables include `baseUrl`, `dashboardUrl`, `email`, `password`, `sessionToken`, `accessKey`, `secretKey`, `tenantId`, `userId`, `credentialId`, `subjectId`, `judgeId`, `secretId`, `profileId`, `suiteId`, `packId`, `runId`, `caseId`, `trialId`, `requestId`, `payloadId`, `runnerId`, `comparisonId`, `jobId`, `mcpSessionId`, `pageSize`, `skip` and `idempotencyKey`.
- Login and create requests save returned ids for later requests.
- The collection, each folder and each request have descriptions. Request descriptions cover role, fields, errors and side effects.
- Lists include first-page, next-page and filtered examples.
- A "Start here" folder logs in, adds an endpoint, plans, starts, follows and reads a run in order.
- `email` and `password` ship as `admin@waffle` and `password`, so the collection works against a new server without editing. Other secret variables ship empty.

CI runs the collection with Newman against the stub model server.

### Documents

| File | Change |
|---|---|
| `REST_API.md`, `MCP_API.md`, `DOCKERHUB_README.md` | new, in the root |
| `docs/TELEMETRY.md`, `PROFILES.md`, `PERFORMANCE.md`, `PACKS.md`, `SERVER.md`, `RUNNER.md`, `RUNNER_PROTOCOL.md`, `DASHBOARD.md`, `I18N.md`, `DOCKER.md`, `SECURITY.md`, `EMBEDDING.md` | new |
| `README.md`, `CHANGELOG.md`, `CLAUDE.md`, `docs/LIBRARY.md`, `CLI.md`, `REPORT_FORMAT.md`, `DIMENSIONS.md`, `SUBJECTS.md`, `SCORING.md`, `JUDGING.md` | updated |

`docs/EMBEDDING.md` is the integration guide for Armada and other hosts. Its examples are compiled from `Test.Consumer`.

## Security

| Risk | Control |
|---|---|
| A compromised server runs commands on a developer's computer | Runner policy is local, denies commands by default and accepts packs only by approved hash |
| Prompts and replies contain private data | Tenant isolation, capture controls, retention, audited payload reads, export permission |
| API keys leak through telemetry | Keys are scrubbed before a record leaves the subject, headers use an allow list, and canary-key tests search all storage, logs, exports and API output |
| A saved endpoint reaches an internal service | Link-local and metadata addresses are blocked. Administrators can set allowed hosts. Redirects are checked again. |
| Model output attacks the dashboard or an MCP client | Text-only rendering, content security policy, untrusted-content marking |
| Uploaded suites or packs escape their folder or exhaust storage | Path checks, link rejection, file and expansion limits, validation before use |
| One tenant reads another's data | Tenant filters in every query and an automatic test for each route and tool |
| The default password stays in use | Accepted by decision. Compose publishes ports on `127.0.0.1` only, and `README.md` and `docs/SECURITY.md` advise changing the password before exposing the server. |
| Development encryption keys reach production | `start.sh` generates keys. The server refuses to listen beyond loopback with the built-in development keys. This check does not look at the password. |

Stored endpoint keys are encrypted with AES-GCM under a master key supplied outside the database. The API never returns a stored key. Passwords use a slow salted hash, credential secrets are shown once, and login attempts are limited.

### Default sign-in

First boot creates a `default` tenant and one system administrator:

| Field | Value |
|---|---|
| Email | `admin@waffle` |
| Password | `password` |

- The same email and password work on the dashboard login page and `POST /api/v1/auth/login`. The returned session token works for REST and MCP.
- Nothing forces or blocks on a password change. The setup wizard offers one as a step with a visible Skip button, and skipping it has no effect on later steps or sign-ins. The account has no "must change password" flag, and login responses contain no such state.
- The password can also be changed at any time through the user menu or `POST /api/v1/auth/password`.
- Email validation accepts `admin@waffle`, which has no top-level domain.
- Seeding runs only when no users exist, so a restart or upgrade never resets a changed password. Factory reset restores the default.
- The login page, `README.md`, `REST_API.md`, `DOCKERHUB_README.md` and the compose file header show the default credentials.

### Roles

| Action | System administrator | Tenant administrator | Viewer |
|---|---|---|---|
| Manage tenants, server settings and restarts | yes | no | no |
| Manage users, credentials, runners and secrets | all tenants | own tenant | no |
| Create subjects, profiles, suites and packs; start runs | all tenants | own tenant | no |
| Read results and telemetry | all tenants | own tenant | own tenant |
| Read captured content | all tenants | own tenant | when the tenant allows it |

A credential has a role no higher than its owner's. This allows a read-only credential for automation.

## Testing

| Suite | What it proves |
|---|---|
| Existing suites | 0.1.0 behavior, baselines and configuration hashes stay the same without new settings |
| Profiles | Precedence, origins, validation and every setting at every supported scope |
| Transport and limits | Handler ownership, per-host fairness, cancellation, exclusive leases |
| Resume | Equal scores after interruption at each phase; usage not counted twice |
| Streaming | Chunk boundaries, malformed streams, disconnects, tool calls and usage for each provider |
| Performance | Statistics from a fake clock, plus tolerance tests against a stub with known delays |
| Workspaces and packs | Path escape, process cleanup, restoration, baseline failure and reference success |
| Review | References, flawed models, one-to-one matching, clean changes |
| Telemetry | Catalog coverage, correct parents, timing sums, redaction, slow and failing sinks |
| Database | The same cases on SQLite and PostgreSQL, including migrations and tenant isolation |
| Default sign-in | A new server accepts `admin@waffle` and `password` on the dashboard and API, reaches every page without changing the password, finishes the wizard with the password step skipped, and keeps a changed password after restart |
| REST and MCP | Every route and tool: success, validation, role, tenant and paging |
| Runner | Offline work, duplicate batches, stale leases, revoked credentials, policy refusal, full spool |
| Dashboard | Unit tests, Playwright at three widths and two themes, catalog coverage, accessibility checks |
| Languages | Missing, unused and hard-coded strings fail CI for all 12 languages; locale choice, persistence and formatters; Playwright on key pages in English, Spanish, Japanese, Arabic and both pseudo-locales |
| Docker | Clean start, update, restart during a run, PostgreSQL profile and reset |

Suites use Touchstone. They run through `Test.Automated` on net8.0 and net10.0 where applicable, and the library suites also run through `Test.Aot`. CI runs everything on every push and pull request, with library and CLI jobs on three operating systems and containers on Linux. Independent jobs run in parallel to keep the wait short.

Tests use the stub server. A live model session is a separate manual check and its results are recorded as such.

Telemetry overhead has a release limit. Against the stub server, `full` may add at most 5% to median trial time compared with `summary`, and it must not change any score. If the target cannot be met, the measured figure is reported and the limit revisited before release.

A simulated user session follows `SIMULATED_USER_TESTING.md` before release, covering a first-time evaluator, integrating developer, administrator and viewer. Joel decides which findings to fix.

## Phases

Each phase ends with a warning-free build, passing tests and documentation for what it added. Check a box only when its exit test has run.

Every settable property that can hold an invalid value checks for null and range in its setter. Configuration out of range throws; measurements and reported counts are clamped. The `GuardedProperties` source guard fails on a new unguarded property. It allows no exceptions; a number that may take any value says so in its documentation.

- [x] Guard the 536 properties that 0.1.0 shipped without checks.

### Phase 0: foundations

- [x] Set version 0.2.0 and add the changelog section.
- [x] Save reports made by the published 0.1.0 package as fixtures, and compare hashes, cases and scores with them.
- [x] Turn on package validation against 0.1.0. Renaming one public property in a scratch copy failed the pack, so the check works.
- [x] Test Watson 8, Voltaic and Radiant together; confirm the runner's WebSocket client under AOT. Chosen: Watson 8.1.2, Voltaic 2.7.0, Radiant 0.1.4, SyslogLogging 2.4.3. A native AOT client connected to Watson with a bearer header, exchanged a 2 MB message, stayed open through keep-alives, saw the server's close reason and reconnected.
- [x] Write the profile, telemetry, pack and report 1.1 schemas.
- [x] Send reasoning effort, sampling and signed reasoning the way current models accept. Found while checking the streaming work: 0.1.0 fails on Claude 4.7 and later when a reasoning effort is set or when such a model is the judge, and on Gemini 3 when a case uses tools. Checked against the providers' documentation and scripted replies, not against the live services.
- [x] Create `Test.Consumer` against a locally packed package (`scripts/test-consumer.sh`).

Exit: package choices are recorded, and `Test.Consumer` passes against the unchanged library.

### Phase 1: host controls and profiles

- [x] HTTP transport, concurrency limiter, journal and resume.
- [x] Profile resolver, all settings, plan output, CLI and TUI support. `telemetryLevel` and `captureContent` take effect with the telemetry wiring.
- [x] Judge votes and time limits.
- [x] Clean up old journals of unfinished runs: `waffle journal`, and the server setting `retention.pausedRunDays`.
- [x] Try `waffle journal` on Windows. Its tests pass on Windows in CI.

Exit: `Test.Consumer` supplies its own handler and limiter; a stopped run resumes to equal scores; old configuration hashes match.

### Phase 2: performance

- [x] Streaming for OpenAI-compatible, Anthropic and Gemini subjects.
- [x] Performance probes, context discovery and timeout suggestions. The context formats of the servers are scripted from knowledge of those servers, not captured from running servers.
- [x] `waffle perf` and documentation.
- [x] Performance section in the evaluation report.
- [x] `waffle run` and `waffle resume` run the performance and packs steps of a profile.
- [x] Source guards for null and range checks cover the server and the command line tool, including public method parameters.
- [x] The same sweep over public method parameters in `Waffle` and `Waffle.Runner`, and hostile input tests for everything read from outside.
- [x] Telemetry fields for a refused request and for a performance sample without exclusive use.
- [ ] Check context discovery against real vLLM, Ollama and llama.cpp servers.

Exit: measured delays match the stub within tolerance, and streaming and non-streaming responses are equal after assembly.

### Phase 3: telemetry

- [x] Catalog, records, sinks, spool, redaction and trace file.
- [x] Records in every subject, tool loop, harness, grader, judge and scoring step.
- [x] OpenTelemetry spans and metrics; `waffle trace`.
- [x] Retention defaults: content 30 days, telemetry rows 365 days, chosen by Joel because use is infrequent. Measured in the database with short stub replies: 3 to 8 KB per trial at `summary`, 13 to 22 KB at `standard` and `full`. One thorough run a day (8,196 trials) adds about 40 to 57 GB a year.
- [ ] Repeat the measurement of the time overhead of telemetry on a quiet machine.

Exit: one run emits every applicable catalog field, canary keys appear nowhere and scores match a run with telemetry off.

This is the first point at which Armada can replace its Behavior evaluation and speed probe.

### Phase 4: workspaces, packs and review

- [x] Workspace interfaces and local provider.
- [x] Pack loader, validator, converter, graders and grading-only calls.
- [x] Port eight language packs with reference solutions. `scripts/validate-packs.sh --docker` checks all 80 tasks: 64 references pass and 16 need a judge. The three tasks of `workbench` came later, and their references pass too.
- [ ] Run a pack with a real agent and a real judge.
- [x] Packs section in the evaluation report.
- [x] Keep the harness sandbox from following links. Found during this work; 0.1.0 has the same defect.
- [x] Add the `review` dimension, flawed models and baselines.
- [x] Check review matching against replies from a model that has not seen the keywords: one model reviewed 33 generated changes, and all 31 findings it wrote were credited at the right lines, with no false finding counted. More models are needed before small differences mean anything.

Exit: every pack with an available toolchain validates, and `Test.Consumer` grades a task in its own workspace. Both parts were met on 2026-12-25.

At this point Armada can replace its battery grading.

### Phase 5: server

- [x] Host, settings, SQLite and PostgreSQL drivers, identity, audit and request history.
- [x] Catalog, subjects, secrets, runs, built-in executor, ingest, reports, comparison, import, export and retention.
- [x] Task packs of server runs. They run on runners only, because the server never runs pack commands.
- [x] Performance measurements on the server and on runners, in REST, MCP and the dashboard. Tested with stub models only.
- [x] Live progress of measurements on a runner, and codes for the reasons of skipped measurements.
- [x] Codes for the reasons of timeout suggestions and context lookups.
- [x] REST, OpenAPI and WebSocket events.
- [x] Live telemetry of runs. A resumed run keeps its earlier records and places new ones later on the timeline.
- [x] Stable codes for run events, plans, warnings and findings, with a list of every code in the contract; the dashboard shows them in every language.
- [x] Task diffs, mutants, judge votes, setting origins and live progress in the API, and partial results of paused and cancelled runs.
- [x] MCP tools for everything that REST manages (134), `REST_API.md`, `MCP_API.md` and the Postman collection.
- [x] Check the MCP client setup instructions against each client's current documentation. Tried with Claude Code, Codex and the bridge for Claude Desktop; Cursor and Visual Studio Code were only checked against their documentation.

Exit: Newman completes the "Start here" flow, and an MCP client plans, starts and explains a run.

### Phase 6: runner

- [x] Protocol, enrollment, policy, spool, leases and reconnect, tested with a fake server.
- [x] The same against the real server: enrollment, link, leases, reconnect, delivery without duplicates, packs and profiles. The events of a runner have the same codes as those of the server.
- [x] Show the trace of a runner's run while it runs.
- [x] Limit the attempts to redeem an enrollment token.
- [x] End-to-end tests of a pack run with a broken link, a server restart and a runner restart, and of a harness with a pack.
- [x] Trials of pack tasks stay in the list of trials after the run, and tasks link to them. Scores and analytics leave them out.
- [x] API, harness and command execution.
- [x] Pack execution, run profiles, and resuming a run after the runner restarts.
- [x] Telemetry from runs and packs on a runner. Every record that starts also ends, checked in the runner's tests.
- [ ] Service installation on macOS, Linux and Windows. The code and files are tested with a fake command runner; no real service has been installed.

Exit: the server stops during a run, the runner finishes it, and all records arrive once after restart. The same API run gives equal scores on the server and runner with the stub model.

### Phase 7: dashboard

- [x] Shell, i18n foundation, shared components, login, setup and all routes. New strings use translation keys from the first page onward.
- [x] Live run, trial inspector, timeline, score explanation, analytics and comparison.
- [x] Translations for all 12 languages, with the glossary and `docs/I18N.md`.
- [x] Visual and accessibility checks, including Arabic, Chinese, Japanese and Hindi text.
- [ ] Have speakers review the 11 translations. All are marked unreviewed.
- [x] Pass over every page against the real server, with a runner, packs and performance results. `npm run test:real` repeats the main path.
- [x] Left over from that pass: a run of packs only; the misleading warning of a run with only the performance step; `retention.sweepMinutes` applies only after the current wait.

Exit: the catalog coverage test passes, no translation key is missing in any language, and a new user completes a first run using only the browser.

### Phase 8: Docker and release

- [x] Metrics, traces and logs of the server, and Grafana dashboards whose queries are tested against the server's metrics.
- [ ] Images, compose, scripts and CI jobs. Written and merged. The images were built for arm64 and the stack started, signed in to and reset on the merged code on 2026-12-25, with SQLite and PostgreSQL. On the same day the Postman collection passed through the port of the dashboard, with a restart of the server, traces of runs reached Tempo, and a runner connected through nginx. On 2026-12-26, with images of 8e408f0, a runner on the host ran against the stack through nginx: cancel and resume, a judge, judging again, and sums that agree with the requests that a stub model counted. The amd64 images of f9a8105 were built and started together on 2026-12-26, under emulation, without publishing. The CI workflow runs on every push. Still to do: run the `.bat` files on Windows; run the release workflow, which needs approval to publish.
- [x] CI fails when a PostgreSQL suite is skipped, and when a test run is empty.
- [x] Trial Armada branch against the packed package. Local branch `trial/waffle-0.2.0`, never pushed. The relevant Armada suites pass before (397) and after (440), and no Waffle code had to be copied or changed.
- [x] Library changes the trial asked for: check the token budget before sending; limiter leases for a whole run; a "workspace unavailable" outcome; verdict readers and output schemas registered by the host for packs; a small core `IWorkspace` with optional parts; explicit meaning of cached and reasoning tokens; grading text and building prompts without a workspace; request context for subjects; public context discovery.
- [ ] Decide after 0.2.0: a checker that sees every trial of a case, and dimensions defined by the host. Both change scoring.
- [x] Documentation of everything merged so far, compared with the code by tests.
- [x] Sentences for performance on the server, live traces of runners, the enrollment limit and the PostgreSQL switch in CI.
- [x] Simulated user session, part 1 (everything but the dashboard): 35 findings, all fixed.
- [x] Simulated user session, part 2 (dashboard): 37 findings, all fixed.
- [x] Retest on fe08c0b: 36 of the 37 fixed, 1 in part, and 14 new findings (0 S1, 3 S2, 10 S3, 1 S4).
  - All fixed.
- [x] Limits of tokens, cost and requests count the judge too, unless `limits.includeJudge` is false. Results show the totals with and without the judge.
- [x] The menu of the dashboard has nine entries with tabs instead of 27 entries, after the pattern of the other dashboards. Addresses stay the same.
- [x] Ollama is an API style of its own, and models can be listed and chosen from an endpoint before it is saved: in the setup wizard, the model form and the terminal user interface.
- [x] The database is upgraded at the start, because the published images have databases in use: schema version 2 adds what the judge used in earlier parts. Tests fix version 1 as published and upgrade it on SQLite and PostgreSQL.
- [ ] A run of task packs only has no report, so it cannot be exported. The dashboard says so.
  - Model time leaves out the time a request waits inside Waffle, and is shown in its parts.
  - Names and descriptions of settings are translated into all 12 languages.
  - At release: the text `runner.installAbout` says that 0.2.0 must be installed from source. Change it in 12 languages once it is published.
- [x] Show which stored keys still use the old master key after a rotation.
- [x] Container images `v0.2.0` and `latest` for amd64 and arm64, with their pages on Docker Hub. Published from 993a0a2 on 2026-12-26 at Joel's request, before the judge counts toward limits. The instructions of the page were followed with the published images. Published again from 899337a on the same day, with the judge in the limits, the menu with tabs, Ollama and the list of models. Published a third time from 93814b2 on 2026-12-26, with the column menus, the new explorers and tokens per second. Published a fourth time from b2b449d on the same day, with the leaderboard and the readouts of charts.
- [x] Tokens per second of a run (`tokensPerSecond`), from the time its cases and packs ran, without a change of the tables. At most four numbers in a row on the pages of a run, and "Few cases" for sub-dimensions whose confidence is low only because a dimension's cases are divided.
- [x] Leaderboard of the models (`GET /api/v1/analytics/leaderboard`, `waffle_get_leaderboard`, `/analytics/leaderboard`), computed from stored runs without a change of the tables. Ranks compare only scores with the same coverage, and take the newest one instead of the best. Readouts with formatted details on every mark of every chart, and panels of one height on the home page.
- [x] Charts of the models on the leaderboard in six views: overview, scores, speed, tokens and cost, trade-offs, side by side (`GET /api/v1/analytics/models`, `waffle_get_model_profiles`). Computed from the trials behind the ranking, without a change of the tables.
- [x] 300 built-in tests in 22 dimensions, and an MCP tool for every part of the server. `DIMENSIONS_PLAN.md` has the plan and its progress.
- [x] Progress of a run: planned rows at creation, scores so far while it runs (server and runner), replaced by the report. Database version 4. Suite `ServerLiveScoreApi`, and browser tests of the overview, the cases and the table of runs.
- [x] Explanations for every element of the dashboard, units on counts, and an accuracy pass over all numbers. The pass compared the live stack with its raw records: stored scores and tokens were right, and the places that showed something wrong or misleading are corrected. Schema version 3 corrects stored counts of checks.
- [x] New tests for abilities that public benchmarks cover and Waffle did not: 15 templates in `tools`, `code`, `agency` and the new dimension `policy`, and the task pack `workbench` with three tasks. All are original and generated from the seed, except the pack tasks. `quick` and `integrity` stay as they are.
- [x] Ranking that can be defended: the run profile `ranking` with three trials, comparisons over shared cases with a correction for several models, ties shown as ties, no rank for quick runs or for suite versions with known faults, and `docs/VALIDITY.md` with the method, its checks and its limits.
- [x] All built-in tests reviewed against real replies, with harder templates and levels added (22 suites, 161 templates).
- [x] Five levels for 49 templates that strong models solved completely in a pilot.
- [x] Pilot of the harder levels with four development models, one attempt at each of 100 cases. Every miss was checked. One template, `code.execution.input`, was solved by none of the four; it is valid and stays.
- [x] Faults that the pilots and timing runs showed, all fixed:
  - A model that repeats itself without end, and a tool call that Ollama cannot read, count as an answer of the model instead of an error.
  - A broken connection is noticed while a model is working, and the request is sent again.
  - A simulated tool call without a required argument is answered with an error.
  - The prompts of `agency` say that no other file may change or appear (suite version 5).
  - Every attempt at a case has a sampling seed of its own. With one seed for all, Ollama gave the same reply each time.
- [x] Measured schedule for the profile `ranking` (621 cases that apply, three attempts, one request at a time). Eight more models were timed on 17 of the harder cases. The estimate for 12 models is about 690 hours of model time: 14 days on two machines, or 9 to 10 days without the slowest model, which alone needs 150 to 360 hours.
- [ ] Full rerun of all models with the final build, through the dashboard.
- [x] Four templates for skills that public benchmarks measure and Waffle did not: following links through a long text, space, the first mistake in a chain, and repairing a table (161 templates).
- [x] Replies are read fairly: cases that do not fit the context window of a model are left out and counted, a right result in `\boxed{}` counts where the form is not tested, and an approval that lists what was checked is no list of findings.
- [x] Viewer and editor for tests in the dashboard (`/tests`), without JSON, with own copies of built-in tests, a trial of a reply, and the same operations in the REST and MCP APIs.
- [x] Viewer and editor of the same kind for task packs (`/packs`). Shipped packs can be copied, commands are shown before anybody approves them, and an edited pack needs a new approval by the runner.
- [x] Full control of tests in the dashboard, at Joel's request of 2026-12-29:
  - [x] Factory tests can be edited and switched off, as a layer of the tenant with "Restore original". The shipped files stay as they are, a run keeps the tests it was created with, and scores of changed tests are not ranked with those of the originals.
  - [x] A list of every case of a test, with add, edit, duplicate, switch off, remove and restore.
  - [x] Copies with all cases instead of one example.
  - [x] Forms for tools that change records, several conversations and long tool loops, so that all 161 built-in tests can be copied and edited.
  - [x] Bulk actions on tests, and moving them between suites.
  - An upgrade in the middle of a run was rehearsed with the container images: the run, a waiting one and later ones finished without an error. Database version 6.
- [ ] Comparison of Waffle's dimensions with public benchmarks over several models, by the plan in `docs/BENCHMARK_PLAN.md`. The sets and `waffle benchmark correlate` are done, the measurements are not.
- [ ] All models evaluated again with the reviewed tests.
- [ ] Publish the images again for the release, from the released commit.
- [ ] With Joel's approval: NuGet packages, tag and release.

Exit: all four end results at the top of this plan have their proof.

Phases 1 and 2 depend on phase 0. Phases 3 and 4 can overlap once profiles exist. The runner and dashboard can proceed together after the server contracts settle.

## Armada adoption

This work belongs in the Armada repository and gets its own plan. It is listed here because it tests whether the library boundary is right.

| Armada today | With Waffle |
|---|---|
| `ModelProbeCatalog`, `ModelProbeScorer` for behavior | `IModelEvaluator` implemented with `WaffleEvaluator` |
| `ModelProbeScorer.ScoreSpeed` | `PerformanceEvaluator` |
| `ModelProbeServedContext` | `context-window` probe |
| `EvaluationConcurrencyGate` | an `IConcurrencyLimiter` adapter over the existing gate |
| `ModelEndpointClientFactory` | an `ISubject`, or `IHttpTransport` with a standard subject |
| `IBatteryWorkspace` | an `IWorkspace` over local and Harbor hosts |
| `BatteryPack*`, `BatteryTaskGrader`, `BatterySeededSetGrader`, `BatteryByteComparison` | Waffle packs and `GradeTaskAsync` |
| `BatteryRunService` | stays; it dispatches missions and calls Waffle to prepare and grade |
| Output-contract probes | an Armada-owned suite supplied through `ISuiteSource` |
| Evaluation pages | stay in Armada, with a link to the Waffle dashboard when one is configured |

Steps:

1. Raise PrettyId from 2.0.2 to 2.0.3, which `Waffle.Eval` requires.
2. Add `IModelEvaluator` and put current behavior behind it.
3. Add the Waffle implementation for behavior and performance.
4. Convert packs and grade the same mission output with both graders. Explain every difference.
5. Map new results to model profiles. Old probe scores and new behavior scores use different scales and must not share a trend line.
6. Delete the replaced code after a release with both paths.

Armada's workspace interface reads text only. Its adapter needs a byte-reading operation from Harbor for `byteComparison`, or must keep comparing Git hashes on the remote computer. The trial confirmed that Harbor's file interface reads text only and drops a byte order mark. The trial adapter checks the text against `git hash-object` on the Harbor, which works for UTF-8 files and refuses others.

## Risks

| Risk | Response |
|---|---|
| The scope is large for an alpha | Library phases are useful without the server. Stop after any phase and the finished work still ships. |
| Full telemetry overwhelms SQLite | Batch writes, store content outside the database, measure in phase 3 and document when to move to PostgreSQL |
| Streaming changes a provider's behavior | Record the mode, keep `off` as the library default and warn in comparisons |
| Timing includes Waffle's own overhead | Read timestamps before parsing, publish overhead and run performance probes with exclusive leases |
| Thousands of fields make the dashboard hard to use | Begin with summaries and link downward; test real questions in the simulated user session |
| Keyword matching misjudges good reviews | Prefer structured findings, show each match and validate against hand-labeled replies |
| Included packs enter training data | Keep support for private packs and record pack hashes |
| Commands behave differently by machine | Record tool versions and report `couldNotRun` separately |
| Translations are wrong or drift from the English text | Use the glossary, fail CI on missing keys, flag a translation when its English source changes, and show which languages await review in `docs/I18N.md` |
| The existing human judge labels are still empty | Votes measure agreement only. Judged checks remain limited to their current confidence until people label examples. |

## Departures from the shared requirements

| Requirement | Plan | Reason |
|---|---|---|
| Full role and permission model | Three fixed roles | Joel's decision for a lightweight server. Tenant ids are present, so permissions can be added later. |
| Four database providers | SQLite and PostgreSQL | Joel's decision; it matches Hugo and Armada |
| No shipped default administrator password (`SAAS_BEST_PRACTICES.md`) | `admin@waffle` with `password`, no forced change | Joel's decision. Waffle 0.2.0 is self-hosted and binds to loopback by default. |
| Postman under `assets/postman/` | Single file in the root | Requested |
| SDKs in several languages | None in 0.2.0 | `Waffle.Eval` serves .NET, and OpenAPI and Postman cover the REST API. Add SDKs once the alpha routes settle. |
| Localized CLI and TUI | English only, as in 0.1.0 | The dashboard is the localized interface in this release. Scripts also parse CLI text. |
| Desktop installers | None | Command, service, NuGet tool and containers cover this release |

`archive/WAFFLE_PLAN.md` excluded Docker, REST, MCP and telemetry because Waffle had no server. This plan replaces that decision.

## Open decisions

None of these blocks phase 0. Each has a default that applies unless Joel chooses otherwise.

| Decision | Needed by | Default |
|---|---|---|
| Publish prerelease packages such as `0.2.0-alpha.1`, so Armada can adopt phases 1 to 4 early | end of phase 3 | No. Armada uses a local package folder until 0.2.0. |
| Add a tray application for the runner, as Harbor has | end of phase 6 | No. Command and background service only. |
| Allow viewers to read captured prompts and replies | phase 5 | No, with a tenant setting to allow it |
| Publish the CLI as `Waffle.Eval.Cli` on NuGet.org with this release | phase 8 | Yes, after approval, because it contains the runner |
| Who reviews the 11 translations | before calling any language reviewed | Unassigned. They ship marked as unreviewed. |
| Who writes the judge calibration labels | before relying on judged scores | Unassigned |
