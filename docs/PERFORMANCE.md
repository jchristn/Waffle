# Performance measurements

`waffle perf` and `PerformanceEvaluator` measure how fast a model endpoint answers, how it scales with input size and
simultaneous requests, and how large its context window is. From the measurements they suggest timeouts.

Performance never changes a behavior score. The result is a separate document.

## Quick start

```sh
waffle perf --model qwen3:8b --endpoint http://127.0.0.1:11434/v1
waffle perf --model m --probes latency --repetitions 20           # enough samples for a p95
waffle perf --model m --probes latency,cached --format json --output perf.json
waffle perf --model m --dry-run                                   # the plan, without sending anything
```

`waffle perf --help` lists every option with its range and default. Exit codes:

| Code | Meaning |
|---|---|
| 0 | Every workload is complete. Single failed requests do not change this; they are counted in the result. |
| 1 | Error, for example a run profile that cannot be read. |
| 2 | Bad usage. Nothing was sent. |
| 3 | Incomplete: a limit or timeout was reached, or requests kept failing. The result is still written. |
| 130 | Canceled with Ctrl+C. The result so far is still written. |

The default plan sends 66 requests with about 432,000 input tokens. Check `--dry-run` with `--price-input` and
`--price-output` before you point it at a paid endpoint, and set `--max-requests`, `--max-tokens-total` or
`--max-cost-usd` to bound it. The token and cost limits are checked before each request, with the most it may use: the
prompt and the whole `outputTokens`. A measurement therefore stops before the limit rather than after it. Requests in
flight finish and count.

## Probes

| Probe | Workloads | What it answers |
|---|---|---|
| `context-window` | none; asks the server | How much context does the server really give the model? |
| `latency` | one, at the smallest input size | How long until the first output, and until the end? |
| `throughput` | one, at the smallest input size | How many output tokens per second? |
| `input-scaling` | one for each input size | How much slower does a longer prompt start? |
| `concurrency` | one for each level, at the smallest input size | What do simultaneous requests cost each other? |
| `cached` | `cached/cold` and `cached/warm` | How much does a prompt cache save? |

All run by default except `cached`. Name it in `--probes`, or set `enabled` to true for it in a run profile.

`latency` and `throughput` record the same values. They are separate so that each can have its own settings, such as a
longer output for `throughput`.

## How it measures

**Warm-up.** Each workload starts with `warmupIterations` requests (default 1) that load the model and open the
connection. They are stored in `samples` with `warmup: true` and are in no statistic.

**Repetitions.** Every simultaneous client sends `repetitions` measured requests (default 5). Level 4 of the
concurrency probe therefore measures 20 requests, after 4 warm-up requests.

**A different prompt each time.** Servers keep the work done for a prompt and reuse it when the next one begins the
same way, which would make every request after the first look fast. Each prompt, including each retry, therefore begins
with a different mark made from the seed. Only `cached/warm` repeats a prompt; its last line still differs, so a cache
of whole responses does not answer it.

The same seed gives the same prompts. A run draws a new seed unless you give one, and records it. Repeating a run with
the same seed on a server that still holds the earlier prompts in its cache gives times that are too good.

**Failures.** Failed requests are counted by kind in `failures`, and the share of requests that failed is `failureRate`.
They are in no latency statistic, because the time of a refused request says nothing about the model. A transient
failure is retried up to `maxRetries` times, and each attempt is its own sample. After three failed iterations in a row
the workload stops. When nothing has succeeded at all by then, the whole measurement stops.

**Alone on the host.** With an `IConcurrencyLimiter`, each request holds an exclusive lease, so no other work of the
same process runs on that host while it is timed. A workload with several clients holds one exclusive lease for all of
them. Time spent waiting for a lease or a rate limit is stored as `waitMs` and is in no latency. When other work of
the process held the host, for example another run of the same server, a warning with the code `measurementShared`
says how long the requests waited. It names the other run when that run has the same `ConcurrencyRequest.Group`. A server
uses the tenant as the group, and tells its runners the group of each run. So a run of another tenant is never named, and
the warning does not say that there was one. Work that other programs send to the host is not seen. With `LimiterScope` `Run`
one exclusive lease covers the whole measurement, so other work cannot run between two requests either. When the
limiter says that it could not honor an exclusive lease, the result has a warning.

## What the times mean

All times are milliseconds since the request was sent.

| Value | Moment |
|---|---|
| `headers` | The response headers arrived. |
| `firstByte` | The first byte of the body arrived. |
| `firstOutput` | The first text, reasoning or tool call arrived. |
| `lastOutput` | The last of them arrived. |
| `total` | The response was complete. |

First and last output need a streamed response. Waffle asks for one by default in this step (`streaming: auto`) and
goes on without when the endpoint refuses. Then those values are null and the reason says so.

| Rate | Formula |
|---|---|
| `outputRate` | (output tokens - 1) / (last output - first output). The first token is left out, because its time belongs to the prompt. |
| `endToEndRate` | output tokens / total time |
| `requestsPerSecond`, `totalOutputTokensPerSecond` | Of all clients together. Only in the concurrency probe, and only when no rate limit, pause or other work on the host held requests back. |

Reasoning tokens that the endpoint counts but does not stream are left out of `outputRate`, since they were made before
the first output. When all the output arrives within `MinimumRateWindowMs` (default 10), there is no `outputRate`:
something between the model and Waffle collected it.

**Reported or estimated tokens.** Token counts come from the endpoint when it reports them. Otherwise they are estimated
at four characters per token. Samples count cached input and reasoning as part of the input and output. The subject says in
its capabilities whether its own numbers do (`InputIncludesCached`, `OutputIncludesReasoning`). Each sample names its source (`inputTokensSource`, `outputTokensSource`), and a statistic
that rests on any estimate has `estimated: true`.

**Statistics.** Minimum, median, mean, maximum, and the sample standard deviation from two samples. Percentiles are
nearest rank, so each is a value that was measured. p95 needs 20 samples and p99 needs 100.

**No silent gaps.** Every value that is null has an entry in the `missing` map beside it, such as
`"p95": "needs 20 samples, has 5"`.

Prompt sizes are targets at about four characters per token. Tokenizers differ, so the result warns when the endpoint
counted over 25% more or fewer tokens than intended.

## Context window

For Ollama and OpenAI-compatible endpoints Waffle reads the size from the places where servers publish it:

| Server | Source |
|---|---|
| vLLM and gateways | `max_model_len`, `context_window`, `context_length` in the model list |
| Ollama | `/api/ps` for the loaded size, `num_ctx` and the model's maximum in `/api/show`. Behind the path of a gateway only these two are asked, below that path |
| llama.cpp | `/props`, the size of one slot |
| LM Studio | `/api/v0/models/{model}`, loaded and maximum length |
| text-generation-inference | `/info` |

A size that the server uses now (`Served`) wins over a configured one (`Setting`), and that over the model's own maximum
(`ModelMaximum`). Within a kind the smallest wins. All findings are in `contextWindow.findings`.

The result compares the size with the configured `maxContextTokens` and warns when the server gives less. Workloads that
do not fit are skipped with a reason; if none is left, the result is incomplete. Ollama only reports the served size of
a loaded model, so Waffle asks again at the end when it had no such size at the start.

`IContextWindowSource.LoadContextWindowAsync` is for the start of a run: when Ollama has not loaded the model, it asks Ollama to load it,
without a prompt and for at most 10 minutes, and then reads the served size. `ContextWindowReport.Limit()` is the size that prompt and
reply must fit into.

Each other lookup has 10 seconds. Lookups do not count against request limits. Anthropic and Gemini endpoints are not asked,
and the result says so.

A host's own subject takes part by implementing `IContextWindowSource`. `ContextWindowDiscovery` does the lookups above
through the host's client, so that its proxy, certificates and authentication apply:

```csharp
public Task<ContextWindowReport> DiscoverContextWindowAsync(CancellationToken token)
{
    // FetchAsync sends a POST when it gets a body, else a GET, and returns the JSON document.
    return new ContextWindowDiscovery(_Endpoint, _Model, FetchAsync).RunAsync(token);
}
```

`FetchAsync` throws for anything but JSON. An `HttpRequestException` with a status, or a `JsonException`, means that the
server lacks the route, and the search goes on; one without a status means that the host cannot be reached.

## Cached prompts

`cached/cold` sends a different prompt each time and `cached/warm` repeats one. `cache` in the result compares their
median first output: `savedMs`, `ratio` (warm / cold), and the cached tokens that the endpoint reported. `savedMs` can be
negative. Anthropic endpoints cache only prompts that are marked for it, and Waffle does not mark them, so expect no
saving there.

## Timeout suggestions

From the measured requests that succeeded, take the slowest first output and the lowest output rate:

```text
request    = clamp(first output x 2 + 4000 tokens / rate x 1.5, 60, 7200)
inactivity = clamp(first output x 2, 30, 3600)
stall      = clamp(inactivity x 2, 120, 7200)
```

Results are in seconds and rounded up. If no rate is known, 600 seconds stand for `4000 tokens / rate`. If the
response was not streamed, the total time stands for the first output and the end-to-end rate for the output rate.

Example: a first output of 8 s at 50 tokens per second gives 16 + 80 x 1.5 = 136 s, 30 s and 120 s.

Every multiplier and bound is a property of `TimeoutSuggestionSettings`. The result repeats the inputs and the settings,
so a suggestion can be checked.

The suggestions do not cover loading a model, which happens during warm-up, or prompts longer than the ones measured.
Requests that timed out are not part of them either; the result warns when there were any.

## Settings

Settings come from the `performance` step of a run profile, and options on the command line replace them, except that
a value given for a single probe in the profile stays. The result lists each setting with its value and where it came
from.

```json
{
  "schemaVersion": "1.0",
  "name": "nightly",
  "steps": {
    "performance": {
      "repetitions": 20,
      "inputTokens": [2000, 8000, 32000],
      "concurrencyLevels": [1, 4, 16],
      "probes": {
        "throughput": { "outputTokens": 1000 },
        "cached": { "enabled": true }
      }
    }
  }
}
```

```sh
waffle perf --model m --run-profile nightly.json
```

The options that most often need a value of their own:

| Option | Default | Meaning |
|---|---|---|
| `--repetitions <n>` | 5 | Measured requests for each workload, sent by each simultaneous client. |
| `--warmup <n>` | 1 | Requests sent before measuring starts, not counted. |
| `--input-tokens <n,n,...>` | 4000,32000 | Prompt sizes. |
| `--output-tokens <n>` | 256 | Output to ask for. |
| `--concurrency-levels <n,n,...>` | 1,2,4 | Numbers of simultaneous clients in the `concurrency` probe. |
| `--step-timeout <seconds>` | none | Longest time for the whole measurement. A result cut short is incomplete. |

`waffle run` with this profile measures too, after its cases. See [Which steps run](RUN_PROFILES.md#which-steps-run).

A `concurrency` in the profile's `defaults` does not apply here, because it would change what a single request measures.
Set it for the performance step or a probe to time requests under a constant load.

## Library

```csharp
using Waffle.Configuration;
using Waffle.Performance;

PerformanceRequest request = new PerformanceRequest
{
    Subject = subject,
    Probes = new List<string> { PerformanceProbes.Latency, PerformanceProbes.ContextWindow },
    Settings = new RunSettings { Repetitions = 20 },
    Limiter = limiter
};
PerformanceEvaluator evaluator = new PerformanceEvaluator();
PerformancePlan plan = evaluator.Plan(request);
PerformanceResult result = await evaluator.RunAsync(request, progress, token);
string json = PerformanceJson.Serialize(result);
```

- `Plan` sends nothing. Both methods throw `WaffleConfigurationException` for an invalid request.
- `RunAsync` does not throw when it is canceled, times out or reaches a limit. It returns what it has with
  `Complete` false and the reasons in `IncompleteReasons`. `Messages` has a code and values for each reason, also for those of
  the workloads. [Codes of sentences](REPORT_FORMAT.md#codes-of-sentences) lists them.
- When the endpoint cannot be reached at all, because the connection is refused or the host is unknown, measuring stops after
  `StopAfterUnreachable` attempts in a row (default 3, 0 for never). Once something has answered, it takes at least two whole
  rounds of retries. A slow endpoint and other errors do not count.
- It does not dispose the subject or the limiter.
- `TokenBudget` shares one budget with other runs, see [Budgets](LIBRARY.md#budgets).
- Progress is reported when a workload starts, with `Sample` null, and once for each attempt, from several threads when there are several clients.
- A subject reports times through `SubjectResponse.Exchange`. For one that does not, only the total time is measured.
- A subject that knows its context size can implement `IContextWindowSource`. When it finds none, `ContextWindowReport.Reason` says why, and
  `Message` can hold a code for the same sentence. `PerformanceResult.Messages` then has the code.
- `SecretValues` are removed from error messages. `RedactEndpoint` hides the host. The user info and query of an endpoint
  URL are never written.
- `TelemetrySink` receives a record of every sample, request and attempt. The command writes them with `--trace <file>`. See
  [Telemetry](TELEMETRY.md).
- `EvaluationRequest.Performance` runs the same measurements after the cases of an evaluation. `Progress` receives their
  progress there.
- `MaxConcurrency` is the most simultaneous requests your application allows. Workloads that need more are skipped, and the
  result says so.
- `PerformanceContent.Remove` takes error texts and bodies out of a result, and `RemoveBodies` only the bodies.
- `PerformanceMath` and `TimeoutAdvisor` can be used alone.

## On a server or a runner

A run of the server measures too, when its profile turns the `performance` step on or the request names it:
`"steps": ["behavior", "performance"]`. With `["performance"]` alone, the run has no cases and no scores. `POST
/api/v1/runs/plan` shows what the step would send, with its cost. A harness is not measured, and the plan says so.

- The limits of the run hold for the cases and the measurements together. The usage of the measurements is listed apart.
- The server's own limits on requests at the same time also hold. A concurrency level above them is skipped with a reason
  and not measured at a lower level.
- A pause or cancel on the server stops the measurement at once, and a runner finishes the requests it has begun. After a
  stop on the server, a restart of the server or a crash of the runner, the measurement starts over, so its numbers come
  from one stretch of time. No case is sent again. What was used before counts against the limits.
- When a limit is reached or requests keep failing, the run is `incomplete`. Its scores are final, what was measured can be
  read, and the run can be continued.
- A runner must have the capability `performance`. One without it gets no such run, and the server answers `noExecutor`
  with the reason `performanceUnsupported`.

Results are at `/api/v1/runs/{id}/performance` (statistics), `/performance/samples` and `/performance/overview` (completeness,
usage, timeouts, context and cache), in the MCP tool `waffle_get_performance`, on the Performance tab of a run,
and in its report. They stay until the run is deleted.
