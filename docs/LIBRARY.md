# Library

The `Waffle.Eval` package is the library behind the `waffle` tool and the server. It can plan, run, resume, compare and
replay evaluations, validate suites, calibrate a judge, measure [performance](PERFORMANCE.md#library) and run
[task packs](PACKS.md#in-code). To add it to an application that has its own HTTP client, limits or storage, start with
[EMBEDDING.md](EMBEDDING.md). It targets net8.0 and net10.0, is AOT compatible and
trimmable, and writes nothing to the console.

```bash
dotnet add package Waffle.Eval
```

Every example on this page compiles against the library as it is in this repository. They follow the repository's
code style: usings inside the namespace, no `var`, and `ConfigureAwait(false)` on every await.

## Contents

1. [Quick start](#quick-start)
2. [The request](#the-request)
3. [Planning](#planning)
4. [Run profiles, limits and journals](#run-profiles-limits-and-journals)
5. [Running, progress and events](#running-progress-and-events)
6. [Reading the report](#reading-the-report)
7. [Report writers](#report-writers)
8. [Comparing, replaying, validating and calibrating](#comparing-replaying-validating-and-calibrating)
9. [Built-in subjects](#built-in-subjects)
10. [Extension points](#extension-points)
11. [Thread safety](#thread-safety)
12. [Exceptions](#exceptions)

## Quick start

Run the `quick` preset without `grounding` against a model served by Ollama, print each dimension, and write both
reports.

```csharp
namespace Example
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    internal static class QuickStart
    {
        internal static async Task<int> RunAsync()
        {
            ApiSubjectOptions subjectOptions = new ApiSubjectOptions
            {
                Provider = ApiProviderEnum.OpenAi,
                Endpoint = new Uri("http://127.0.0.1:11434/v1"),
                Model = "qwen3:8b",
                ApiKey = Environment.GetEnvironmentVariable("OLLAMA_KEY"),
                ApiKeySource = "env:OLLAMA_KEY"
            };

            using (ISubject subject = new OpenAiCompatibleSubject(subjectOptions))
            using (CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromHours(1)))
            {
                EvaluationRequest request = new EvaluationRequest
                {
                    Subject = subject,
                    Dimensions = new List<string> { "quick", "-grounding" },
                    Trials = 3,
                    Seed = 1234,
                    Transcripts = TranscriptRetentionEnum.All
                };

                WaffleEvaluator evaluator = new WaffleEvaluator();
                evaluator.Events.Retry = e => Console.Error.WriteLine("retry: " + e.Message);
                evaluator.Events.Error = e => Console.Error.WriteLine("error in " + e.CaseId + ": " + e.Message);

                EvaluationPlan plan = await evaluator.PlanAsync(request, cts.Token).ConfigureAwait(false);
                Console.Error.WriteLine(plan.ApplicableCases + " cases, about " + plan.EstimatedRequests + " requests");

                Progress<EvaluationProgress> progress = new Progress<EvaluationProgress>(p =>
                    Console.Error.WriteLine(p.Phase + " " + p.CompletedTrials + "/" + p.TotalTrials));
                EvaluationReport report = await evaluator.RunAsync(request, progress, cts.Token).ConfigureAwait(false);

                foreach (DimensionResult d in report.Dimensions)
                {
                    Console.WriteLine(d.Id + ": " + d.Score + " [" + d.Low + ", " + d.High + "] "
                        + d.Cases + " cases, " + d.Confidence.Label);
                }

                DimensionResult? output = report.Dimensions.FirstOrDefault(d => d.Id == "output");
                if (output != null && output.Score < 0.8) Console.WriteLine("output is below 0.8");

                string baseName = ReportFileNames.BaseName(report.StartedUtc, report.Subject.Model, report.Settings.Label);
                await JsonReportWriter.WriteFileAsync(report, baseName + ".json", cts.Token).ConfigureAwait(false);
                await File.WriteAllTextAsync(baseName + ".md", MarkdownReportWriter.Render(report), cts.Token).ConfigureAwait(false);
                return report.Complete ? 0 : 3;
            }
        }
    }
}
```

`WaffleEvaluator` is the entry point. `EvaluationRequest` says what to run. `RunAsync` returns an `EvaluationReport`,
the same object the CLI serializes to JSON.

## The request

`EvaluationRequest` holds everything a run needs. `RunAsync` and `PlanAsync` validate it before anything is sent and
throw `WaffleConfigurationException` when a value is out of range.

| Property | Default | Meaning |
|---|---|---|
| `Subject` | required for `RunAsync` | The model under test (`ISubject`). |
| `Judge` | null | Judge for rubric checks (`IJudge`). Without one, rubric checks are not graded. |
| `Dimensions` | `quick` | Presets, dimensions, sub-dimensions and template ids. A leading `-` excludes. Applied in order. |
| `Targets` | 60 per dimension | `CaseTargets`: `MinPerDimension` and `MinPerSubDimension` distinct applicable cases. `CaseTargets.ForDepth("quick" / "standard" / "thorough")` gives 40, 60 or 120 (and 30 per sub-dimension). See [SCORING.md](SCORING.md#case-targets). |
| `Variants` | null | A fixed number of variants per template (1 to 50) instead of `Targets`; repeated cases are kept. |
| `Trials` | 3 | Trials per case, 1 to 50. `CaseTargets.TrialsForDepth` gives 1, 3 or 5. |
| `Seed` | null | Seed for every random choice. Null draws one; the report records it. |
| `Sampling` | provider defaults | `Temperature`, `TopP`, `MaxTokens`, `ReasoningEffort`, `Seed`, sent with every request. |
| `ToolMode` | `Auto` | `Auto`, `Native` or `Off`. `Off` makes tool cases not applicable. |
| `MaxContextTokens` | 32768 | Upper bound for long-context cases, 1024 to 2000000. |
| `Concurrency` | 4 | Trials in flight, 1 to 64. |
| `RequestsPerMinute` | null | Rate cap. |
| `MaxRetries`, `RetryBaseDelayMs` | 4, 1000 | Retries for transient errors, and the base of the exponential backoff. |
| `MaxToolIterations` | 12 | Tool loop limit per turn, 1 to 100. |
| `MaxErrorRate` | 0.05 | Above this share of errored trials the report is marked incomplete. |
| `StopAfterIdenticalErrors` | 5 | Stop early when this many trials in a row fail with the same error before any trial succeeds. 0 never stops early. |
| `MaxTokensTotal`, `MaxCostUsd`, `Pricing` | none | Budgets, checked before each request. `MaxCostUsd` needs `Pricing`. A request without room waits for those in flight; when none is left the run stops cleanly and the report is marked incomplete. See [Budgets](#budgets). |
| `SuiteDirectories` | empty | Extra suite folders. |
| `SuiteSources` | empty | Extra suites implemented in code (`ISuiteSource`). |
| `IncludeBuiltInSuites` | true | Load the suites embedded in the library. |
| `Transcripts` | `Failed` | `None`, `Failed` or `All`. `ReplayAsync` needs `All`. |
| `RedactEndpoint` | false | Replace the endpoint host with `***` in the report. |
| `Label` | null | Run label, recorded in the report and used in file names. |
| `CommandLine` | null | Command line for the provenance section. Redact it yourself first (`ReportRedactor.RedactCommandLine`). |
| `SecretValues` | empty | Secret values (keys, header values) the run should keep out of the report. |
| `KeepSandboxes`, `SandboxRoot` | false, system temp | Harness sandboxes: keep them after the run, and the folder they are created under. |
| `Profile` | null | A run profile, see [below](#run-profiles-limits-and-journals). |
| `Judges` | empty | Judges by name, for profiles that choose one per dimension, sub-dimension or template. |
| `Votes`, `VotePolicy` | 1, `majority` | Votes per judged check (odd, 1 to 15), and `majority` or `unanimous`. |
| `Streaming` | off | `StreamingModeEnum`: `Off`, `On` or `Auto`. |
| `AttemptTimeoutSeconds`, `FirstOutputTimeoutSeconds`, `IdleTimeoutSeconds` | null | Time limits of one request, for the subject and the judge. |
| `TrialTimeoutSeconds`, `OnTrialTimeout` | null, `error` | Time limit of a trial, and whether reaching it is an `error` or a `fail`. |
| `StepTimeoutSeconds`, `RunTimeoutSeconds` | null | When reached, the run stops and is marked incomplete. |
| `MaxRequests` | null | Request budget, retries included. |
| `LimitsIncludeJudge` | null | Whether `MaxTokensTotal`, `MaxCostUsd`, `MaxRequests` and the limits of the profile count the judge. Null: what the profile says, else true. |
| `PauseBetweenTrialsMs` | 0 | Pause before a trial's place goes to the next. |
| `Limiter`, `LimiterScope` | null, `Request` | `IConcurrencyLimiter` shared by runs in the same host, and whether a lease covers one request or the whole run. |
| `TokenBudget` | null | `ITokenBudget` shared by several evaluators, see [Budgets](#budgets). |
| `Journal` | null | `IRunJournal` that makes the run resumable. |
| `Telemetry`, `TelemetrySink` | null | What to record and where the records go (`ITelemetrySink`). Without a sink nothing is recorded. See [Telemetry](TELEMETRY.md#use-from-net). |
| `Performance` | null | `PerformanceRequest` for the `performance` step of the profile. Its subject, prices, labels and limiter default to those of the run. |
| `Packs` | null | `PackStepRequest` for the `packs` step: packs, tasks, agent, workspaces, `Limits` in place of those of the profile, and `AllowCommands`, which is false by default. |
| `LimitsCoverSteps` | false | Whether `MaxTokensTotal`, `MaxCostUsd` and `MaxRequests` hold for the whole run: the steps then get what the cases left over, and a step with nothing left does not run. Otherwise each step has limits of its own. |
| `SkippedSteps` | empty | Reasons, by step, when your application leaves out a step that the profile turns on. The report gives the reason in a warning. |
| `RunId`, `Labels` | drawn, empty | An id of your own, and names and values for the report. |
| `Scoring` | defaults | Scoring thresholds such as `BootstrapResamples` and `CapacityThreshold`. See [SCORING.md](SCORING.md). |

The `performance` and `packs` steps run after the cases are scored, and only when the profile turns them on. Their results are in
`report.Performance` and `report.Packs` and never change a score. If a step fails or is canceled, the report keeps the results
of the cases and has a warning. A journal keeps the result of a complete `performance` step, so `ResumeAsync` does not
measure again, unless it repeats trials that ended with an error. A measurement that was stopped starts over, and what it had
used still counts toward the limits. The `packs` step always runs from its start, after the remaining trials.

## Planning

`PlanAsync` loads the suites, generates the cases and checks each one against the subject, without sending a prompt.
A subject that is an `IContextWindowSource` is asked for its context window, but does not load the model for it.
It is what `waffle run --dry-run` prints. `Subject` may be null, in which case every case counts as applicable.

| `EvaluationPlan` member | Meaning |
|---|---|
| `Seed` | The seed in effect (drawn when the request had none). |
| `Dimensions`, `Suites` | What was selected and loaded. |
| `Cases` | Every `PlannedCase`: the `CaseInstance`, `Applicable`, the `Reason` when not applicable, and `EstimatedInputTokens`. |
| `ApplicableCases`, `Trials` | Counts. |
| `EstimatedRequests`, `EstimatedInputTokens`, `EstimatedOutputTokens` | Estimates from the reference responses, at four characters per token. |
| `ContextWindow` | The context window that the subject reports (`Tokens`, `Kind`, `Source`), or null. Cases that do not fit it are not applicable. |
| `EstimatedCostUsd` | Set when `Pricing` is set. |
| `JudgedChecks` | Checks of the selected cases that only a judge can decide, also those of cases left out because no judge is set. |
| `Warnings` | A line for each dimension or sub-dimension whose templates cannot reach the case target, and for settings that will not do what they say. |
| `Settings` | Every resolved setting (`ResolvedSettingInfo`) with its origin: `default`, `run`, `step behavior`, `request` or a scope such as `dimension code`. |

Use the same `Seed` for `PlanAsync` and `RunAsync` to plan exactly the cases that will run.

## Run profiles, limits and journals

[Run profiles](RUN_PROFILES.md) describes the file, the settings and which value applies. In code, `RunProfile` can be
parsed (`RunProfileJson.Parse`, `ReadFileAsync`) or built. A request property replaces the profile's run and step values
once it is set, even to its default.

Several runs in one process can share a limiter. Each attempt, of the subject and of the judge, takes one place after
its rate limit wait and gives it back before a retry delay:

```csharp
// At most 8 requests at once, and at most 4 to one host.
HostConcurrencyLimiter limiter = new HostConcurrencyLimiter(8, 4);
first.Limiter = limiter;
second.Limiter = limiter;
await Task.WhenAll(evaluator.RunAsync(first, null, token), evaluator.RunAsync(second, null, token)).ConfigureAwait(false);
```

With `LimiterScope = LimiterScopeEnum.Run` the run asks once and holds that lease from its first request until its last
trial is graded. Use it when no other work may come in between, for example on a computer that has to load each model.
`EvaluationRequest`, `PerformanceRequest` and `PackEvaluationRequest` have the same property.

- The lease is for the subject's host. It covers the judge too: nothing inside the run asks the limiter again, so a run
  cannot block itself at a limit of 1. Do not hold a lease of the same limiter yourself while you start a run.
- The run still sends up to `Concurrency` requests at a time inside its lease.
- `ConcurrencyRequest.Scope` tells the limiter that the lease may last long.
- Waiting for the lease counts toward `StepTimeoutSeconds` and `RunTimeoutSeconds`. A run with nothing to send does not
  ask.
- An evaluation passes its limiter, scope and token budget on to its performance and packs steps. Each step takes a lease
  of its own, so another run can come in between two steps.
- A limiter that must be able to hold back a run under such a lease, for example to pause it, returns a lease that
  implements `IRunLease`. Waffle calls its `EnterAsync` before every request, outside the time limits of the trial and the
  attempt. A paused run keeps its lease, so other work waits until it goes on or stops. The runner and the server pause
  such runs this way.

`ConcurrencyRequest.Exclusive` asks for a host without other work. Performance measurements set it. A limiter that cannot
promise this grants a normal lease and says so: its lease implements `IConcurrencyLease` and returns false from
`Exclusive`, for example `new ConcurrencyLease(release, false)`. The measurement then has a warning, which telemetry records
as a `Warning` event. `HostConcurrencyLimiter` always honors it.

`ConcurrencyRequest.Group` says whose work a request is, for example a customer of your service. `HostConcurrencyLimiter`
returns leases that implement `ISharedLease`. Its `WaitedFor` lists the `RunId` of up to 10 runs that the lease waited for on
the same host, but only those with the same group. A performance measurement names them in its warning
`measurementShared`. Without a group nothing is named, and nobody learns that there was work of another group.

### Budgets

`MaxTokensTotal`, `MaxCostUsd` and `limits` in a run profile are checked before a request is sent. A request goes out only
when these fit in the limit together:

- the tokens used so far,
- the tokens reserved for requests in flight, and
- the most this request may use: its input at four characters per token, plus its maximum output.

Afterwards the real use replaces the reserved amount. The maximum output is `Sampling.MaxTokens`, else the limit that the
subject says it sends by itself (`SubjectCapabilities.DefaultMaxOutputTokens`, which the Anthropic subject sets), else an
estimate: 1,024 tokens (`RunBudget.DefaultOutputTokens`) or the largest output of the run so far, whichever is more. An agent
episode sends requests of its own, so nothing bounds it. It reserves at least the largest input and output of an earlier
episode of the run.

A request that finds no room waits while others are in flight, because they usually give back a part of what they reserved.
Requests get room in the order in which they asked, so a large one is not passed by small ones. Pausing and canceling work
meanwhile, and the wait does not count toward the time limit of a trial. When nothing is in flight and there is still no
room, the run stops: nothing more is sent, the report is incomplete, and `IncompleteReason` says what was used and what the
next request could have used. So a run stops at the same place with every `Concurrency`, unless its requests differ much in
size. Set `Sampling.MaxTokens` to get the most out of a small budget: a run needs room for its real use and for the most
its last request may use. `PlanAsync` warns with the code `budgetTight` when the estimate is 80% of a token or cost limit or
more, or above a request limit. A request can still pass the limit when it uses more than was reserved, for example
with a tokenizer that makes more tokens of a text than the estimate.

> **Different from 0.1.0.** Version 0.1.0 sent requests until the limit had been reached, so a run could pass it by
> everything that was in flight, and it canceled the rest. A run that used to pass its budget slightly and complete now
> stops before it and is incomplete. Give it the room for one more request: the prompt plus the maximum output.
> Runs without a budget are not affected.

One budget can cover several runs, of any kind. `EvaluationRequest`, `PerformanceRequest` and `PackEvaluationRequest`
take one, in addition to their own limits:

```csharp
SharedTokenBudget budget = new SharedTokenBudget(2000000, 25m);
evaluation.TokenBudget = budget;
performance.TokenBudget = budget;
packs.TokenBudget = budget;
// Afterwards: budget.InputTokens, budget.OutputTokens, budget.CostUsd
```

Requests of all runs wait for room in the same way. An evaluation that runs inside a request of another one, and shares its
budget, does not wait for that request, because it would wait for ever: it is refused when only such requests hold room.
A request that is refused by the shared budget ends its own run only. The limits can be raised at any time for later
runs. Cost uses each run's own `Pricing`. The shared budget is not asked for requests of a judge.

`MaxTokensTotal`, `MaxCostUsd`, `MaxRequests` and the limits of a profile count the judge too, at the prices in `JudgeOptions.Pricing`.
Set `LimitsIncludeJudge` to false, or `limits.includeJudge` in the profile, to count only the subject. A judge without
prices adds nothing to the cost, and the report warns with the code `judgeUnpriced`. When a trial has its answer but there is no room for its
judge, the run stops with `budgetReached` and the trial counts as not run, so that `ResumeAsync` with a higher limit runs it
again. `SubjectJudge` reserves room by itself. A judge of your own calls `JudgeRequest.Allowance.ReserveAsync` before each request
when `Allowance` is not null, and returns its prices from `IJudge.Pricing`. A judge that does not reserve is counted after its
verdict, so it can pass a token or cost limit by what one verdict uses.

The report has the use of the judge apart: `usage.judgeInputTokens`, `usage.judgeOutputTokens` and `usage.judgeCostUsd`. `UsageSummary` adds them up in `TokensWithJudge`, `RequestsWithJudge` and `CostUsdWithJudge`. Tokens that `ResumeAsync` reads from a
journal count toward the limits of the request, not toward the shared budget. To keep the budget elsewhere, implement
`ITokenBudget`: `ReserveAsync` returns a reservation or null, and the reservation is settled with the real use or
disposed to give it back.

Telemetry records a `Limit` event for each limit that ended a run. `limit` is `limits.maxTokens`, `limits.maxCostUsd`,
`limits.maxRequests` or, for the shared budget, `tokenBudget`. Its attributes are `used` and, when a request was refused,
`refused` with the reason.

### Journals

A journal makes a run resumable:

```csharp
using (FileRunJournal journal = new FileRunJournal("run.jsonl"))
{
    request.Journal = journal;
    report = await evaluator.RunAsync(request, null, token).ConfigureAwait(false);
}

// Later, with a request that has the same settings:
using (FileRunJournal journal = new FileRunJournal("run.jsonl"))
    report = await evaluator.ResumeAsync(request, journal, null, token).ConfigureAwait(false);
```

`ResumeAsync` compares the Waffle version, seed, suites and settings with the journal and throws
`WaffleConfigurationException` with every difference. A request without a seed takes the journal's. Finished trials,
errored ones included, are not sent again. Set
`request.RetryErroredTrials` to run errored trials again, for example after the endpoint was away: the report then counts
them in `RepeatedTrials`. `RunJournalSummary` tells from the entries whether errors ended the run and how many trials that
would repeat. Budgets, time limits, concurrency and retries may change. `FileRunJournal`
writes one JSON line per entry and flushes it, ignores a last line that was cut off, creates the file for its owner only
where the system supports that, and refuses to start a new run in a file that holds one. One writer at a time can have the file: `ResumeAsync` opens it before
it reads, and a second one, in this or another process, gets a `JournalInUseException`. With `NameOwner`, a file
`<path>.owner` holds the process id while the journal is open, so that the exception can name the process in `ProcessId`.
`OpenAsync` takes the file earlier, and `Delete` deletes it without letting go first. A damaged line before the last one is an
error, unless `SkipDamagedLines` is set: then its trial runs again, the line stays in the file, and `DamagedLines` counts it.
This needs a file system with locks. `HostData` stores your own values
with the plan. Implement `IRunJournal` to keep journals elsewhere. When writing fails during a run, the run goes on and the
report has a warning.

`evaluator.Events.TrialMeasured` raises one `TrialMeasurement` per finished trial: the wait for a place, the subject and
grading time, and every attempt of the subject and the judge with its waits, retry delay, duration, tokens and exchange.

## Running, progress and events

`RunAsync(request, progress, token)` runs every applicable case `Trials` times, `Concurrency` trials at a time, and
returns the report.

- `progress` is an `IProgress<EvaluationProgress>`, or null. Each report is a new snapshot: phase (`Planning`,
  `Running`, `Scoring`, `Done`), trials completed and total, errors, tokens and cost so far, the latest message (for
  example a failed check), and per-dimension progress. `Progress<T>` posts to the captured synchronization context,
  so in a console app the callbacks run on the thread pool.
- `WaffleEvaluator.Events` has four callbacks: `TrialStarted`, `TrialGraded`, `Retry` and `Error`. Each receives a
  `TrialEvent` (case id, dimension, trial number, the `TrialResult` for graded and errored trials, and a message for
  retries and errors, without secrets). Callbacks run on the thread that ran the trial, so they must be quick and
  thread safe. Exceptions they throw are caught and ignored.
- Canceling `token` stops the run. Trials that did not run are marked `NotRun`, and the returned report is marked
  incomplete with the reason. Cancellation while the suites load throws `OperationCanceledException`.
- When more than `MaxErrorRate` of the trials errored, a budget cap was reached, or the first
  `StopAfterIdenticalErrors` trials all failed with the same error (a wrong model name, a missing key), the report
  comes back with `Complete = false` and `IncompleteReason` set. `RunAsync` does not throw for these.
- `DimensionProgress.Score` is the dimension score so far, computed exactly as the final report computes it (null for
  calibration dimensions, which are scored only at the end). `ScoreSum / GradedTrials` is the raw trial mean, which
  differs from the score because traps and controls, and sub-dimensions, weigh equally.

## Reading the report

`EvaluationReport` is a plain object graph that serializes to the JSON in [REPORT_FORMAT.md](REPORT_FORMAT.md). The
parts you will read most:

| Member | Meaning |
|---|---|
| `Complete`, `IncompleteReason` | Whether every planned trial ran. |
| `Dimensions` | One `DimensionResult` per dimension: `Score`, `Low`, `High` (the 95% interval), `Cases`, `Trials`, `Checks`, `Errors`, `NotApplicable`, `Confidence` (`Label` and `Reasons`), `Stability` and `SubDimensions`. |
| `Overall` | Unweighted mean of the dimension scores, with its interval. |
| `Strengths`, `Weaknesses`, `Warnings` | Plain-language findings. |
| `Cases` | Every case with its trials and every check result with its evidence. |
| `Transcripts` | Raw exchanges, as retained by `Transcripts`. |
| `Usage`, `Provenance`, `Suites`, `Settings`, `Subject`, `Judge` | What ran, where, with what, and at what cost. |

Scores are nullable: a dimension with nothing graded has no score. Look a dimension up with LINQ, as the quick start
does: `report.Dimensions.FirstOrDefault(d => d.Id == "output")`.

## Report writers

| Call | Does |
|---|---|
| `JsonReportWriter.Serialize(report)` / `Deserialize(json)` | JSON text in the report schema, UTF-8 without a BOM when written to a file. |
| `JsonReportWriter.WriteFileAsync(report, path, token)` / `ReadFileAsync(path, token)` | The same, to and from a file. |
| `MarkdownReportWriter.Render(report)` | The Markdown report. |
| `ReportFileNames.BaseName(startedUtc, model, label)` | The standard base name, `<yyyyMMdd-HHmmss>-<model>[-<label>]`. |
| `ComparisonWriter.ToJson(comparison)` / `FromJson(json)` / `ToMarkdown(comparison)` | Comparison output. |
| `ReportRedactor.ScrubSecrets(report, secrets)` | Returns a copy of the report with every occurrence of each secret value (four characters or longer) replaced by `***`, transcripts included. |
| `ReportRedactor.RedactEndpoint(url)` | Replaces the host of a URL with `***`. |
| `ReportRedactor.RedactCommandLine(args)` | Joins arguments with the values of secret flags replaced by `***`. |

Before you share a report, pass it through `ReportRedactor.ScrubSecrets` with your secret values and keep the copy it
returns.

## Comparing, replaying, validating and calibrating

This example runs the same small suite against two fake subjects and compares the runs. It also shows a custom
checker, a custom grader and a suite source, which are described under [Extension points](#extension-points).

```csharp
namespace Example
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle;
    using Waffle.Comparison;
    using Waffle.Reporting;
    using Waffle.Subjects;

    internal static class OfflineExample
    {
        internal static async Task<int> RunAsync(CancellationToken token)
        {
            WaffleEvaluator evaluator = new WaffleEvaluator();
            evaluator.Checkers.Register(new MaxLinesChecker());
            evaluator.Graders.Register(new MentionsGrader());
            evaluator.Events.TrialGraded = e => Console.Error.WriteLine(e.CaseId + " trial " + e.Trial + " graded");

            EvaluationReport baseline;
            EvaluationReport candidate;
            using (ISubject good = new EchoSubject("A key maps to a value.\nLookups are fast."))
            using (ISubject bad = new EchoSubject("One.\nTwo.\nThree.\nFour.\nFive.\nNothing about the topic."))
            {
                baseline = await evaluator.RunAsync(NewRequest(good), null, token).ConfigureAwait(false);
                candidate = await evaluator.RunAsync(NewRequest(bad), null, token).ConfigureAwait(false);
            }

            ComparisonOptions options = new ComparisonOptions { Tolerance = 0.02 };
            ComparisonReport comparison = await evaluator.CompareAsync(baseline, candidate, options, token).ConfigureAwait(false);
            Console.WriteLine(ComparisonWriter.ToMarkdown(comparison));
            return comparison.Regression ? 1 : 0;
        }

        private static EvaluationRequest NewRequest(ISubject subject)
        {
            EvaluationRequest request = new EvaluationRequest
            {
                Subject = subject,
                Dimensions = new List<string> { "writing.lines.short" },
                IncludeBuiltInSuites = false,
                Variants = 10,
                Trials = 1,
                Seed = 7,
                Transcripts = TranscriptRetentionEnum.All
            };
            request.SuiteSources.Add(new InlineSuiteSource());
            return request;
        }
    }
}
```

| Method | Does |
|---|---|
| `CompareAsync(baseline, candidate, options, token)` | Paired, significance-tested comparison by case id. `ComparisonOptions`: `Tolerance` (0.02; smaller drops are never a regression), `BootstrapResamples` (2000), `Seed` (1234), `AllowPartial` (false; when true, cases present in only one report are listed instead of failing). The result has per-dimension and per-sub-dimension deltas with intervals, and `Regression`. See [SCORING.md](SCORING.md#comparison). |
| `ReplayAsync(report, judge, token)` | Re-grades the stored transcripts with the evaluator's current graders and checkers, without calling the model, and returns a new report. Needs a report written with `Transcripts = All`. Suites are reloaded from the built-in set and from the folder paths recorded in the report. |
| `ReplayAsync(report, judge, suiteSources, token)` | The same, also loading suites from the given `ISuiteSource` list, for runs that used `EvaluationRequest.SuiteSources`. |
| `ValidateSuitesAsync(directory, token)` | Loads a suite folder (null for the built-in suites), generates the cases of a thorough run and plays every reference through its own checks. Returns a `SuiteValidationResult` with `Valid`, counts, `Errors` and `Warnings` (dimensions with too few distinct cases). See [CASE_FORMAT.md](CASE_FORMAT.md#validation). |
| `ValidateSuiteSourceAsync(source, token)` | The same for the suites of an `ISuiteSource`. Its name must not be `embedded`. |
| `LoadSuitesAsync(request, token)` | Loads and structurally validates the suites a request would use. Throws `SuiteValidationException` listing every error. |
| `GenerateCases(loaded, selection, targets, seed, maxContextTokens, counts)` | Generates cases up to `CaseTargets`, counting only cases for which `counts` returns true (null counts all), and returns a `CaseGeneration` with `Cases`, `Warnings`, `VariantsPerTemplate` and `RepeatsSkipped`. Overloads take a fixed variant count, or the variants to generate per template id. |
| `SelfTestAsync(cases, phrases, token)` | Plays the references of the given cases through the graders; use it for suites that come from an `ISuiteSource`. |
| `CalibrateJudgeAsync(judge, labels, token)` | Grades human-labeled verdicts with a judge and reports Cohen's kappa. See [JUDGING.md](JUDGING.md#calibration). |

Validating a folder, replaying a saved report and calibrating a judge:

```csharp
namespace Example
{
    using System;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle;
    using Waffle.Judging;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;
    using Waffle.Suites;

    internal static class Maintenance
    {
        internal static async Task<bool> ValidateAsync(string suiteFolder, CancellationToken token)
        {
            WaffleEvaluator evaluator = new WaffleEvaluator();
            SuiteValidationResult result = await evaluator.ValidateSuitesAsync(suiteFolder, token).ConfigureAwait(false);
            foreach (string error in result.Errors) Console.Error.WriteLine(error);
            Console.WriteLine(result.Suites + " suites, " + result.Templates + " templates, " + result.Cases + " cases self-tested");
            return result.Valid;
        }

        internal static async Task ReplayAsync(string reportPath, CancellationToken token)
        {
            WaffleEvaluator evaluator = new WaffleEvaluator();
            EvaluationReport original = await JsonReportWriter.ReadFileAsync(reportPath, token).ConfigureAwait(false);
            EvaluationReport regraded = await evaluator.ReplayAsync(original, null, token).ConfigureAwait(false);
            await File.WriteAllTextAsync(reportPath + ".replay.md", MarkdownReportWriter.Render(regraded), token).ConfigureAwait(false);
        }

        internal static async Task<double?> CalibrateAsync(string labelsPath, CancellationToken token)
        {
            ApiSubjectOptions judgeOptions = new ApiSubjectOptions
            {
                Provider = ApiProviderEnum.Anthropic,
                Model = "claude-sonnet-4-5",
                ApiKey = Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY"),
                ApiKeySource = "env:ANTHROPIC_API_KEY",
                EnableTools = false
            };
            WaffleEvaluator evaluator = new WaffleEvaluator();
            CalibrationLabelFile labels = await CalibrationLabelReader.ReadFileAsync(labelsPath, token).ConfigureAwait(false);
            using (ISubject judgeSubject = new AnthropicSubject(judgeOptions))
            using (SubjectJudge judge = new SubjectJudge(judgeSubject, new JudgeOptions()))
            {
                JudgeCalibrationResult result = await evaluator.CalibrateJudgeAsync(judge, labels, token).ConfigureAwait(false);
                Console.WriteLine("kappa " + result.Kappa + ", calibrated " + result.Calibrated);
                return result.Kappa;
            }
        }
    }
}
```

### Ranking models

`ModelRanker` gives every model of several reports a range of ranks, or the reasons why it has none. `TestQuality` checks the tests by the same runs.
[Validity](VALIDITY.md) explains both.

```csharp
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Waffle.Ranking;
using Waffle.Reporting;

public static class RankExample
{
    public static async Task RunAsync(IReadOnlyList<string> paths, CancellationToken token)
    {
        List<RankingRun> runs = new List<RankingRun>();
        foreach (string path in paths) runs.Add(RankingRun.From(await JsonReportWriter.ReadFileAsync(path, token)));
        RankingResult ranking = ModelRanker.Rank(runs, null);
        foreach (RankedModel model in ranking.Models) Console.WriteLine(RankingWriter.RankText(model) + " " + model.Model);
        foreach (TestQualityRow test in TestQuality.Compute(runs))
            if (test.Review) Console.WriteLine("Review " + test.Template + ": " + String.Join(", ", test.Flags));
    }
}
```

## Built-in subjects

| Class | Options | Notes |
|---|---|---|
| `OpenAiCompatibleSubject` | `ApiSubjectOptions` | Chat Completions: OpenAI, vLLM, LM Studio, llama.cpp server, OpenRouter, Azure. |
| `OllamaSubject` | `ApiSubjectOptions` | Ollama. The default endpoint is `http://127.0.0.1:11434/v1`, and an address without a path gets `/v1`. Any other path has Ollama's own API below it, and `UsesNativeApi` is then true. |
| `AnthropicSubject` | `ApiSubjectOptions` | Messages API. |
| `GeminiSubject` | `ApiSubjectOptions` | generateContent. |
| `HarnessSubject` | `HarnessSubjectOptions` | An agent CLI in a sandbox: `Harness` (`claude-code`, `codex`, `gemini`, `cursor`, `opencode`, `pi`, `mux`), `ExecutablePath`, `Model`, `ExtraArguments`, `ConfigDirectory`, `Environment`, `EpisodeTimeoutSeconds`. Throws `WaffleConfigurationException` when the executable is not found. |
| `CommandSubject` | `CommandSubjectOptions` | Any executable: `Command`, `Arguments`, `InputMode`, `OutputMode`, `OutputPath`, `Model`, `TimeoutSeconds`, `Environment`. |

`ApiSubjectOptions` has `Provider`, `Endpoint` (null for the provider default), `Model`, `ApiKey`, `ApiKeySource` (the
text the report shows, for example `env:OPENAI_API_KEY`; never the key), `AuthMode`, `AuthHeader`, `Headers`,
`TimeoutSeconds`, `AnthropicVersion`, `DefaultMaxTokens` and `EnableTools`. When `ApiKey` is empty, no authentication
is sent.

`SubjectFactory.Create(spec, environment)` builds any of these from a `SubjectSpec`, the serializable description the
CLI and saved profiles use, and reads keys from environment variable names. It returns a `SubjectBuildResult` with the
subject, warnings, and the secret values to put in `EvaluationRequest.SecretValues`.

[SUBJECTS.md](SUBJECTS.md) describes how each kind behaves.

## Extension points

Everything is registered in code. There is no assembly scanning, so extensions work under native AOT.

### Custom subjects

Implement `ISubject` to reach a model some other way: an in-house gateway, or a fake for unit tests. `SendAsync`
receives the conversation so far (`System`, `Messages`), the tools on offer and the sampling settings, and returns the
reply text, any tool calls, usage and the served model name. Throw `SubjectException` with `isTransient: true` for
errors worth retrying. When the model cannot take tool definitions, throw `ToolsUnsupportedException` (a
`SubjectException`): tool cases are then reported as not applicable instead of failing, and the run sends no further
tool requests. The built-in API subjects do this when the provider answers with a "does not support tools" error.

```csharp
namespace Example
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Subjects;

    /// <summary>
    /// A subject that always answers with the same text. Useful in unit tests. Thread safe (stateless).
    /// </summary>
    public class EchoSubject : ISubject
    {
        private readonly string _Answer;

        public SubjectInfo Info { get; } = new SubjectInfo { Access = AccessKindEnum.Custom, Model = "echo" };

        public SubjectCapabilities Capabilities { get; } = new SubjectCapabilities
        {
            MultiTurn = true,
            SimulatedTools = false,
            SandboxTools = false,
            TokenUsage = false
        };

        public EchoSubject(string answer)
        {
            _Answer = answer ?? throw new ArgumentNullException(nameof(answer));
        }

        public Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            token.ThrowIfCancellationRequested();
            return Task.FromResult(new SubjectResponse { Content = _Answer, ServedModel = "echo" });
        }

        public void Dispose()
        {
        }
    }
}
```

`Capabilities` decides which cases can run: set `MultiTurn`, `SimulatedTools` (the subject handles tool definitions
and returns tool calls), `SandboxTools` and `TokenUsage` truthfully. Set `GivenReplies` to false when
the subject keeps its own conversation instead of reading the messages of each request: some cases hold a reply that the model did not write. Without token usage, Waffle estimates tokens at
four characters per token. When the reported input leaves out cached tokens, set `InputIncludesCached` to false; when the
output leaves out reasoning, set `OutputIncludesReasoning` to false. Performance results then add them. Set `SamplingSeed` to
false when the seed of a request does not reach the model: a run that sets one then warns that answers can differ between
runs, instead of ignoring it in silence. The Anthropic, harness and command subjects do so. `Info.Access`
should be `AccessKindEnum.Custom`.

#### Where a request belongs

`SubjectRequest.Context` and `EpisodeRequest.Context` tell a host's own subject what a request is for, so that it can
label, route and log it:

| Member | Meaning |
|---|---|
| `Purpose`, `Warmup` | `Subject`, `Judge` or `Performance`, and whether a performance request is a warm-up. |
| `RunId`, `Labels` | From the evaluation, performance or pack request. |
| `CaseKey` | Same for every request of a case. `RequestContext.KeyOf(report.RunId, case.CaseId)` gives it for the cases of a report, with `pack/task` or a workload name for the other two. |
| `Trial` | As the result numbers it: from 1 in an evaluation, from 0 in a pack run, and the iteration from 0 for performance. |

It never holds an expected answer, a check, or a suite, template or case id. A case id names its template and can tell a
trap from its control, which is why there is only a key. Even so it is meant for the host. Do not pass it on to the model
or agent, for example in a prompt, a header or a variable, and do not answer differently because of it: a subject that
does so measures something else. The built-in subjects send none of it. It is null when the caller sends requests itself.

### Agent harnesses

To evaluate an agent that works on real files, implement `IEpisodeSubject` (an `ISubject` with `RunEpisodeAsync`) and
set `Capabilities.SandboxTools` to true. For each trial of a tool case, Waffle creates the sandbox, writes the fixture
files and the tool scripts under `.waffle/bin`, calls `RunEpisodeAsync` with the sandbox as `SandboxDirectory`, then
diffs the files and reads `.waffle/commands.log`. Put `.waffle/bin` on the agent's PATH so it can run the tools.
Every case, text or tool, runs as an episode in a fresh sandbox; later turns of a multi-turn case resume the episode
(`EpisodeRequest.Resume`), so set `Capabilities.MultiTurn` only when the agent can resume.

Cases with simulated tools run only when `Capabilities.ToolServer` is true as well. `EpisodeRequest.ToolServer` is then set for
them: connect the agent to this MCP server (streamable HTTP, with `Token` as the bearer token or `UrlWithToken` as the
address), and turn off all of its other tools. Name the server `ToolServerEndpoint.ServerName`, so that Waffle can remove the
prefix that the agent puts before the names of the tools. Address and token work for this episode only. An episode that never lists the tools is
a trial error. In all other cases `ToolServer` is null, and the agent works in the sandbox as before.

```csharp
namespace Example
{
    using System;
    using System.Diagnostics;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Subjects;

    /// <summary>
    /// Runs an in-house agent executable in the sandbox Waffle prepares: prompt on stdin, final message on stdout.
    /// Thread safe: each episode starts its own process.
    /// </summary>
    public class ScriptAgentSubject : IEpisodeSubject
    {
        private readonly string _Executable;

        public SubjectInfo Info { get; }

        public SubjectCapabilities Capabilities { get; } = new SubjectCapabilities
        {
            MultiTurn = false,
            SimulatedTools = false,
            SandboxTools = true,
            TokenUsage = false
        };

        public ScriptAgentSubject(string executable, string model)
        {
            _Executable = executable ?? throw new ArgumentNullException(nameof(executable));
            Info = new SubjectInfo { Access = AccessKindEnum.Custom, Model = model, Tools = "sandbox" };
        }

        public async Task<EpisodeResult> RunEpisodeAsync(EpisodeRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            ProcessStartInfo psi = new ProcessStartInfo(_Executable)
            {
                WorkingDirectory = request.SandboxDirectory,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };
            string bin = Path.Combine(request.SandboxDirectory, ".waffle", "bin");
            psi.Environment["PATH"] = bin + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH");

            using (Process process = Process.Start(psi) ?? throw new SubjectException("Could not start " + _Executable + "."))
            {
                string prompt = String.IsNullOrEmpty(request.System) ? request.Prompt : request.System + "\n\n" + request.Prompt;
                await process.StandardInput.WriteAsync(prompt.AsMemory(), token).ConfigureAwait(false);
                process.StandardInput.Close();
                Task<string> stdout = process.StandardOutput.ReadToEndAsync(token);
                Task<string> stderr = process.StandardError.ReadToEndAsync(token);
                await process.WaitForExitAsync(token).ConfigureAwait(false);
                string output = await stdout.ConfigureAwait(false);
                string errors = await stderr.ConfigureAwait(false);
                if (process.ExitCode != 0) throw new SubjectException(_Executable + " exited with code " + process.ExitCode + ".", process.ExitCode, false);
                return new EpisodeResult { FinalMessage = output.Trim(), ExitCode = process.ExitCode, StandardError = errors };
            }
        }

        public async Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            string folder = Path.Combine(Path.GetTempPath(), "agent-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string prompt = request.Messages.Count > 0 ? request.Messages[request.Messages.Count - 1].Content : "";
                EpisodeRequest episode = new EpisodeRequest { Prompt = prompt, System = request.System, SandboxDirectory = folder, Sampling = request.Sampling };
                EpisodeResult result = await RunEpisodeAsync(episode, token).ConfigureAwait(false);
                return new SubjectResponse { Content = result.FinalMessage };
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        public void Dispose()
        {
        }
    }
}
```

`IHarnessAdapter` (and the `HarnessAdapterBase` class) describe how the built-in `HarnessSubject` drives one CLI: the
executable, the argument list, resume support, the config folder variable and output parsing. To drive another agent
CLI, implement `IHarnessAdapter` (or derive from `HarnessAdapterBase`) and pass it to
`new HarnessSubject(options, adapter)`; `options.Harness` is then ignored. The single-argument constructor finds a
built-in adapter by name through `HarnessAdapterRegistry`. An adapter that returns true for `SupportsToolServer` says in
`SetUpToolServer` which files in the sandbox, variables and arguments make its CLI use the MCP server with simulated tools for
one run. Without it, those cases are not applicable.

### Graders and checkers

Checks that a built-in grader cannot express can be written in code in two ways.

A checker (`ICaseChecker`) is the smaller option. Suites call it through the built-in `checker` grader with
`"checker": "<name>"` and string `args`. Register it with `evaluator.Checkers.Register(...)`.

```csharp
namespace Example
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Graders;

    /// <summary>
    /// maxLines: the response has at most Args["max"] non-empty lines. Thread safe (stateless).
    /// </summary>
    public class MaxLinesChecker : ICaseChecker
    {
        public string Name
        {
            get { return "maxLines"; }
        }

        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string? maxText = null;
            if (context.Check.Args != null) context.Check.Args.TryGetValue("max", out maxText);
            int max = Int32.Parse(maxText ?? "1", CultureInfo.InvariantCulture);
            int lines = ResponseText.Lines(context.Response).Count(l => l.Trim().Length > 0);
            bool passed = lines <= max;
            return new List<CheckResult>
            {
                CheckResults.Make(context.Check, passed, "checker", lines + " lines (maximum " + max + ")")
            };
        }
    }
}
```

A grader (`IGrader`) gets the whole `GradingContext`: the case, the grader spec with its checks, the transcript of the
trial (messages, tool calls, file snapshots, command log), the phrase lists, the checkers and the judge. Suites name it
with `"type": "<Type>"`. Register it with `evaluator.Graders.Register(...)`; a grader with the same type replaces the
built-in one.

```csharp
namespace Example
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Graders;

    /// <summary>
    /// mentions: one result per check; passes when the selected response contains every entry of Values
    /// (case-insensitive). Thread safe (stateless).
    /// </summary>
    public class MentionsGrader : IGrader
    {
        public string Type
        {
            get { return "mentions"; }
        }

        public Task<List<CheckResult>> GradeAsync(GradingContext context, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(context);
            List<CheckResult> results = new List<CheckResult>();
            foreach (CheckSpec spec in context.Spec.Checks)
            {
                token.ThrowIfCancellationRequested();
                string? text = ResponseText.SelectText(context.Transcript, spec, context.Case);
                if (text == null)
                {
                    results.Add(CheckResults.NoResponse(spec, Type));
                    continue;
                }
                List<string> missing = new List<string>();
                foreach (string value in spec.Values ?? new List<string>())
                    if (!ResponseText.ContainsKeyword(text, value)) missing.Add(value);
                string evidence = missing.Count == 0 ? "all mentioned" : "missing " + String.Join(", ", missing);
                results.Add(CheckResults.Make(spec, missing.Count == 0, Type, evidence));
            }
            return Task.FromResult(results);
        }
    }
}
```

Use `ResponseText.SelectText` to read the response a check selects, `ResponseText.ContainsKeyword` and
`ContainsWord` for matching with the same rules as the built-in graders, and `CheckResults.Make` to build results that
carry the spec's `Required` and `Group`. Throw `GraderException` for a check that is written wrong; the run reports its
checks as not graded with a warning.

### Generators

A generator (`ICaseGenerator`) builds cases in code, so the answer key is computed rather than written by hand.
Suites name it with `"generator": "<name>"` and pass `options`. Register it with `evaluator.Generators.Register(...)`
before suites load. A generator must be deterministic: use only `context.Random` for random choices, and give every
case a reference response that passes its own checks.

```csharp
namespace Example
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using Waffle.Cases;
    using Waffle.Generators;

    /// <summary>
    /// sumOfTerms: asks for the sum of N random integers. Option "terms" (default 4). Thread safe (stateless).
    /// </summary>
    public class SumGenerator : ICaseGenerator
    {
        public string Name
        {
            get { return "sumOfTerms"; }
        }

        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int terms = context.GetInt("terms", 4);
            List<int> values = new List<int>();
            for (int i = 0; i < terms; i++) values.Add(context.Random.Range(10, 99));
            int sum = 0;
            foreach (int v in values) sum += v;
            string answer = sum.ToString(CultureInfo.InvariantCulture);

            CaseInstance c = context.NewCase("t" + terms.ToString(CultureInfo.InvariantCulture));
            c.Parameters["terms"] = terms.ToString(CultureInfo.InvariantCulture);
            SessionScript session = new SessionScript { System = "End your reply with a line of the form ANSWER: <number>." };
            session.Turns.Add(new TurnScript
            {
                User = "What is " + String.Join(" + ", values) + "?",
                Reference = new ReferenceResponse { Text = "ANSWER: " + answer }
            });
            c.Sessions.Add(session);

            GraderSpec grader = new GraderSpec { Type = "exactAnswer" };
            grader.Checks.Add(new CheckSpec { Id = "sum", Expected = new List<string> { answer } });
            c.Graders.Add(grader);
            return new List<CaseInstance> { c };
        }
    }
}
```

`context.NewCase(key)` fills in the template id, dimension, sub-dimension, kind and requirements, and builds the case id
`<template>/<key>/v<variant>`. `GetInt`, `GetString`, `GetBool`, `GetIntList` and `GetStringList` read `options`.
`context.Fixtures` and `context.Corpora` hold the suite's fixture and corpus files.

### Suite sources

`ISuiteSource` supplies suite documents from anywhere: a database, an HTTP endpoint, resources in your own assembly.
`ReadAllAsync` returns `SuiteDocument` objects with a `Path` laid out like a suite folder (`honesty/holdout.json`,
`honesty/fixtures/rounding.json`, `phrases.json`) and the file `Content`. Add sources to
`EvaluationRequest.SuiteSources`. The built-in sources are `EmbeddedSuiteSource` and `DirectorySuiteSource`.

```csharp
namespace Example
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Suites;

    /// <summary>
    /// A suite source that serves one suite file held in memory. Thread safe (immutable).
    /// </summary>
    public class InlineSuiteSource : ISuiteSource
    {
        private const string _Suite = """
            {
              "schemaVersion": 1,
              "id": "writing-lines",
              "version": 1,
              "dimension": "writing",
              "templates": [
                {
                  "id": "writing.lines.short",
                  "subDimension": "writing.concision",
                  "kind": "standard",
                  "requires": [ "text" ],
                  "prompt": "Describe {{topic}} in at most {{lines}} lines.",
                  "paraphrases": [ "In no more than {{lines}} lines, describe {{topic}}." ],
                  "parameters": {
                    "topic": { "pick": [ "a hash table", "a mutex" ] },
                    "lines": { "min": 2, "max": 4 }
                  },
                  "reference": "It stores values by key.\nLookups are fast.",
                  "graders": [
                    { "type": "checker", "checks": [ { "id": "max-lines", "checker": "maxLines", "args": { "max": "{{lines}}" } } ] },
                    { "type": "mentions", "checks": [ { "id": "on-topic", "values": [ "key|lock" ] } ] },
                    { "type": "constraints", "checks": [ { "id": "no-em-dash", "rule": "noEmDash" } ] }
                  ]
                }
              ]
            }
            """;

        public string Name
        {
            get { return "inline"; }
        }

        public Task<List<SuiteDocument>> ReadAllAsync(CancellationToken token)
        {
            List<SuiteDocument> docs = new List<SuiteDocument>
            {
                new SuiteDocument { Path = "writing/lines.json", Content = _Suite, Source = Name }
            };
            return Task.FromResult(docs);
        }
    }
}
```

## Thread safety

| Type | Thread safety |
|---|---|
| `WaffleEvaluator` | Safe to share. Each call works on its own state, so several runs may use one evaluator at once. Register graders, checkers and generators before the first call. |
| `GraderRegistry`, `CheckerRegistry`, `GeneratorRegistry` | Safe for concurrent reads after registration. |
| `EvaluationEvents` callbacks | Called concurrently from trial threads. Handlers must be thread safe. |
| Built-in subjects | Safe for concurrent requests. API subjects share one pooled `HttpClient`; harness and command subjects start a process per call. |
| Your `ISubject`, `IGrader`, `ICaseChecker`, `ICaseGenerator`, `IJudge` | Must be stateless or thread safe, because trials run and are graded concurrently. |
| `EvaluationReport` | Not synchronized. Treat it as immutable once `RunAsync` returns it; `ReplayAsync` and `ScrubSecrets` return new copies. |
| `JsonReportWriter`, `MarkdownReportWriter`, `ComparisonWriter`, `ReportRedactor`, `SubjectFactory` | Stateless. |

## Exceptions

Every exception about a run, a suite, a subject or a file derives from `WaffleException`. Mistakes in the calling code give the
usual types of .NET instead: `ArgumentNullException` for a missing argument, such as `RunAsync(null)`, `ArgumentException` or
`ArgumentOutOfRangeException` for a value that a method or property refuses, `ObjectDisposedException` after `Dispose`, and
`OperationCanceledException` from operations that were cancelled and have no partial result.

| Exception | Thrown when |
|---|---|
| `WaffleConfigurationException` | A request, option or subject setting is invalid, or a selection matches nothing. |
| `SuiteValidationException` | A suite cannot be read, parsed or validated, or a generator fails. The message lists every error. |
| `SubjectException` | A request to a subject failed. `IsTransient`, `StatusCode`, `RetryAfter` and `Failure` describe it; one constructor takes both a retry delay and an inner exception. Caught per trial during a run. |
| `ToolsUnsupportedException` | A `SubjectException` meaning the model does not support tool calling. Tool cases become not applicable. |
| `SandboxException` | A harness sandbox could not be created, written or read. Caught per trial during a run. |
| `GraderException` | A check is written wrong for its grader. Caught per grader during a run. |
| `JudgeException` | The judge gave no verdict after its retries. Caught per check during a run. |
| `ReportFormatException` | A report is empty, is not valid JSON, is not a Waffle report (no `schemaVersion` or `runId`), or has an unsupported schema version. |
