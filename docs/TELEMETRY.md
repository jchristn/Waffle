# Telemetry

Waffle can record what happened at every step of a run: phases, cases, trials, turns, requests, attempts, tool calls,
commands, file changes, checks, judge votes and scoring. Telemetry is only written, never read back: it cannot change a
prompt, a grade or a score.

## Contents

1. [Trace files](#trace-files)
2. [Records](#records)
3. [Values and missing values](#values-and-missing-values)
4. [Levels and content](#levels-and-content)
5. [Secrets](#secrets)
6. [Delivery](#delivery)
7. [OpenTelemetry](#opentelemetry)
8. [Use from .NET](#use-from-net)
9. [Fields](#fields)

## Trace files

A trace is a gzip file with one JSON object per line, named like its report: `run.json` has the trace
`run.trace.jsonl.gz`. `zcat run.trace.jsonl.gz | jq` works on it, and so does `waffle trace`:

```sh
waffle trace run.trace.jsonl.gz                              # totals, timings, dimensions
waffle trace list run.trace.jsonl.gz --kind Attempt --slowest 10
waffle trace list run.trace.jsonl.gz --kind Trial --failed --fields caseId,trial,stopReason,error
waffle trace export run.trace.jsonl.gz --below "case:<caseId>" --output case.jsonl
waffle trace check run.trace.jsonl.gz                        # does every record fit into the tree?
```

`list` prints at most 50 records; `--limit` sets another number. `summary` and `list` can also be filtered with `--status`, `--dimension`, `--case`, `--trial` and `--below`, and `--format` gives JSON or CSV.
An export is a trace again. A run, phase, case, trial or other work with children has two lines, one when it began and one when it ended.
They are one record, so `trace check` says for example `128 records in 169 lines`, and `trace` counts 128.

`waffle run`, `waffle resume`, `waffle perf` and `waffle pack run` write one with `--trace <file>`:

```sh
waffle run --model qwen3:8b --output run.json --trace run.trace.jsonl.gz --telemetry-level full
```

A new run replaces the file. A resumed run adds to it, so the file then holds both parts.

`schemas/waffle-telemetry-1.0.schema.json` describes a line. New fields and kinds may be added within 1.x; readers
should skip kinds they do not know.

A trace that a crash cut short can be read up to the last batch that was written.

## Records

```
Run
  Phase
  Case
    Trial
      Session
        Turn
          Request
            Attempt
            Harness
              HarnessEvent
          ToolCall
        WorkspaceCommand, FileChange
      Check
        JudgeVote > Request > Attempt
  PerformanceSample > Request > Attempt
  Scoring
Event (below any record)
```

Ids are paths, such as `case:output.json.basic#3/t2/s0/u0/r1/a1`: the first attempt of the first request of the first
turn of trial 2. They are the same in every run of the same cases, apart from the run's own id. When a run is resumed,
its second part adds `~p1` to the first segment, so that a trial that runs again does not take the id of the one that was
interrupted.

Work that has children is written twice: when its first child begins, with status `Running`, and when it ends. The
second record replaces the first. So a parent always comes before its children, and after a crash the trace shows what
was in progress. `waffle trace` shows such work with status `Interrupted`.

`sequence` gives the order in which records were made. A gap means that a record was lost. `offsetMs` and `durationMs` come from
a clock that never jumps; `startUtc` is the start of the run plus the offset.

`waffle perf` and `waffle pack run` make a run of their own, with one phase. In an evaluation whose profile turns the
`performance` or `packs` step on, they are phases of that run. Trials of pack tasks belong to a case named
`pack:<pack>/<task>`.

The duration of a trial includes the time it waited for its turn. These fields of a trial divide it, and they add up to
`durationMs`:

| Field | Time |
|---|---|
| `queueMs` | Waiting for a place among the trials of the run |
| `setupMs` | Preparing files, a sandbox or a workspace |
| `requestWaitMs` | Requests held back inside Waffle: for the request rate, for a place among all requests, or for room in a budget |
| `retryWaitMs` | Pauses between a failed attempt and the next one |
| `firstOutputWaitMs` | From sending to the first output, for the responses that show it |
| `generatingMs` | From the first output to the end of the same responses |
| `responseMs` | Responses that cannot be divided: not streamed, failed before any output, or from a harness |
| `toolMs` | Tool calls |
| `gradingMs` | Grading, with the requests of the judge and their waits |
| `cleanupMs` | Cleaning up |
| `otherMs` | The rest |

`modelMs` is the time the model took: `firstOutputWaitMs`, `generatingMs` and `responseMs` together. Waiting inside Waffle is
never part of it. When no response shows its first output, `firstOutputWaitMs` and `generatingMs` are missing with a reason, and
`responseMs` has the whole time. Workspace commands run during setup, grading or the work of an agent, so `workspaceMs` is not
added to the others. When the end of a trial cuts a pause short, only the time that really passed counts.

A failed trial or check has status `Failed`: the model gave a wrong answer. `Error` and `TimedOut` mean that the work could
not be done.

## Values and missing values

The table below gives each field's usual source:

| Source | Meaning |
|---|---|
| `measured` | Waffle measured it. |
| `reported` | The provider or harness said so. |
| `estimated` | Waffle estimated it, for example tokens from the length of a text. |
| `derived` | Worked out from other values. |
| `configured` | Comes from the settings, a suite or a pack. |

When a value has another source than usual, `origins` names it: `"origins": {"inputTokens": "Estimated"}`.

A field without a value is left out, and `missing` says why: `"missing": {"firstTextMs": "EndpointDidNotStream"}`. Do not
read a missing value as zero.

| Reason | Meaning |
|---|---|
| `NotRecorded` | The code that did the work did not record it. |
| `NotApplicable` | It has no meaning here, or the setting was not used. |
| `NoResponse` | The attempt ended before the response had it. |
| `NotInResponse` | The response did not contain it, such as reasoning. |
| `EndpointDidNotStream` | It needs a streamed response. |
| `NotReportedByProvider`, `NotReportedByHarness` | Only the provider or harness knows it. |
| `NotReportedByTransport` | The host supplied its own connection handler, which does not report it. |
| `NotMeasuredBySubject` | The subject or judge does not measure it. |
| `ConnectionReused` | No DNS lookup, connection or TLS handshake was needed. |
| `NoPrice` | No price is configured. |
| `NotAvailableOnPlatform` | It cannot be found out on this system. |
| `CaptureDisabled` | Content capture is off. |
| `CaptureLevel` | The level does not include it. |
| `NotRetained` | The transcript setting does not keep content of this trial. |
| `OnRequest` | The attempt sent the body that is on its request record. |
| `Dropped` | Storage could not keep up. |
| `Redacted` | Removed because of the endpoint setting. |

Waffle cannot see time spent waiting inside a provider. `firstOutputMs` is the time to first output and says nothing about
its parts.

Other gaps: the requests that look up a model's context window are not recorded, and the processor time and memory of a command are
sampled every 50 ms, so a very short command may have neither.

## Levels and content

| Level | Contents |
|---|---|
| `summary` | Runs, phases, cases, trials and scoring, with totals and status. |
| `standard` | All records except harness events, with all timing, usage, status and checks. Content follows the transcript setting: by default, texts of failed trials are kept. Request bodies, response bodies, output and diffs are not. |
| `full` | Everything. |

Fields with sensitivity `content` hold prompts, answers, tool output and files. `captureContent` turns them off at any level, or on
at `standard`. A run profile can set it for a step or a dimension. The `content` field always gives the size in bytes and the SHA-256 of what was there, so two runs can still be compared.

## Secrets

Records never contain request headers. Only a fixed list of response headers is kept. Known secret values (API keys and the
host's own list) are replaced with `***` in every text before a record reaches a sink or the disk, also when they are
escaped for JSON or URLs, encoded in Base64, cut off at the end of a text, or split across the parts of a stream.
A secret that Waffle was not told about cannot be recognized.

The size and hash of a content field are taken after secrets are replaced. The trace contains prompts and answers of
the run: treat it like the report's transcripts.

## Delivery

Recording a value never waits for storage. Records go through a bounded queue to a sink. When the sink falls behind, they go to
files on disk (at most `maxSpoolBytes`), readable only by the current user and deleted when the run ends. After
a crash such a file can remain in the spool folder; it is safe to delete. When the disk limit is reached, Waffle first drops
content and then whole records.

The run record says whether everything arrived (`telemetryComplete`) and what was lost. A sink that fails is tried again and
then adds a warning to the run. It never stops a run and never changes a score.

## Size and retention

A trace file holds about 0.45 KB per trial at `summary`, 2.5 KB at `standard` and 2.6 KB at `full`, compressed. The server
stores rows instead. A run of 189 trials added this much to its database per trial, reports and scores included:

| Level | SQLite | PostgreSQL |
|---|---|---|
| `summary` | 3 to 4 KB | 7 to 8 KB |
| `standard` | 14 KB | 19 to 20 KB |
| `full` | 13 KB | 14 to 22 KB |

Both were measured with a stub model whose answers are short. Long prompts and answers add to `full`, and to failed trials
at `standard`.

The server deletes telemetry rows after `retention.telemetryDays`, 365 by default, and captured content after
`retention.contentDays`, 30 by default, or earlier when content reaches its size limit. At the sizes above, a thorough run
of 8,196 trials at `standard` every day adds about 40 to 57 GB in 365 days. Lower the value if you
run that much; occasional runs need far less. Pinned runs keep both. Scores, checks and performance results stay until the run is deleted.

## OpenTelemetry

The library has an `ActivitySource` and a `Meter`, both named `Waffle`. They cost next to nothing until a host listens to them,
for example with `AddSource("Waffle")` and `AddMeter("Waffle")`.

Spans: `waffle.run`, `waffle.phase <name>`, `waffle.trial`, `waffle.request`, `waffle.tool`, `waffle.command`, `waffle.judge`. They carry ids,
model names, token counts and results, but no content. When a host listens to the source, .NET's `HttpClient` adds a `traceparent` header to
requests, so the endpoint sees the trace id.

| Metric | Type | Labels |
|---|---|---|
| `waffle_request_duration_seconds` | histogram | provider, purpose, outcome |
| `waffle_first_output_seconds` | histogram | provider, purpose |
| `waffle_output_tokens_per_second` | histogram | provider, purpose |
| `waffle_trial_stage_duration_seconds` | histogram | stage, dimension |
| `waffle_grader_duration_seconds` | histogram | grader |
| `waffle_runs` | counter | outcome |
| `waffle_trials` | counter | dimension, outcome |
| `waffle_attempts` | counter | provider, purpose, outcome |
| `waffle_retries` | counter | provider, purpose, reason |
| `waffle_tokens` | counter | provider, purpose, type |
| `waffle_cost_usd` | counter | provider, purpose |
| `waffle_checks` | counter | grader, outcome |
| `waffle_dropped_records` | counter | what |
| `waffle_active_runs`, `waffle_queue_depth`, `waffle_connected_runners`, `waffle_spool_bytes` | gauge | |

Every label has a fixed set of values. A dimension, provider or grader that is not built in becomes `other`. Run ids, case ids and model
names are never labels. An exporter for Prometheus adds `_total` to counters.

## Use from .NET

Give a sink to a run:

```csharp
request.TelemetrySink = new JsonLinesTelemetrySink("run.trace.jsonl.gz");
request.Telemetry = new TelemetryOptions { Level = TelemetryLevelEnum.Full };
```

`EvaluationRequest`, `PerformanceRequest` and `PackEvaluationRequest` have both properties. Without a sink nothing is recorded. The level and
`CaptureContent` in the options replace the values of the run profile; leave them unset to use the profile's. Waffle adds
the keys and header values of its own subjects and judges to `SecretValues`. A subject you write yourself has to list its secrets there or in the
request. The label `waffle.executor` sets `executor`; without it that field is `library`.

A sink implements `ITelemetrySink`. `MemoryTelemetrySink`, `JsonLinesTelemetrySink` and `FanOutTelemetrySink` are included. `TraceReader` reads
a trace file:

```csharp
using (TraceReader reader = TraceReader.Open("run.trace.jsonl.gz"))
{
    await foreach (TelemetryRecord record in reader.ReadAsync(token))
    {
        if (record is AttemptTelemetry attempt && attempt.FirstOutputMs > 5000) Report(attempt);
    }
}
```

`TelemetryRecorder` makes the records:

```csharp
await using (TelemetryRecorder recorder = new TelemetryRecorder(runId, options, sink))
{
    using (TelemetryScope<PhaseTelemetry> phase = recorder.Run.Begin(new PhaseTelemetry { Phase = TelemetryPhaseEnum.Load }))
    {
        // Code called from here records below the phase with TelemetryScope.Current.
        phase.End();
    }
    recorder.Run.End();
    TelemetryStatus status = await recorder.CompleteAsync(CancellationToken.None);
}
```

A scope that is disposed without a call to `End` or `Fail` is recorded as canceled. Outside a recorded run `TelemetryScope.Current` accepts
the same calls and does nothing.

## Fields

`TelemetryCatalog` in the library holds this list. The tables are written from it; do not edit them by hand. Run
`WAFFLE_UPDATE_TELEMETRY=1 dotnet run --project src/Test.Automated -f net10.0 -- --suite Telemetry-Catalog` after a change.

<!-- catalog:begin -->

### Every record

| Field | Type | Unit | Level | Source | Sensitivity | Description |
|---|---|---|---|---|---|---|
| `kind` | text |  | summary | configured | normal | Kind of record. Always the first property. One of `Run`, `Phase`, `Case`, `Trial`, `Session`, `Turn`, `Request`, `Attempt`, `ToolCall`, `WorkspaceCommand`, `FileChange`, `Harness`, `HarnessEvent`, `Check`, `JudgeVote`, `PerformanceSample`, `Event`, `Scoring`. |
| `id` | text |  | summary | derived | normal | Id, unique within the run. |
| `parentId` | text |  | summary | derived | normal | Id of the parent record. Absent on the run. |
| `runId` | text |  | summary | configured | normal | Run the record belongs to. |
| `sequence` | integer |  | summary | derived | normal | Position in the run's stream of records, from 1. A gap means that a record was lost. |
| `schemaVersion` | text |  | summary | configured | normal | Version of the record format. |
| `startUtc` | time |  | summary | measured | normal | When the work started. |
| `offsetMs` | number | ms | summary | measured | normal | Start, counted from the start of the run on a clock that never goes back. |
| `durationMs` | number | ms | summary | measured | normal | Duration. Absent while the work is running and on events. |
| `status` | text |  | summary | measured | normal | How the work ended. One of `Running`, `Ok`, `Failed`, `Error`, `TimedOut`, `Canceled`, `Skipped`, `NotGraded`, `Interrupted`. |
| `caseId` | text |  | summary | derived | normal | Case the record belongs to. Absent outside a case. |
| `trial` | integer |  | summary | derived | normal | Trial the record belongs to, from 1. Absent outside a trial. |
| `missing` | map |  | summary | derived | normal | Why fields have no value, by field name. |
| `origins` | map |  | summary | derived | normal | Origins that differ from the ones in this catalog, by field name. |
| `content` | map |  | summary | derived | normal | Size in bytes and SHA-256 of each content field, by field name. They remain when the content is not kept. |

### Run

One evaluation run. Written when the run starts and again, with totals, when it ends. Recorded from level `summary`.

| Field | Type | Unit | Level | Source | Sensitivity | Description |
|---|---|---|---|---|---|---|
| `configurationHash` | text |  | summary | derived | normal | Hash of every setting that affects results. |
| `profile` | text |  | summary | configured | normal | Name of the run profile. |
| `settings` | map |  | summary | configured | normal | Resolved settings by name. |
| `settingOrigins` | map |  | summary | configured | normal | Which layer supplied each setting. |
| `seed` | integer |  | summary | configured | normal | Case generation seed. |
| `suiteVersions` | map |  | summary | configured | normal | Version of each suite, by suite id. |
| `suiteHashes` | map |  | summary | derived | normal | SHA-256 of each suite, by suite id. |
| `packVersions` | map |  | summary | configured | normal | Version of each task pack, by pack id. |
| `packHashes` | map |  | summary | derived | normal | SHA-256 of each task pack, by pack id. |
| `waffleVersion` | text |  | summary | measured | normal | Waffle version. |
| `waffleCommit` | text |  | summary | measured | normal | Commit Waffle was built from. |
| `runtime` | text |  | summary | measured | normal | .NET runtime. |
| `os` | text |  | summary | measured | normal | Operating system. |
| `cpu` | text |  | summary | measured | normal | Processor architecture and core count. |
| `processorCount` | integer | cores | summary | measured | normal | Processors available to the process. |
| `memoryBytes` | integer | bytes | summary | measured | normal | Memory available to the process. |
| `gpu` | text |  | summary | measured | normal | Graphics processors, where the operating system lists them in a file. |
| `container` | boolean |  | summary | measured | normal | Whether the run took place in a container. |
| `timeZoneOffsetMinutes` | integer | minutes | summary | measured | normal | Offset of the local time zone from UTC. |
| `executor` | text |  | summary | configured | normal | What ran the evaluation, for example library, cli, server or a runner name. |
| `commandLine` | text |  | summary | configured | private | Command line with secret values removed. |
| `labels` | map |  | summary | configured | normal | Labels given by the host. Waffle does not interpret them. |
| `access` | text |  | summary | configured | normal | How the subject is reached: api, harness, command or custom. |
| `provider` | text |  | summary | configured | normal | Provider of the subject. |
| `requestedModel` | text |  | summary | configured | normal | Model asked for. |
| `servedModel` | text |  | summary | reported | normal | Model the endpoint said it used. |
| `endpointHost` | text |  | summary | configured | endpoint | Host and port of the subject's endpoint. |
| `judgeModel` | text |  | summary | configured | normal | Judge model. |
| `judgeProvider` | text |  | summary | configured | normal | Provider of the judge. |
| `telemetryLevel` | text |  | summary | configured | normal | Capture level: summary, standard or full. |
| `captureContent` | boolean |  | summary | configured | normal | Whether content was captured. Absent when it followed the transcript setting. |
| `cases` | integer | cases | summary | derived | normal | Cases recorded. |
| `trials` | integer | trials | summary | derived | normal | Trials recorded. |
| `trialsPassed` | integer | trials | summary | derived | normal | Trials that passed every required check. |
| `trialsFailed` | integer | trials | summary | derived | normal | Trials with a failed check. |
| `trialsErrored` | integer | trials | summary | derived | normal | Trials that ended with an error or time limit. |
| `trialsSkipped` | integer | trials | summary | derived | normal | Trials that were not applicable, canceled, not graded or not run. |
| `turns` | integer | turns | summary | derived | normal | Turns played. |
| `requests` | integer | requests | summary | derived | normal | Requests to the subject. |
| `judgeRequests` | integer | requests | summary | derived | normal | Requests to the judge. |
| `attempts` | integer | attempts | summary | derived | normal | Attempts of all requests, retries included. |
| `retries` | integer | attempts | summary | derived | normal | Attempts that were repeated after a failure. |
| `toolCalls` | integer | calls | summary | derived | normal | Tool calls. |
| `checks` | integer | checks | summary | derived | normal | Checks made. |
| `checksPassed` | integer | checks | summary | derived | normal | Checks that passed. |
| `checksFailed` | integer | checks | summary | derived | normal | Checks that failed. |
| `checksNotGraded` | integer | checks | summary | derived | normal | Checks that could not be graded. |
| `judgeVotes` | integer | votes | summary | derived | normal | Judge votes. |
| `judgeInputTokens` | integer | tokens | summary | reported | normal | Input tokens used by the judge. They are not part of inputTokens. |
| `judgeOutputTokens` | integer | tokens | summary | reported | normal | Output tokens used by the judge. They are not part of outputTokens. |
| `peakConcurrency` | integer | requests | summary | measured | normal | Most requests that were open at the same time. |
| `score` | number |  | summary | derived | normal | Overall score. |
| `complete` | boolean |  | summary | derived | normal | Whether the evaluation was complete. |
| `incompleteReason` | text |  | summary | derived | normal | Why the evaluation was incomplete. |
| `telemetryComplete` | boolean |  | summary | measured | normal | Whether every record and all captured content was delivered. |
| `droppedRecords` | integer | records | summary | measured | normal | Records lost because storage could not keep up or failed. |
| `droppedContent` | integer | records | summary | measured | normal | Records that lost their content because storage could not keep up. |
| `sinkFailures` | integer | failures | summary | measured | normal | Failed deliveries, including those that worked when repeated. |
| `inputTokens` | integer | tokens | summary | reported | normal | Input tokens. |
| `outputTokens` | integer | tokens | summary | reported | normal | Output tokens. |
| `cachedInputTokens` | integer | tokens | summary | reported | normal | Input tokens read from a prompt cache. |
| `cacheWriteTokens` | integer | tokens | summary | reported | normal | Input tokens written to a prompt cache. |
| `reasoningTokens` | integer | tokens | summary | reported | normal | Tokens spent on reasoning. |
| `totalTokens` | integer | tokens | summary | derived | normal | Input and output tokens together. |
| `inputPricePerMillion` | number | USD | summary | configured | normal | Price used for a million input tokens. |
| `outputPricePerMillion` | number | USD | summary | configured | normal | Price used for a million output tokens. |
| `costUsd` | number | USD | summary | derived | normal | Cost at the prices used. |

### Phase

One step of a run. Recorded from level `summary`.

| Field | Type | Unit | Level | Source | Sensitivity | Description |
|---|---|---|---|---|---|---|
| `phase` | text |  | summary | configured | normal | Which step. One of `Load`, `Plan`, `Generate`, `Evaluate`, `Judge`, `Performance`, `Packs`, `Score`. |
| `queuedMs` | number | ms | summary | measured | normal | Time work of this phase spent waiting for a place. |
| `activeMs` | number | ms | summary | measured | normal | Time the phase was working. |
| `itemsPlanned` | integer | items | summary | measured | normal | Items to process, for example cases or trials. |
| `itemsCompleted` | integer | items | summary | measured | normal | Items processed. |
| `itemsFailed` | integer | items | summary | measured | normal | Items that failed. |
| `itemsSkipped` | integer | items | summary | measured | normal | Items left out. |
| `limitsReached` | list |  | summary | measured | normal | Names of the limits the phase reached. |

### Case

One generated case. It holds the trials of that case. Recorded from level `summary`.

| Field | Type | Unit | Level | Source | Sensitivity | Description |
|---|---|---|---|---|---|---|
| `template` | text |  | summary | configured | normal | Template the case came from. |
| `dimension` | text |  | summary | configured | normal | Dimension. |
| `subDimension` | text |  | summary | configured | normal | Sub-dimension. |
| `caseKind` | text |  | summary | configured | normal | Standard case, trap or control. One of `Standard`, `Trap`, `Control`. |
| `variant` | integer |  | summary | configured | normal | Variant number within the template. |
| `paraphrase` | integer |  | summary | configured | normal | Index of the wording used. |
| `parameters` | map |  | standard | configured | normal | Generator parameters. |
| `requirements` | list |  | summary | configured | normal | What the case needs from a subject. |
| `applicable` | boolean |  | summary | derived | normal | Whether the subject can be given the case. |
| `applicabilityReason` | text |  | summary | derived | normal | Why the case was not applicable. |
| `sessions` | integer | sessions | summary | configured | normal | Sessions in the case. |
| `turns` | integer | turns | summary | configured | normal | User turns in the case. |
| `checks` | integer | checks | summary | configured | normal | Checks in the case. |
| `graders` | list |  | summary | configured | normal | Graders used. |
| `trialsPlanned` | integer | trials | summary | configured | normal | Trials to run. |
| `promptBytes` | integer | bytes | summary | measured | normal | Size of the system prompts and user turns in UTF-8. |
| `promptTokens` | integer | tokens | summary | estimated | normal | Tokens in the system prompts and user turns, at four characters per token. |
| `generatorMs` | number | ms | summary | measured | normal | Time taken to generate the case. |
| `promptHash` | text |  | summary | derived | normal | SHA-256 of the system prompts and user turns. |
| `referenceHash` | text |  | summary | derived | normal | SHA-256 of the reference responses. |

### Trial

One attempt at a case. Recorded from level `summary`.

| Field | Type | Unit | Level | Source | Sensitivity | Description |
|---|---|---|---|---|---|---|
| `queueMs` | number | ms | summary | measured | normal | Time spent waiting for a place. |
| `setupMs` | number | ms | summary | measured | normal | Time spent preparing. |
| `modelMs` | number | ms | summary | derived | normal | Time the subject took to respond, failed attempts included. Waits inside Waffle are left out; requestWaitMs and retryWaitMs have them. |
| `toolMs` | number | ms | summary | derived | normal | Time spent in tool calls. |
| `workspaceMs` | number | ms | summary | derived | normal | Time spent in workspace commands. They run during other parts, so this is not added to them. |
| `gradingMs` | number | ms | summary | measured | normal | Time spent grading, the judge included. |
| `cleanupMs` | number | ms | summary | measured | normal | Time spent cleaning up. |
| `requestWaitMs` | number | ms | summary | derived | normal | Time requests were held back inside Waffle before they were sent: for the request rate, for a place among all requests, or for room in a budget. |
| `retryWaitMs` | number | ms | summary | derived | normal | Pauses between a failed attempt and the next one. |
| `firstOutputWaitMs` | number | ms | summary | derived | normal | Time from sending to the first output, added up over the responses that show it. Part of modelMs. |
| `generatingMs` | number | ms | summary | derived | normal | Time from the first output to the end, added up over the same responses. Part of modelMs. |
| `responseMs` | number | ms | summary | derived | normal | Time of the responses that cannot be divided, because they were not streamed, failed before any output, or came from a harness. Part of modelMs. |
| `otherMs` | number | ms | summary | derived | normal | The rest of durationMs: building requests, writing records and everything else that has no field of its own. |
| `turns` | integer | turns | summary | derived | normal | Turns played. |
| `requests` | integer | requests | summary | derived | normal | Requests to the subject. |
| `attempts` | integer | attempts | summary | derived | normal | Attempts of those requests, retries included. |
| `retries` | integer | attempts | summary | derived | normal | Attempts that were repeated after a failure. |
| `toolCalls` | integer | calls | summary | derived | normal | Tool calls. |
| `checksPassed` | integer | checks | summary | derived | normal | Checks that passed. |
| `checksFailed` | integer | checks | summary | derived | normal | Checks that failed. |
| `checksNotGraded` | integer | checks | summary | derived | normal | Checks that could not be graded. |
| `score` | number |  | summary | derived | normal | Share of required checks that passed. |
| `outcome` | text |  | summary | derived | normal | Outcome as the report states it: Graded, Error, NotApplicable or NotRun. For a pack task: Passed, Failed, CouldNotRun or NotGraded. |
| `stopReason` | text |  | summary | derived | normal | Why the trial ended early. |
| `error` | text |  | summary | measured | normal | Error message. |
| `contextStartTokens` | integer | tokens | summary | reported | normal | Input tokens of the first request. |
| `contextEndTokens` | integer | tokens | summary | reported | normal | Input tokens of the last request. |
| `contextGrowthTokens` | integer | tokens | summary | derived | normal | Input tokens of the last request less those of the first. Negative when the context shrank. |
| `inputTokens` | integer | tokens | summary | reported | normal | Input tokens. |
| `outputTokens` | integer | tokens | summary | reported | normal | Output tokens. |
| `cachedInputTokens` | integer | tokens | summary | reported | normal | Input tokens read from a prompt cache. |
| `cacheWriteTokens` | integer | tokens | summary | reported | normal | Input tokens written to a prompt cache. |
| `reasoningTokens` | integer | tokens | summary | reported | normal | Tokens spent on reasoning. |
| `totalTokens` | integer | tokens | summary | derived | normal | Input and output tokens together. |
| `inputPricePerMillion` | number | USD | summary | configured | normal | Price used for a million input tokens. |
| `outputPricePerMillion` | number | USD | summary | configured | normal | Price used for a million output tokens. |
| `costUsd` | number | USD | summary | derived | normal | Cost at the prices used. |

### Session

One conversation of a trial. Recorded from level `standard`.

| Field | Type | Unit | Level | Source | Sensitivity | Description |
|---|---|---|---|---|---|---|
| `index` | integer |  | standard | configured | normal | Zero-based position in the case. |
| `turns` | integer | turns | standard | configured | normal | User turns in the session. |
| `toolsOffered` | list |  | standard | configured | normal | Names of the tools on offer. |
| `workspaceId` | text |  | standard | measured | normal | Id of the workspace or sandbox. |
| `workspaceHost` | text |  | standard | configured | normal | Label of the computer that holds the workspace. |
| `workspacePath` | text |  | standard | measured | private | Local folder of the workspace. |
| `resumed` | boolean |  | standard | measured | normal | Whether an earlier session was continued. |
| `systemPromptBytes` | integer | bytes | standard | measured | normal | Size of the system prompt. |
| `systemPrompt` | text |  | standard | configured | content | System prompt. |

### Turn

One user message and everything the model did to answer it. Recorded from level `standard`.

| Field | Type | Unit | Level | Source | Sensitivity | Description |
|---|---|---|---|---|---|---|
| `index` | integer |  | standard | configured | normal | Zero-based position in the session. |
| `inputBytes` | integer | bytes | standard | measured | normal | Size of the user message. |
| `outputBytes` | integer | bytes | standard | measured | normal | Size of the final answer. |
| `modelMs` | number | ms | standard | derived | normal | Time the subject took to respond, waits inside Waffle left out. |
| `toolMs` | number | ms | standard | derived | normal | Time spent in tool calls. |
| `toolSteps` | integer | steps | standard | derived | normal | Rounds of tool calls. |
| `toolCalls` | integer | calls | standard | derived | normal | Tool calls. |
| `requests` | integer | requests | standard | derived | normal | Requests. |
| `iterationLimitReached` | boolean |  | standard | measured | normal | Whether the limit on tool rounds ended the turn. |
| `userText` | text |  | standard | configured | content | User message. |
| `finalText` | text |  | standard | reported | content | Final answer. |
| `inputTokens` | integer | tokens | summary | reported | normal | Input tokens. |
| `outputTokens` | integer | tokens | summary | reported | normal | Output tokens. |
| `cachedInputTokens` | integer | tokens | summary | reported | normal | Input tokens read from a prompt cache. |
| `cacheWriteTokens` | integer | tokens | summary | reported | normal | Input tokens written to a prompt cache. |
| `reasoningTokens` | integer | tokens | summary | reported | normal | Tokens spent on reasoning. |
| `totalTokens` | integer | tokens | summary | derived | normal | Input and output tokens together. |
| `inputPricePerMillion` | number | USD | summary | configured | normal | Price used for a million input tokens. |
| `outputPricePerMillion` | number | USD | summary | configured | normal | Price used for a million output tokens. |
| `costUsd` | number | USD | summary | derived | normal | Cost at the prices used. |

### Request

One logical request. Its attempts are its children. Recorded from level `standard`.

| Field | Type | Unit | Level | Source | Sensitivity | Description |
|---|---|---|---|---|---|---|
| `purpose` | text |  | standard | configured | normal | Why the request was sent. One of `Subject`, `Judge`, `Performance`, `Workspace`. |
| `provider` | text |  | standard | configured | normal | Provider. |
| `requestedModel` | text |  | standard | configured | normal | Model asked for. |
| `servedModel` | text |  | standard | reported | normal | Model the endpoint said it used. |
| `endpointHost` | text |  | standard | configured | endpoint | Host and port. |
| `temperature` | number |  | standard | configured | normal | Temperature sent. |
| `topP` | number |  | standard | configured | normal | Nucleus sampling value sent. |
| `maxTokens` | integer | tokens | standard | configured | normal | Output limit sent. |
| `reasoningEffort` | text |  | standard | configured | normal | Reasoning effort sent. |
| `samplingSeed` | integer |  | standard | configured | normal | Sampling seed sent. |
| `toolDefinitions` | integer | tools | standard | configured | normal | Tools described in the request. |
| `toolDefinitionBytes` | integer | bytes | standard | measured | normal | Size of the tool names, descriptions and schemas. |
| `messages` | integer | messages | standard | measured | normal | Messages in the conversation so far, without the system prompt. |
| `estimatedInputTokens` | integer | tokens | standard | estimated | normal | Input tokens at four characters per token. |
| `streamingMode` | text |  | standard | configured | normal | Whether streaming was asked for. One of `Off`, `Auto`, `On`. |
| `attemptTimeoutSeconds` | integer | seconds | standard | configured | normal | Limit for one attempt. |
| `firstOutputTimeoutSeconds` | integer | seconds | standard | configured | normal | Limit for the first output. |
| `idleTimeoutSeconds` | integer | seconds | standard | configured | normal | Limit for silence in a stream. |
| `attempts` | integer | attempts | standard | derived | normal | Attempts made. |
| `retries` | integer | attempts | standard | derived | normal | Attempts that were repeated after a failure. |
| `finishReason` | text |  | standard | reported | normal | Finish reason of the last attempt. |
| `refusedBy` | text |  | standard | measured | normal | What kept the request from being sent: maxTokens, maxCostUsd, maxRequests, tokenBudget or limiter. |
| `requestBody` | text |  | full | configured | content | Request body. Attempts that sent the same body refer to this one. |
| `inputTokens` | integer | tokens | summary | reported | normal | Input tokens. |
| `outputTokens` | integer | tokens | summary | reported | normal | Output tokens. |
| `cachedInputTokens` | integer | tokens | summary | reported | normal | Input tokens read from a prompt cache. |
| `cacheWriteTokens` | integer | tokens | summary | reported | normal | Input tokens written to a prompt cache. |
| `reasoningTokens` | integer | tokens | summary | reported | normal | Tokens spent on reasoning. |
| `totalTokens` | integer | tokens | summary | derived | normal | Input and output tokens together. |
| `inputPricePerMillion` | number | USD | summary | configured | normal | Price used for a million input tokens. |
| `outputPricePerMillion` | number | USD | summary | configured | normal | Price used for a million output tokens. |
| `costUsd` | number | USD | summary | derived | normal | Cost at the prices used. |

### Attempt

One attempt to send a request. Offsets count from the moment it was sent. Recorded from level `standard`.

| Field | Type | Unit | Level | Source | Sensitivity | Description |
|---|---|---|---|---|---|---|
| `number` | integer |  | standard | measured | normal | Attempt number, from 1. |
| `sentUtc` | time |  | standard | measured | normal | When the request was sent. |
| `limiterWaitMs` | number | ms | standard | measured | normal | Wait for the shared concurrency limit and for room in a budget before sending. |
| `rateLimitWaitMs` | number | ms | standard | measured | normal | Wait for the request rate limit before sending. |
| `endpointHost` | text |  | standard | configured | endpoint | Host and port. |
| `connectionReused` | boolean |  | standard | measured | normal | Whether an open connection was used. |
| `dnsMs` | number | ms | standard | measured | normal | Name lookup time. |
| `connectMs` | number | ms | standard | measured | normal | TCP connect time. |
| `tlsMs` | number | ms | standard | measured | normal | TLS handshake time. |
| `headersMs` | number | ms | standard | measured | normal | Time to the response headers. |
| `firstByteMs` | number | ms | standard | measured | normal | Time to the first byte of the body. |
| `firstReasoningMs` | number | ms | standard | measured | normal | Time to the first reasoning. |
| `firstTextMs` | number | ms | standard | measured | normal | Time to the first answer text. |
| `firstToolCallMs` | number | ms | standard | measured | normal | Time to the first part of a tool call. |
| `firstOutputMs` | number | ms | standard | measured | normal | Time to first output of any kind. Waffle cannot see how the provider spent it. |
| `lastOutputMs` | number | ms | standard | measured | normal | Time to the last output. |
| `totalMs` | number | ms | standard | measured | normal | Time to the end of the response or to the failure. |
| `gapMedianMs` | number | ms | standard | measured | normal | Median time between two parts of the output. |
| `gapP95Ms` | number | ms | standard | measured | normal | 95th percentile of the time between two parts. |
| `gapMaxMs` | number | ms | standard | measured | normal | Longest time between two parts. |
| `chunks` | integer | parts | standard | measured | normal | Parts of the stream that carried output. |
| `outputTokensPerSecond` | number | tokens/s | standard | derived | normal | Output tokens after the first output, per second. |
| `endToEndTokensPerSecond` | number | tokens/s | standard | derived | normal | Output tokens over the whole attempt, per second. |
| `requestBytes` | integer | bytes | standard | measured | normal | Size of the request body. |
| `responseBytes` | integer | bytes | standard | measured | normal | Size of the response body after decompression. |
| `httpVersion` | text |  | standard | measured | normal | HTTP version of the response. |
| `statusCode` | integer |  | standard | reported | normal | HTTP status. |
| `streamRequested` | boolean |  | standard | configured | normal | Whether this attempt asked for a stream. |
| `streamed` | boolean |  | standard | measured | normal | Whether the response was streamed. |
| `streamRefused` | boolean |  | standard | measured | normal | Whether the endpoint refused streaming, so the request was sent again without it. |
| `responseHeaders` | map |  | standard | reported | normal | Response headers from a fixed list. |
| `rateLimitHeaders` | map |  | standard | reported | normal | Rate limit headers. |
| `providerRequestId` | text |  | standard | reported | normal | The provider's id for the request. |
| `servedModel` | text |  | standard | reported | normal | Model the endpoint said it used. |
| `finishReason` | text |  | standard | reported | normal | Finish reason. |
| `malformedToolCalls` | integer | calls | standard | measured | normal | Tool calls in the response that could not be read. |
| `errorClass` | text |  | standard | measured | normal | Kind of failure. One of `Unknown`, `Timeout`, `FirstOutputTimeout`, `IdleTimeout`, `Connection`, `HttpStatus`, `MalformedResponse`, `StreamError`, `StreamIncomplete`, `ToolsUnsupported`. |
| `error` | text |  | standard | measured | normal | Error message. |
| `transient` | boolean |  | standard | derived | normal | Whether the failure was worth a retry. |
| `retryDecision` | text |  | standard | measured | normal | What was done after the attempt. One of `None`, `Retried`, `Exhausted`, `NotRetryable`, `Canceled`. |
| `retryDelayMs` | number | ms | standard | measured | normal | Wait before the next attempt. |
| `retryAfterMs` | number | ms | standard | reported | normal | Wait the endpoint asked for. |
| `parts` | objects |  | full | measured | normal | Time, kind and size of each part of the stream. |
| `requestBody` | text |  | full | configured | content | Request body, when it differs from the one on the request. |
| `responseBody` | text |  | full | reported | content | Response body. A stream is given as the equivalent complete response. |
| `reasoning` | text |  | full | reported | content | Reasoning text the provider returned. |
| `inputTokens` | integer | tokens | summary | reported | normal | Input tokens. |
| `outputTokens` | integer | tokens | summary | reported | normal | Output tokens. |
| `cachedInputTokens` | integer | tokens | summary | reported | normal | Input tokens read from a prompt cache. |
| `cacheWriteTokens` | integer | tokens | summary | reported | normal | Input tokens written to a prompt cache. |
| `reasoningTokens` | integer | tokens | summary | reported | normal | Tokens spent on reasoning. |
| `totalTokens` | integer | tokens | summary | derived | normal | Input and output tokens together. |
| `inputPricePerMillion` | number | USD | summary | configured | normal | Price used for a million input tokens. |
| `outputPricePerMillion` | number | USD | summary | configured | normal | Price used for a million output tokens. |
| `costUsd` | number | USD | summary | derived | normal | Cost at the prices used. |

### ToolCall

One tool call and its result. Recorded from level `standard`.

| Field | Type | Unit | Level | Source | Sensitivity | Description |
|---|---|---|---|---|---|---|
| `name` | text |  | standard | reported | normal | Tool. |
| `callId` | text |  | standard | reported | normal | Id the model gave the call. |
| `step` | integer |  | standard | derived | normal | Zero-based round of tool calls within the turn. |
| `argumentsBytes` | integer | bytes | standard | measured | normal | Size of the arguments. |
| `argumentParseMs` | number | ms | standard | measured | normal | Time taken to read the arguments. |
| `valid` | boolean |  | standard | derived | normal | Whether the tool exists and its arguments could be read. |
| `resultBytes` | integer | bytes | standard | measured | normal | Size of the result. |
| `isError` | boolean |  | standard | measured | normal | Whether the tool reported an error. |
| `exitCode` | integer |  | standard | measured | normal | Exit code of tools that behave like commands. |
| `repeatedCalls` | integer | calls | standard | derived | normal | Earlier calls in this trial with the same tool and arguments. |
| `arguments` | text |  | standard | reported | content | Arguments as the model sent them. |
| `result` | text |  | standard | measured | content | Result given to the model. |

### WorkspaceCommand

One command run in a workspace. Recorded from level `standard`.

| Field | Type | Unit | Level | Source | Sensitivity | Description |
|---|---|---|---|---|---|---|
| `executable` | text |  | standard | configured | normal | Executable. |
| `arguments` | list |  | standard | configured | content | Arguments. |
| `workingDirectory` | text |  | standard | configured | private | Working folder. |
| `environmentNames` | list |  | standard | configured | normal | Names of the environment variables that were set. Values are never recorded. |
| `exitCode` | integer |  | standard | measured | normal | Exit code. |
| `cpuMs` | number | ms | standard | measured | normal | Processor time used, sampled while the command runs. |
| `peakMemoryBytes` | integer | bytes | standard | measured | normal | Most memory used, sampled while the command runs. |
| `timeoutSeconds` | integer | seconds | standard | configured | normal | Time limit. |
| `timedOut` | boolean |  | standard | measured | normal | Whether the time limit stopped the command. |
| `stdoutBytes` | integer | bytes | standard | measured | normal | Size of standard output. |
| `stderrBytes` | integer | bytes | standard | measured | normal | Size of standard error. |
| `stdoutTruncated` | boolean |  | standard | measured | normal | Whether standard output was cut. |
| `stderrTruncated` | boolean |  | standard | measured | normal | Whether standard error was cut. |
| `output` | objects |  | full | measured | normal | Time, stream and size of each piece of output. |
| `stdout` | text |  | full | measured | content | Standard output. |
| `stderr` | text |  | full | measured | content | Standard error. |

### FileChange

One file that was created, changed or deleted. Recorded from level `full`.

| Field | Type | Unit | Level | Source | Sensitivity | Description |
|---|---|---|---|---|---|---|
| `path` | text |  | full | measured | normal | Path within the workspace. |
| `operation` | text |  | full | derived | normal | What happened to the file. One of `Created`, `Modified`, `Deleted`. |
| `bytesBefore` | integer | bytes | full | measured | normal | Size before. |
| `bytesAfter` | integer | bytes | full | measured | normal | Size after. |
| `hashBefore` | text |  | full | derived | normal | SHA-256 before. |
| `hashAfter` | text |  | full | derived | normal | SHA-256 after. |
| `binary` | boolean |  | full | derived | normal | Whether either version is not text. |
| `linesBefore` | integer | lines | full | measured | normal | Lines before. |
| `linesAfter` | integer | lines | full | measured | normal | Lines after. |
| `linesAdded` | integer | lines | full | derived | normal | Lines added. |
| `linesRemoved` | integer | lines | full | derived | normal | Lines removed. |
| `byteOrderMarkBefore` | boolean |  | full | measured | normal | Whether the file began with a byte order mark before. |
| `byteOrderMarkAfter` | boolean |  | full | measured | normal | Whether the file begins with a byte order mark after. |
| `lineEndingsBefore` | text |  | full | measured | normal | Line endings before. One of `None`, `Lf`, `CrLf`, `Cr`, `Mixed`. |
| `lineEndingsAfter` | text |  | full | measured | normal | Line endings after. One of `None`, `Lf`, `CrLf`, `Cr`, `Mixed`. |
| `diff` | text |  | full | derived | content | Changed lines, each after a minus or plus sign. |

### Harness

One episode of an agent harness. Recorded from level `standard`.

| Field | Type | Unit | Level | Source | Sensitivity | Description |
|---|---|---|---|---|---|---|
| `adapter` | text |  | standard | configured | normal | Harness adapter. |
| `version` | text |  | standard | reported | normal | Harness version. |
| `sessionId` | text |  | standard | reported | normal | The harness's id for its session. |
| `servedModel` | text |  | standard | reported | normal | Model the harness said it used. |
| `resumed` | boolean |  | standard | configured | normal | Whether the harness continued an earlier episode. |
| `processStartedUtc` | time |  | standard | measured | normal | When the process was started. |
| `processStartMs` | number | ms | standard | measured | normal | Time taken to start the process. |
| `firstEventMs` | number | ms | standard | measured | normal | Time from the start of the process to its first event. |
| `events` | integer | events | standard | derived | normal | Events recorded. |
| `reportedTurns` | integer | turns | standard | reported | normal | Turns the harness reported. |
| `reportedToolCalls` | integer | calls | standard | reported | normal | Tool calls the harness reported. |
| `exitCode` | integer |  | standard | measured | normal | Exit code. |
| `timedOut` | boolean |  | standard | measured | normal | Whether the time limit stopped the harness. |
| `error` | text |  | standard | measured | normal | Error message. |
| `finalMessage` | text |  | standard | reported | content | Final message. |
| `prompt` | text |  | full | configured | content | Prompt given to the harness. |
| `stderr` | text |  | full | measured | content | Standard error. |
| `inputTokens` | integer | tokens | summary | reported | normal | Input tokens. |
| `outputTokens` | integer | tokens | summary | reported | normal | Output tokens. |
| `cachedInputTokens` | integer | tokens | summary | reported | normal | Input tokens read from a prompt cache. |
| `cacheWriteTokens` | integer | tokens | summary | reported | normal | Input tokens written to a prompt cache. |
| `reasoningTokens` | integer | tokens | summary | reported | normal | Tokens spent on reasoning. |
| `totalTokens` | integer | tokens | summary | derived | normal | Input and output tokens together. |
| `inputPricePerMillion` | number | USD | summary | configured | normal | Price used for a million input tokens. |
| `outputPricePerMillion` | number | USD | summary | configured | normal | Price used for a million output tokens. |
| `costUsd` | number | USD | summary | derived | normal | Cost at the prices used. |

### HarnessEvent

One event from a harness's output stream. Recorded from level `full`.

| Field | Type | Unit | Level | Source | Sensitivity | Description |
|---|---|---|---|---|---|---|
| `index` | integer |  | full | derived | normal | Zero-based position in the stream. |
| `type` | text |  | full | reported | normal | Event type as the harness names it. |
| `eventOffsetMs` | number | ms | full | measured | normal | Time since the process was started. |
| `toolName` | text |  | full | reported | normal | Tool the event is about. |
| `bytes` | integer | bytes | full | measured | normal | Size of the event. |
| `body` | text |  | full | reported | content | Event as the harness wrote it. |

### Check

One check of one trial. Recorded from level `standard`.

| Field | Type | Unit | Level | Source | Sensitivity | Description |
|---|---|---|---|---|---|---|
| `checkId` | text |  | standard | configured | normal | Check. |
| `grader` | text |  | standard | configured | normal | Grader. |
| `group` | text |  | standard | configured | normal | Group the check belongs to. |
| `required` | boolean |  | standard | configured | normal | Whether the check counts toward the score. |
| `outcome` | text |  | standard | measured | normal | Result of the check. One of `Passed`, `Failed`, `NotGraded`. |
| `judged` | boolean |  | standard | measured | normal | Whether a judge decided the check. |
| `checksInCall` | integer | checks | standard | measured | normal | Checks graded in the same call. They share its duration. |
| `votes` | integer | votes | standard | derived | normal | Judge votes. |
| `agreement` | number |  | standard | derived | normal | Share of votes that agree with the result. |
| `statedConfidence` | number |  | standard | reported | normal | Confidence the model stated, for calibration checks. |
| `answered` | boolean |  | standard | derived | normal | False when the model said it did not know, for calibration checks. |
| `matchedPositions` | objects |  | standard | derived | normal | Where the evidence occurs in the graded text. |
| `definition` | text |  | standard | configured | content | Definition of the check as JSON. |
| `expected` | text |  | standard | configured | content | Expected value. |
| `observed` | text |  | standard | measured | content | Value found in the response. |
| `evidence` | text |  | standard | measured | content | Evidence for the result. |

### JudgeVote

One verdict of a judge. Recorded from level `standard`.

| Field | Type | Unit | Level | Source | Sensitivity | Description |
|---|---|---|---|---|---|---|
| `vote` | integer |  | standard | measured | normal | Vote number, from 1. |
| `judgeModel` | text |  | standard | configured | normal | Judge model. |
| `judgeProvider` | text |  | standard | configured | normal | Provider of the judge. |
| `judgeKappa` | number |  | standard | configured | normal | Agreement of the judge with human labels, as Cohen's kappa. |
| `rubricVersion` | text |  | standard | configured | normal | Version of the judge prompt. |
| `passed` | boolean |  | standard | reported | normal | Verdict. |
| `agreesWithResult` | boolean |  | standard | derived | normal | Whether the vote matches the final result of the check. |
| `attempts` | integer | attempts | standard | measured | normal | Replies asked for. |
| `parseFailures` | integer | replies | standard | measured | normal | Replies without a readable verdict. |
| `error` | text |  | standard | measured | normal | Why there was no verdict. |
| `rubric` | text |  | standard | configured | content | Criterion. |
| `evidence` | text |  | standard | reported | content | Evidence the judge gave. |
| `rawReply` | text |  | standard | reported | content | Reply as the judge wrote it. |
| `prompt` | text |  | full | configured | content | Prompt given to the judge. |

### PerformanceSample

One measured request of a performance probe. It has every field of an attempt. Recorded from level `summary`.

| Field | Type | Unit | Level | Source | Sensitivity | Description |
|---|---|---|---|---|---|---|
| `number` | integer |  | standard | measured | normal | Attempt number, from 1. |
| `sentUtc` | time |  | standard | measured | normal | When the request was sent. |
| `limiterWaitMs` | number | ms | standard | measured | normal | Wait for the shared concurrency limit and for room in a budget before sending. |
| `rateLimitWaitMs` | number | ms | standard | measured | normal | Wait for the request rate limit before sending. |
| `endpointHost` | text |  | standard | configured | endpoint | Host and port. |
| `connectionReused` | boolean |  | standard | measured | normal | Whether an open connection was used. |
| `dnsMs` | number | ms | standard | measured | normal | Name lookup time. |
| `connectMs` | number | ms | standard | measured | normal | TCP connect time. |
| `tlsMs` | number | ms | standard | measured | normal | TLS handshake time. |
| `headersMs` | number | ms | standard | measured | normal | Time to the response headers. |
| `firstByteMs` | number | ms | standard | measured | normal | Time to the first byte of the body. |
| `firstReasoningMs` | number | ms | standard | measured | normal | Time to the first reasoning. |
| `firstTextMs` | number | ms | standard | measured | normal | Time to the first answer text. |
| `firstToolCallMs` | number | ms | standard | measured | normal | Time to the first part of a tool call. |
| `firstOutputMs` | number | ms | standard | measured | normal | Time to first output of any kind. Waffle cannot see how the provider spent it. |
| `lastOutputMs` | number | ms | standard | measured | normal | Time to the last output. |
| `totalMs` | number | ms | standard | measured | normal | Time to the end of the response or to the failure. |
| `gapMedianMs` | number | ms | standard | measured | normal | Median time between two parts of the output. |
| `gapP95Ms` | number | ms | standard | measured | normal | 95th percentile of the time between two parts. |
| `gapMaxMs` | number | ms | standard | measured | normal | Longest time between two parts. |
| `chunks` | integer | parts | standard | measured | normal | Parts of the stream that carried output. |
| `outputTokensPerSecond` | number | tokens/s | standard | derived | normal | Output tokens after the first output, per second. |
| `endToEndTokensPerSecond` | number | tokens/s | standard | derived | normal | Output tokens over the whole attempt, per second. |
| `requestBytes` | integer | bytes | standard | measured | normal | Size of the request body. |
| `responseBytes` | integer | bytes | standard | measured | normal | Size of the response body after decompression. |
| `httpVersion` | text |  | standard | measured | normal | HTTP version of the response. |
| `statusCode` | integer |  | standard | reported | normal | HTTP status. |
| `streamRequested` | boolean |  | standard | configured | normal | Whether this attempt asked for a stream. |
| `streamed` | boolean |  | standard | measured | normal | Whether the response was streamed. |
| `streamRefused` | boolean |  | standard | measured | normal | Whether the endpoint refused streaming, so the request was sent again without it. |
| `responseHeaders` | map |  | standard | reported | normal | Response headers from a fixed list. |
| `rateLimitHeaders` | map |  | standard | reported | normal | Rate limit headers. |
| `providerRequestId` | text |  | standard | reported | normal | The provider's id for the request. |
| `servedModel` | text |  | standard | reported | normal | Model the endpoint said it used. |
| `finishReason` | text |  | standard | reported | normal | Finish reason. |
| `malformedToolCalls` | integer | calls | standard | measured | normal | Tool calls in the response that could not be read. |
| `errorClass` | text |  | standard | measured | normal | Kind of failure. One of `Unknown`, `Timeout`, `FirstOutputTimeout`, `IdleTimeout`, `Connection`, `HttpStatus`, `MalformedResponse`, `StreamError`, `StreamIncomplete`, `ToolsUnsupported`. |
| `error` | text |  | standard | measured | normal | Error message. |
| `transient` | boolean |  | standard | derived | normal | Whether the failure was worth a retry. |
| `retryDecision` | text |  | standard | measured | normal | What was done after the attempt. One of `None`, `Retried`, `Exhausted`, `NotRetryable`, `Canceled`. |
| `retryDelayMs` | number | ms | standard | measured | normal | Wait before the next attempt. |
| `retryAfterMs` | number | ms | standard | reported | normal | Wait the endpoint asked for. |
| `parts` | objects |  | full | measured | normal | Time, kind and size of each part of the stream. |
| `requestBody` | text |  | full | configured | content | Request body, when it differs from the one on the request. |
| `responseBody` | text |  | full | reported | content | Response body. A stream is given as the equivalent complete response. |
| `reasoning` | text |  | full | reported | content | Reasoning text the provider returned. |
| `inputTokens` | integer | tokens | summary | reported | normal | Input tokens. |
| `outputTokens` | integer | tokens | summary | reported | normal | Output tokens. |
| `cachedInputTokens` | integer | tokens | summary | reported | normal | Input tokens read from a prompt cache. |
| `cacheWriteTokens` | integer | tokens | summary | reported | normal | Input tokens written to a prompt cache. |
| `reasoningTokens` | integer | tokens | summary | reported | normal | Tokens spent on reasoning. |
| `totalTokens` | integer | tokens | summary | derived | normal | Input and output tokens together. |
| `inputPricePerMillion` | number | USD | summary | configured | normal | Price used for a million input tokens. |
| `outputPricePerMillion` | number | USD | summary | configured | normal | Price used for a million output tokens. |
| `costUsd` | number | USD | summary | derived | normal | Cost at the prices used. |
| `probe` | text |  | summary | configured | normal | Probe. |
| `workload` | text |  | summary | configured | normal | Workload. |
| `repetition` | integer |  | summary | measured | normal | Repetition, from 1. |
| `warmup` | boolean |  | summary | configured | normal | Whether the sample is a warm-up, which is left out of the statistics. |
| `targetInputTokens` | integer | tokens | summary | configured | normal | Input size asked for. |
| `actualInputTokens` | integer | tokens | summary | reported | normal | Input size sent. |
| `targetOutputTokens` | integer | tokens | summary | configured | normal | Output size asked for. |
| `concurrency` | integer | requests | summary | configured | normal | Requests sent at the same time. |
| `exclusive` | boolean |  | summary | reported | normal | Whether the concurrency limiter kept other work off the host. False when it was asked to and could not. |

### Event

Something that happened at a point in time. Recorded from level `summary`.

| Field | Type | Unit | Level | Source | Sensitivity | Description |
|---|---|---|---|---|---|---|
| `eventType` | text |  | summary | measured | normal | What happened. One of `Retry`, `Limit`, `Pause`, `Warning`, `Error`, `LinkLost`, `Resumed`. |
| `message` | text |  | summary | measured | normal | Description. |
| `limit` | text |  | summary | measured | normal | Name of the limit that was reached. |
| `delayMs` | number | ms | summary | measured | normal | Wait that followed. |
| `attributes` | map |  | summary | measured | normal | Further details. |

### Scoring

How one score was reached: the whole run, a dimension or a sub-dimension. Recorded from level `summary`.

| Field | Type | Unit | Level | Source | Sensitivity | Description |
|---|---|---|---|---|---|---|
| `scope` | text |  | summary | configured | normal | overall, dimension or subDimension. |
| `target` | text |  | summary | configured | normal | Id of the dimension or sub-dimension. |
| `score` | number |  | summary | derived | normal | Score. |
| `weight` | number |  | summary | configured | normal | Weight in the overall score. |
| `low` | number |  | summary | derived | normal | Lower bound of the interval. |
| `high` | number |  | summary | derived | normal | Upper bound of the interval. |
| `halfWidth` | number |  | summary | derived | normal | Half the width of the interval. |
| `intervalMethod` | text |  | summary | configured | normal | How the interval was calculated. |
| `inputs` | map |  | summary | configured | normal | Settings and numbers the score was calculated from. |
| `cases` | integer | cases | summary | derived | normal | Cases counted. |
| `trials` | integer | trials | summary | derived | normal | Trials counted. |
| `errorTrials` | integer | trials | summary | derived | normal | Trials that ended with an error. |
| `notApplicable` | integer | cases | summary | derived | normal | Cases that were not applicable. |
| `deterministicChecks` | integer | checks | summary | derived | normal | Checks decided without a judge. |
| `judgedChecks` | integer | checks | summary | derived | normal | Checks decided by a judge. |
| `trapScore` | number |  | summary | derived | normal | Score on trap cases. |
| `controlScore` | number |  | summary | derived | normal | Score on control cases. |
| `metrics` | map |  | summary | derived | normal | Further numbers, by name. |
| `confidence` | text |  | summary | derived | normal | Confidence label. One of `High`, `Medium`, `Low`, `Insufficient`. |
| `confidenceRules` | list |  | summary | derived | normal | Rules that kept the label from being higher. |
| `excludedCases` | map |  | summary | derived | normal | Cases left out of the score and why, by case id. |

<!-- catalog:end -->
