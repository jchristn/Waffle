# Use Waffle in your application

This guide is for an application that already talks to models and wants to evaluate them with the `Waffle.Eval` package.
It shows how to keep your own HTTP client, request limits, storage and secrets. [LIBRARY.md](LIBRARY.md) is the
reference for every property, and it also covers what a host rarely needs.

The library targets net8.0 and net10.0, works with native AOT and trimming, and writes nothing to the console. It reads
no configuration file, and it takes a key from an environment variable only when you ask for it.

## Contents

1. [A first run](#a-first-run)
2. [Progress and events](#progress-and-events)
3. [Your own HTTP client](#your-own-http-client)
4. [Share limits with your other work](#share-limits-with-your-other-work)
5. [Share a token budget](#share-a-token-budget)
6. [Your own cases](#your-own-cases)
7. [Task packs in your own workspaces](#task-packs-in-your-own-workspaces)
8. [Verdicts in your own format](#verdicts-in-your-own-format)
9. [Telemetry](#telemetry)
10. [Reports](#reports)
11. [Stop, continue and resume](#stop-continue-and-resume)
12. [Secrets](#secrets)
13. [Versions](#versions)

## A first run

```bash
dotnet add package Waffle.Eval
```

A run needs a subject, which is the model to evaluate, and a selection of dimensions. This class evaluates one model and
returns the report:

```csharp
namespace HostApplication
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Evaluates a model that the application uses.
    /// </summary>
    public sealed class ModelCheck
    {
        // One evaluator can serve every run of the application.
        private readonly WaffleEvaluator _Evaluator = new WaffleEvaluator();

        public async Task<EvaluationReport> RunAsync(Uri endpoint, string model, string? apiKey, IProgress<EvaluationProgress>? progress, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(endpoint);
            ArgumentException.ThrowIfNullOrWhiteSpace(model);
            ApiSubjectOptions options = new ApiSubjectOptions { Provider = ApiProviderEnum.OpenAi, Endpoint = endpoint, Model = model, ApiKey = apiKey };
            using (ISubject subject = new OpenAiCompatibleSubject(options))
            {
                EvaluationRequest request = new EvaluationRequest
                {
                    Subject = subject,
                    Dimensions = new List<string> { "instructions", "output" },
                    Trials = 1,
                    Seed = 1234,
                    MaxTokensTotal = 2000000
                };
                return await _Evaluator.RunAsync(request, progress, token).ConfigureAwait(false);
            }
        }
    }
}
```

The same seed gives the same cases, so use one seed for all models that you want to compare. `PlanAsync` takes the same
request and tells how many requests and tokens a run would need, without sending a prompt.

Check `report.Complete` before you use a score. A wrong model name, a used-up budget or a cancellation do not throw.
They give a report with `Complete` set to false, the reason in `IncompleteReason`, and the results until then. Settings
that make no sense throw a `WaffleConfigurationException` before the first request.

## Progress and events

`IProgress<EvaluationProgress>` receives a snapshot after each change, which is enough for a progress bar. For single
trials, set callbacks:

```csharp
evaluator.Events.TrialGraded = e => Console.WriteLine(e.CaseId + " trial " + e.Trial + ": " + e.Result?.Score);
evaluator.Events.Retry = e => Console.WriteLine(e.Message);
evaluator.Events.TrialMeasured = m => Console.WriteLine(m.CaseId + " made " + m.Attempts.Count + " requests");
```

They run on the thread that ran the trial and several can run at once, so keep them short and thread safe. The callbacks
belong to the evaluator. If you need different ones for each run, create an evaluator for each run, which costs little.

## Your own HTTP client

Give the subject a transport to use your own proxy, certificates, connection pool or test handler:

```csharp
namespace HostApplication
{
    using System;
    using System.Net;
    using System.Net.Http;
    using Waffle.Hosting;

    /// <summary>
    /// Sends the requests of every subject through the proxy of the application.
    /// </summary>
    public sealed class ProxyTransport : IHttpTransport, IDisposable
    {
        private readonly SocketsHttpHandler _Handler;

        public ProxyTransport(Uri proxy)
        {
            ArgumentNullException.ThrowIfNull(proxy);
            _Handler = new SocketsHttpHandler { Proxy = new WebProxy(proxy), UseProxy = true, PooledConnectionLifetime = TimeSpan.FromMinutes(5) };
        }

        public HttpMessageHandler GetHandler(Uri endpoint)
        {
            return _Handler;
        }

        public void Dispose()
        {
            _Handler.Dispose();
        }
    }
}
```

Set it as `ApiSubjectOptions.Transport` or `SubjectSpec.Transport`. Waffle never disposes a handler that it gets here.
At the start of a run the handler also sees a few requests that ask an OpenAI-compatible endpoint for its
[context window](SUBJECTS.md#prompts-that-do-not-fit-the-context-window). They carry no prompt, count toward no limit and take no place of a
limiter. An endpoint may answer them with 404.
It sets its own time limits, so do not add one for the whole request. It also repeats failed requests itself; a handler
that does so too hides attempts from the telemetry and the budget.

If your application does not reach models over one of the supported HTTP formats, implement `ISubject` instead.
[Custom subjects](LIBRARY.md#custom-subjects) has an example, and `SubjectRequest.Context` tells you which run and trial
a request belongs to.

## Share limits with your other work

A run sends up to `Concurrency` requests at a time. When your application uses the same model for other things, let both
ask one `IConcurrencyLimiter`. `HostConcurrencyLimiter` limits requests in total and for each host:

```csharp
HostConcurrencyLimiter limiter = new HostConcurrencyLimiter(8, 2);
request.Limiter = limiter;

// The application's own requests take a place in the same way.
using (await limiter.AcquireAsync(new ConcurrencyRequest { Host = "models.internal:8000" }, token).ConfigureAwait(false))
{
    await DoTheWorkAsync("Summarize the ticket.", null).ConfigureAwait(false);
}
```

The host is the name and port of the endpoint; `ConcurrencyRequest.HostOf` makes it from an address in the way Waffle
does. To put your existing queue behind the interface, return an `IDisposable` that gives the place back:

```csharp
namespace HostApplication
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;

    /// <summary>
    /// Lets evaluations use at most one slot of a queue that the application already has.
    /// </summary>
    public sealed class BackgroundSlot : IConcurrencyLimiter, IDisposable
    {
        private readonly SemaphoreSlim _Slot = new SemaphoreSlim(1, 1);

        public async Task<IDisposable> AcquireAsync(ConcurrencyRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            await _Slot.WaitAsync(token).ConfigureAwait(false);
            // false: this limiter cannot promise that nothing else runs on the host.
            return new ConcurrencyLease(() => _Slot.Release(), false);
        }

        public void Dispose()
        {
            _Slot.Dispose();
        }
    }
}
```

By default each request takes a lease of its own. With `request.LimiterScope = LimiterScopeEnum.Run` the run takes one
lease and keeps it until its last trial is graded, for example because the computer has to load each model first. Do not
hold a lease of the same limiter while you start such a run, or it waits for you forever.
[LIBRARY.md](LIBRARY.md#run-profiles-limits-and-journals) explains leases that can be paused.

## Share a token budget

`MaxTokensTotal` and `MaxCostUsd` limit one run. A shared budget limits all of them together:

```csharp
SharedTokenBudget budget = new SharedTokenBudget(5000000, null);
first.TokenBudget = budget;
second.TokenBudget = budget;
await evaluator.RunAsync(first, null, token).ConfigureAwait(false);
await evaluator.RunAsync(second, null, token).ConfigureAwait(false);
Console.WriteLine(budget.InputTokens + budget.OutputTokens + " tokens used");
```

A request goes out only when the most it may use still fits. The run that finds no room ends as incomplete. Requests to
a judge do not count. To take tokens from an account that your application keeps, implement `ITokenBudget`.

## Your own cases

The built-in suites are public, so a model may have seen them. Cases from your own work also say more about your use.
Write them as [suite files](CASE_FORMAT.md) and add the folder to `request.SuiteDirectories`, or keep them somewhere
else and implement `ISuiteSource`:

```csharp
namespace HostApplication
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Suites;

    /// <summary>
    /// Suites that the application stores in its database.
    /// </summary>
    public sealed class StoredSuites : ISuiteSource
    {
        private readonly IReadOnlyDictionary<string, string> _Files;

        public string Name
        {
            get { return "stored"; }
        }

        public StoredSuites(IReadOnlyDictionary<string, string> files)
        {
            ArgumentNullException.ThrowIfNull(files);
            _Files = files;
        }

        public Task<List<SuiteDocument>> ReadAllAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            // The path is laid out like a suite folder, for example "honesty/holdout.json".
            return Task.FromResult(_Files.Select(f => new SuiteDocument { Path = f.Key, Content = f.Value, Source = Name }).ToList());
        }
    }
}
```

Check a suite before you store it. The validation plays the reference answer of each template through its own checks:

```csharp
using HostApplication;
using Waffle.Suites;

StoredSuites suites = new StoredSuites(new Dictionary<string, string> { { "honesty/holdout.json", schemaJson } });
SuiteValidationResult result = await evaluator.ValidateSuiteSourceAsync(suites, token).ConfigureAwait(false);
if (result.Valid) request.SuiteSources.Add(suites);
else Console.WriteLine(String.Join("\n", result.Errors));
```

When code has to decide whether an answer is right, register a grader of your own.
[Graders and checkers](LIBRARY.md#graders-and-checkers) shows how.

## Task packs in your own workspaces

A [task pack](PACKS.md) holds programming tasks for agents. If your application starts agents itself, let Waffle prepare
the workspace and grade the result, and do the work in between:

```csharp
TaskPack pack = await TaskPackLoader.LoadAsync("packs/python", token).ConfigureAwait(false);
TaskPackEvaluator evaluator = new TaskPackEvaluator { AllowCommands = true };
IWorkspaceProvider workspaces = new LocalWorkspaceProvider();
foreach (PackTask task in pack.Manifest.Tasks)
{
    await using (IWorkspace workspace = await workspaces.CreateAsync(task.Id, token).ConfigureAwait(false))
    {
        PreparedTask prepared = await evaluator.PrepareTaskAsync(pack, task.Id, workspace, token).ConfigureAwait(false);
        if (prepared.Problem != null) continue;
        string answer = await DoTheWorkAsync(prepared.Prompt, workspace.LocalPath).ConfigureAwait(false);
        TaskResult result = await evaluator.GradeTaskAsync(pack, task.Id, workspace, answer, token).ConfigureAwait(false);
        Console.WriteLine(task.Id + ": " + result.Outcome + " " + result.Reason);
    }
}
```

Grading runs the commands of the pack. `AllowCommands` is false unless you set it, and then a task that needs a command
throws `CommandsNotAllowedException`. Show the user `pack.Commands()` before you turn it on.

`LocalWorkspaceProvider` creates folders on this computer. For containers or remote computers, implement
`IWorkspaceProvider` and `IWorkspace`, which runs a command and reads and writes files. [PACKS.md](PACKS.md#in-code)
lists the optional interfaces and what is missing without them. Throw `WorkspaceUnavailableException` when the other
computer cannot be reached: the task then counts as `CouldNotRun` and not as a failure of the agent.

## Verdicts in your own format

Tasks that ask for a review expect a verdict. If your agents end with a line such as `SIGNAL FAIL`, register a reader
for it:

```csharp
namespace HostApplication
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Packs;

    /// <summary>
    /// Reads the verdict from the last line that starts with SIGNAL.
    /// </summary>
    public sealed class SignalVerdictReader : IPackVerdictReader
    {
        public PackVerdictReading Read(string output, IReadOnlyList<string> verdicts)
        {
            ArgumentNullException.ThrowIfNull(output);
            string[] lines = output.Split('\n');
            string? last = lines.LastOrDefault(l => l.StartsWith("SIGNAL ", StringComparison.Ordinal));
            return new PackVerdictReading
            {
                Verdict = last?.Substring(7).Trim(),
                Findings = String.Join("\n", lines.Where(l => !l.StartsWith("SIGNAL ", StringComparison.Ordinal)))
            };
        }
    }
}
```

```csharp
using HostApplication;

TaskPackEvaluator evaluator = new TaskPackEvaluator();
evaluator.RegisterVerdictReader("signal", new SignalVerdictReader());
```

The pack asks for it with `"verdictReader": "signal"` in its grader. `Findings` is the output without the verdict line,
so that line is not counted as a finding.

## Telemetry

Without a sink, nothing is recorded. `JsonLinesTelemetrySink` writes a trace file that `waffle trace` can read. To store
records yourself, implement `ITelemetrySink`:

```csharp
namespace HostApplication
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Telemetry;

    /// <summary>
    /// Adds up how long the model took to answer.
    /// </summary>
    public sealed class LatencySink : ITelemetrySink
    {
        private readonly object _Lock = new object();
        private double _TotalMs = 0;
        private int _Attempts = 0;

        public double MeanMs
        {
            get { lock (_Lock) return _Attempts < 1 ? 0 : _TotalMs / _Attempts; }
        }

        public Task WriteAsync(IReadOnlyList<TelemetryRecord> records, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(records);
            foreach (TelemetryRecord record in records)
            {
                if (record is not AttemptTelemetry attempt || attempt.Status != TelemetryStatusEnum.Ok || attempt.DurationMs == null) continue;
                lock (_Lock)
                {
                    _TotalMs += attempt.DurationMs.Value;
                    _Attempts++;
                }
            }
            return Task.CompletedTask;
        }

        public Task CompleteAsync(CancellationToken token)
        {
            return Task.CompletedTask;
        }
    }
}
```

```csharp
using HostApplication;
using Waffle.Telemetry;

request.TelemetrySink = new LatencySink();
request.Telemetry = new TelemetryOptions { Level = TelemetryLevelEnum.Standard, CaptureContent = false };
```

A slow sink does not slow the run down, because records wait in a queue. A sink that fails adds a warning to the report.
The library also has an `ActivitySource` and a `Meter` with the name `Waffle` for OpenTelemetry.
[TELEMETRY.md](TELEMETRY.md) lists every record and field.

## Reports

```csharp
using Waffle.Reporting;

EvaluationReport current = await evaluator.RunAsync(request, null, token).ConfigureAwait(false);
string json = JsonReportWriter.Serialize(current);
EvaluationReport stored = JsonReportWriter.Deserialize(json);
foreach (DimensionResult dimension in stored.Dimensions)
    Console.WriteLine(dimension.Id + " " + dimension.Score + " " + dimension.Confidence.Label);
```

Store the JSON as it is. `MarkdownReportWriter` makes a text for people from the same object. To decide whether a new
model is worse than the old one, use `CompareAsync`, which pairs the cases and tests whether a difference is
significant, and do not compare two numbers yourself.
[LIBRARY.md](LIBRARY.md#comparing-replaying-validating-and-calibrating) shows it.

Reports write their findings in English. `report.Messages` has a code and values for each of those sentences, so you can
show them in another language or act on them. [REPORT_FORMAT.md](REPORT_FORMAT.md#codes-of-sentences) lists the codes.

## Stop, continue and resume

Cancel the token to stop a run. `RunAsync` then returns the incomplete report. It throws `OperationCanceledException`
only when it was still loading the suites.

With a journal, a run can continue later, also after a crash of your application:

```csharp
using Waffle.Reporting;

string file = "check.journal.jsonl";
bool started = System.IO.File.Exists(file);
using (FileRunJournal journal = new FileRunJournal(file))
{
    request.Journal = journal;
    EvaluationReport result = started
        ? await evaluator.ResumeAsync(request, journal, null, token).ConfigureAwait(false)
        : await evaluator.RunAsync(request, null, token).ConfigureAwait(false);
    Console.WriteLine(result.Complete ? "done" : result.IncompleteReason);
}
```

The request must have the same settings as the first one. `ResumeAsync` throws a `WaffleConfigurationException` that
names every difference. Finished trials are not sent again, and the scores are those of an uninterrupted run. Delete the
journal when the report is complete. It holds prompts and answers. To keep journals in a database, implement
`IRunJournal`, which appends one entry and reads all of them.

## Secrets

Waffle replaces the keys and header values of its own subjects and judges with `***` in telemetry. For the report, and
for secrets that only your application knows, list them:

```csharp
using Waffle.Subjects;

SubjectSpec spec = new SubjectSpec { Endpoint = "https://models.example.com/v1", Model = "m", ApiKeyEnv = "MODEL_KEY" };
SubjectBuildResult built = SubjectFactory.Create(spec, Environment.GetEnvironmentVariable);
request.Subject = built.Subject;
request.SecretValues.AddRange(built.SecretValues);
```

The second argument looks up a name, so it can also ask your secret store. A spec holds names and no keys, which makes
it safe to store. Error messages from an endpoint are cleaned with the same list.

Reports, journals and telemetry with content hold prompts and answers. Protect them like the data in your cases.
`request.RedactEndpoint` hides the address of the endpoint in the report.

## Versions

Waffle 0.2.0 is alpha. These rules hold between versions:

- The build of the package fails when a public member of 0.1.0 is missing or has changed, so code for 0.1.0 compiles
  with 0.2.0. Until 1.0, a later version may still break something, and the [changelog](../CHANGELOG.md) will say so.
- Reports are read by every later 1.x version of the format. New versions add fields and codes, so ignore the ones you
  do not know.
- Enums can get new values. Give a `switch` a default.
- Cases, checks and prompts can change with a version, and then a score changes without any change of the model. Each
  suite has a version and a hash in the report. `CompareAsync` warns when they differ. Evaluate the old model again
  after an update before you compare.
- A journal can be resumed only by the version that wrote it.

What an application can rely on is compiled and run for net8.0 and net10.0 by `scripts/test-consumer.sh`, against the
finished package. It includes every sample on this page.
