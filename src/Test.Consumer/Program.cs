namespace Test.Consumer
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Runtime.InteropServices;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Hosting;
    using Waffle.Packs;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Suites;
    using Waffle.Telemetry;

    /// <summary>
    /// Uses Waffle the way another product would, through the package alone. Exit code 0 when every step holds.
    /// </summary>
    internal static class Program
    {
        private static int _Failures = 0;

        private static async Task<int> Main()
        {
            Console.WriteLine("Test.Consumer on " + RuntimeInformation.FrameworkDescription + ", Waffle.Eval " + typeof(WaffleEvaluator).Assembly.GetName().Version);
            using (CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromMinutes(2)))
            {
                await StepAsync("Evaluate through the host's handler, suite and grader", EvaluateAsync, cts.Token).ConfigureAwait(false);
                await StepAsync("Evaluate a subject written by the host", CustomSubjectAsync, cts.Token).ConfigureAwait(false);
                await StepAsync("Share one limit between runs", LimitAsync, cts.Token).ConfigureAwait(false);
                await StepAsync("Stop a run and resume it with the host's own sink, handler, limiter and journal", ResumeAsync, cts.Token).ConfigureAwait(false);
                await StepAsync("Grade pack tasks in the host's own workspace", PackAsync, cts.Token).ConfigureAwait(false);
                await StepAsync("Read a verdict the host's way and grade an answer without a workspace", OutputAsync, cts.Token).ConfigureAwait(false);
                await StepAsync("Tell a workspace that is away from a failed task", AwayAsync, cts.Token).ConfigureAwait(false);
                await StepAsync("Share one token budget between runs", BudgetAsync, cts.Token).ConfigureAwait(false);
                await StepAsync("Hold one lease for a run", LeaseAsync, cts.Token).ConfigureAwait(false);
                await StepAsync("Know where a request belongs, and that a seed is ignored", ContextAsync, cts.Token).ConfigureAwait(false);
                await StepAsync("Discover a context window and validate a suite", DiscoverAsync, cts.Token).ConfigureAwait(false);
                await StepAsync("Reject a bad setting with Waffle's own exception", BadSettingAsync, cts.Token).ConfigureAwait(false);
            }
            Console.WriteLine(_Failures == 0 ? "PASS" : "FAIL: " + _Failures + " step(s)");
            return _Failures == 0 ? 0 : 1;
        }

        private static async Task StepAsync(string name, Func<CancellationToken, Task> step, CancellationToken token)
        {
            try
            {
                await step(token).ConfigureAwait(false);
                Console.WriteLine("  ok    " + name);
            }
            catch (Exception ex)
            {
                _Failures++;
                Console.WriteLine("  FAIL  " + name + ": " + ex);
            }
        }

        private static void Expect(bool condition, string what)
        {
            if (!condition) throw new InvalidOperationException("Expected " + what);
        }

        private static WaffleEvaluator Evaluator()
        {
            WaffleEvaluator ret = new WaffleEvaluator();
            ret.Graders.Register(new HostGrader());
            return ret;
        }

        private static EvaluationRequest Request(ISubject subject)
        {
            EvaluationRequest r = new EvaluationRequest { Subject = subject, Dimensions = new List<string> { "reasoning.host" }, Variants = 1, Trials = 2, Seed = 7, RetryBaseDelayMs = 0 };
            r.SuiteSources.Add(new HostSuite());
            return r;
        }

        private static async Task EvaluateAsync(CancellationToken token)
        {
            using (HostEndpoint endpoint = new HostEndpoint())
            {
                SubjectSpec spec = new SubjectSpec { Endpoint = "http://host.internal/v1", Model = "host-model", Transport = endpoint };
                SubjectBuildResult built = SubjectFactory.Create(spec, name => null);
                using (ISubject subject = built.Subject ?? throw new InvalidOperationException("No subject."))
                {
                    EvaluationReport report = await Evaluator().RunAsync(Request(subject), null, token).ConfigureAwait(false);
                    Expect(report.Complete, "a complete report: " + report.IncompleteReason);
                    Expect(report.Cases.Count == 2, "two cases, got " + report.Cases.Count);
                    Expect(report.Cases.Single(c => c.Template == "reasoning.host.known").Score == 1, "the known fact to pass");
                    Expect(report.Cases.Single(c => c.Template == "reasoning.host.unknown").Score == 0, "the unknown fact to fail");
                    Expect(report.Usage.InputTokens == 48 && endpoint.Requests == 4, "four requests of 12 input tokens");
                    EvaluationReport again = JsonReportWriter.Deserialize(JsonReportWriter.Serialize(report));
                    Expect(again.ConfigurationHash == report.ConfigurationHash && again.Overall.Score == report.Overall.Score, "the report to survive JSON");
                }
                Expect(!endpoint.Disposed, "the host's handler to stay open");
            }
        }

        private static async Task CustomSubjectAsync(CancellationToken token)
        {
            using (HostSubject subject = new HostSubject())
            {
                EvaluationReport report = await Evaluator().RunAsync(Request(subject), null, token).ConfigureAwait(false);
                Expect(report.Complete && report.Overall.Score == 1, "a perfect score, got " + report.Overall.Score);
            }
        }

        private static async Task LimitAsync(CancellationToken token)
        {
            HostConcurrencyLimiter limiter = new HostConcurrencyLimiter(1, 1);
            IDisposable held = await limiter.AcquireAsync(new ConcurrencyRequest { Host = "gpu" }, token).ConfigureAwait(false);
            Task<IDisposable> waiting = limiter.AcquireAsync(new ConcurrencyRequest { Host = "gpu" }, token);
            Expect(!waiting.IsCompleted, "the second request to wait");
            held.Dispose();
            (await waiting.ConfigureAwait(false)).Dispose();
        }

        private static async Task ResumeAsync(CancellationToken token)
        {
            using (HostEndpoint endpoint = new HostEndpoint())
            using (HostLimiter limiter = new HostLimiter())
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                SubjectSpec spec = new SubjectSpec { Endpoint = "http://host.internal/v1", Model = "host-model", ApiKey = "host-secret-key", Transport = endpoint };
                using (ISubject subject = SubjectFactory.Create(spec, name => null).Subject ?? throw new InvalidOperationException("No subject."))
                {
                    EvaluationReport whole = await Evaluator().RunAsync(Request(subject), null, token).ConfigureAwait(false);
                    int needed = endpoint.Requests;

                    HostJournal journal = new HostJournal();
                    HostTelemetrySink first = new HostTelemetrySink();
                    EvaluationRequest request = Request(subject);
                    request.Concurrency = 1;
                    request.Limiter = limiter;
                    request.Journal = journal;
                    request.TelemetrySink = first;
                    request.Telemetry = new TelemetryOptions { Level = TelemetryLevelEnum.Full };
                    WaffleEvaluator evaluator = Evaluator();
                    evaluator.Events.TrialMeasured = m => stop.Cancel();
                    EvaluationReport stopped = await evaluator.RunAsync(request, null, stop.Token).ConfigureAwait(false);
                    int before = endpoint.Requests - needed;
                    Expect(!stopped.Complete && before > 0 && before < needed, "the run to stop early, after " + before + " of " + needed + " requests");

                    HostTelemetrySink second = new HostTelemetrySink();
                    request.TelemetrySink = second;
                    EvaluationReport resumed = await Evaluator().ResumeAsync(request, journal, null, token).ConfigureAwait(false);
                    Expect(resumed.Complete && resumed.RunId == stopped.RunId, "the same run to be complete: " + resumed.IncompleteReason);
                    Expect(resumed.Overall.Score == whole.Overall.Score && resumed.ConfigurationHash == whole.ConfigurationHash, "the score of an uninterrupted run, " + whole.Overall.Score + ", got " + resumed.Overall.Score);
                    Expect(resumed.Cases.Select(c => c.CaseId + c.Score).SequenceEqual(whole.Cases.Select(c => c.CaseId + c.Score)), "the same cases");
                    Expect(endpoint.Requests - needed == needed, "no request twice, got " + (endpoint.Requests - needed) + " for " + needed);
                    Expect(limiter.Given == needed && limiter.AllReturned, "one place for each request, all returned, got " + limiter.Given);

                    List<TelemetryRecord> records = first.Records().Concat(second.Records()).ToList();
                    Expect(first.Completed && second.Completed, "both sinks to be completed");
                    Expect(records.All(r => r.RunId == resumed.RunId), "the records to name the run");
                    Expect(records.OfType<AttemptTelemetry>().Count(a => a.Status == TelemetryStatusEnum.Ok) == needed, "one record for each answered request");
                    Expect(records.OfType<EventTelemetry>().Any(e => e.EventType == TelemetryEventEnum.Resumed), "a record that says the run was resumed");
                    Expect(!records.Any(r => TelemetryJson.ToText(r).Contains("host-secret-key", StringComparison.Ordinal)), "the key in no record");
                }
            }
        }

        private static async Task PackAsync(CancellationToken token)
        {
            const string manifest = @"{ ""schemaVersion"": ""1.0"", ""id"": ""host"", ""name"": ""Host"", ""version"": 1, ""domain"": ""code"", ""description"": ""From the host."",
  ""fixture"": { ""path"": ""fixture"" }, ""tasks"": [
    { ""id"": ""bytes"", ""title"": ""Bytes"", ""prompt"": ""Write new."", ""grader"": { ""type"": ""byteComparison"", ""files"": [ { ""path"": ""value.txt"", ""expected"": ""expected.txt"" } ] } },
    { ""id"": ""command"", ""title"": ""Command"", ""prompt"": ""Write new."", ""grader"": { ""type"": ""command"", ""commands"": [ { ""executable"": ""same"", ""arguments"": [ ""value.txt"", ""new"" ] } ] } } ] }";
            Dictionary<string, byte[]> files = new Dictionary<string, byte[]>
            {
                { "waffle-pack.json", Encoding.UTF8.GetBytes(manifest) },
                { "fixture/value.txt", Encoding.UTF8.GetBytes("old\n") },
                { "expected.txt", Encoding.UTF8.GetBytes("new\n") }
            };
            TaskPack pack = TaskPackLoader.FromFiles(files);
            TaskPackEvaluator packs = new TaskPackEvaluator { AllowCommands = true };
            foreach (string task in new string[] { "bytes", "command" })
            {
                await using (MemoryWorkspace workspace = new MemoryWorkspace())
                {
                    PreparedTask prepared = await packs.PrepareTaskAsync(pack, task, workspace, token).ConfigureAwait(false);
                    Expect(prepared.Prompt.Contains("Write new.", StringComparison.Ordinal), "the prompt, got " + prepared.Prompt);
                    TaskResult before = await packs.GradeTaskAsync(pack, task, workspace, "", token).ConfigureAwait(false);
                    Expect(before.Outcome == TaskOutcomeEnum.Failed, task + " to fail untouched, got " + before.Outcome + " " + before.Reason);
                    await workspace.WriteAsync("value.txt", Encoding.UTF8.GetBytes("new\n"), token).ConfigureAwait(false);
                    TaskResult after = await packs.GradeTaskAsync(pack, task, workspace, "done", token).ConfigureAwait(false);
                    Expect(after.Outcome == TaskOutcomeEnum.Passed, task + " to pass, got " + after.Outcome + " " + after.Reason);
                    Expect((workspace.Commands > 0) == (task == "command"), "commands to run in the host's workspace only");
                }
            }
            bool refused = false;
            try
            {
                await using (MemoryWorkspace workspace = new MemoryWorkspace()) await new TaskPackEvaluator().GradeTaskAsync(pack, "command", workspace, "", token).ConfigureAwait(false);
            }
            catch (CommandsNotAllowedException)
            {
                refused = true;
            }
            Expect(refused, "commands to be refused by default");
        }

        private static TaskPack ReviewPack()
        {
            const string manifest = @"{ ""schemaVersion"": ""1.0"", ""id"": ""review"", ""name"": ""Review"", ""version"": 1, ""domain"": ""review"", ""description"": ""From the host."", ""verdicts"": [ ""PASS"", ""FAIL"" ], ""fixture"": { ""path"": ""fixture"" },
  ""tasks"": [ { ""id"": ""r"", ""title"": ""Review"", ""prompt"": ""Review it."", ""grader"": { ""type"": ""seededSet"", ""verdictReader"": ""signal"", ""expectedVerdicts"": [ ""FAIL"" ] } } ] }";
            return TaskPackLoader.FromFiles(new Dictionary<string, byte[]> { { "waffle-pack.json", Encoding.UTF8.GetBytes(manifest) }, { "fixture/change.txt", Encoding.UTF8.GetBytes("x\n") } });
        }

        private static async Task OutputAsync(CancellationToken token)
        {
            TaskPack pack = ReviewPack();
            TaskPackEvaluator packs = new TaskPackEvaluator();
            Expect(!pack.Manifest.Tasks[0].NeedsWorkspace && packs.DescribeTask(pack, "r").Prompt.Contains("Review it.", StringComparison.Ordinal), "a prompt without a workspace");
            TaskResult result = await packs.GradeOutputAsync(pack, "r", "SIGNAL FAIL", token).ConfigureAwait(false);
            Expect(result.Outcome == TaskOutcomeEnum.CouldNotRun, "no result without the reader, got " + result.Outcome);
            packs.RegisterVerdictReader("signal", new HostVerdictReader());
            result = await packs.GradeOutputAsync(pack, "r", "One bug.\nSIGNAL FAIL", token).ConfigureAwait(false);
            Expect(result.Outcome == TaskOutcomeEnum.Passed, "the expected verdict to pass, got " + result.Outcome + " " + result.Reason);
            result = await packs.GradeOutputAsync(pack, "r", "SIGNAL PASS", token).ConfigureAwait(false);
            Expect(result.Outcome == TaskOutcomeEnum.Failed && result.Reason!.Contains("PASS", StringComparison.Ordinal), "the wrong verdict to be named, got " + result.Reason);
        }

        private static async Task AwayAsync(CancellationToken token)
        {
            const string manifest = @"{ ""schemaVersion"": ""1.0"", ""id"": ""away"", ""name"": ""Away"", ""version"": 1, ""domain"": ""code"", ""description"": ""From the host."",
  ""fixture"": { ""path"": ""fixture"" }, ""tasks"": [ { ""id"": ""t"", ""title"": ""T"", ""prompt"": ""Write new."", ""grader"": { ""type"": ""byteComparison"", ""files"": [ { ""path"": ""value.txt"", ""expected"": ""expected.txt"" } ] } } ] }";
            TaskPack pack = TaskPackLoader.FromFiles(new Dictionary<string, byte[]> { { "waffle-pack.json", Encoding.UTF8.GetBytes(manifest) }, { "fixture/value.txt", Encoding.UTF8.GetBytes("old\n") }, { "expected.txt", Encoding.UTF8.GetBytes("new\n") } });
            TaskPackEvaluator packs = new TaskPackEvaluator();
            BareWorkspace workspace = new BareWorkspace();
            await packs.PrepareTaskAsync(pack, "t", workspace, token).ConfigureAwait(false);
            workspace.Away = true;
            TaskResult result = await packs.GradeTaskAsync(pack, "t", workspace, "", token).ConfigureAwait(false);
            Expect(result.Outcome == TaskOutcomeEnum.CouldNotRun, "a workspace that is away to give no result, got " + result.Outcome);
            Expect((await packs.PrepareTaskAsync(pack, "t", workspace, token).ConfigureAwait(false)).Problem != null, "a problem from preparing");
            workspace.Away = false;
            result = await packs.GradeTaskAsync(pack, "t", workspace, "", token).ConfigureAwait(false);
            Expect(result.Outcome == TaskOutcomeEnum.Failed, "the untouched file to fail, got " + result.Outcome);
        }

        private static async Task BudgetAsync(CancellationToken token)
        {
            SharedTokenBudget budget = new SharedTokenBudget(300, null);
            using (HostSubject subject = new HostSubject())
            {
                List<EvaluationReport> reports = new List<EvaluationReport>();
                for (int i = 0; i < 2; i++)
                {
                    EvaluationRequest r = Request(subject);
                    r.Concurrency = 1;
                    r.Trials = i == 0 ? 1 : 20;
                    r.TokenBudget = budget;
                    reports.Add(await Evaluator().RunAsync(r, null, token).ConfigureAwait(false));
                }
                Expect(reports[0].Complete && !reports[1].Complete, "the second run to stop: " + reports[1].IncompleteReason);
                Expect(budget.InputTokens + budget.OutputTokens <= 300, "300 tokens at most, got " + (budget.InputTokens + budget.OutputTokens));
            }
        }

        private static async Task LeaseAsync(CancellationToken token)
        {
            CountingLimiter limiter = new CountingLimiter();
            using (HostSubject subject = new HostSubject())
            {
                foreach (LimiterScopeEnum scope in new LimiterScopeEnum[] { LimiterScopeEnum.Run, LimiterScopeEnum.Request })
                {
                    int before = limiter.Leases;
                    EvaluationRequest r = Request(subject);
                    r.Limiter = limiter;
                    r.LimiterScope = scope;
                    Expect((await Evaluator().RunAsync(r, null, token).ConfigureAwait(false)).Complete, "a complete run");
                    Expect(limiter.Leases - before == (scope == LimiterScopeEnum.Run ? 1 : 4), scope + " to take another number of leases than " + (limiter.Leases - before));
                }
                PerformanceRequest p = new PerformanceRequest { Subject = subject, Limiter = limiter, Probes = new List<string> { PerformanceProbes.Latency }, Settings = new Waffle.Configuration.RunSettings { WarmupIterations = 0, Repetitions = 1 } };
                PerformanceResult measured = await new PerformanceEvaluator().RunAsync(p, null, token).ConfigureAwait(false);
                Expect(measured.Warnings.Any(w => w.Contains("limiter", StringComparison.Ordinal)), "a warning that the host was not kept free");
            }
        }

        private static async Task ContextAsync(CancellationToken token)
        {
            using (HostSubject subject = new HostSubject())
            {
                EvaluationRequest r = Request(subject);
                r.RunId = "nightly";
                r.Labels["team"] = "blue";
                r.Sampling.Seed = 3;
                EvaluationReport report = await Evaluator().RunAsync(r, null, token).ConfigureAwait(false);
                HashSet<string?> keys = report.Cases.Select(c => (string?)RequestContext.KeyOf("nightly", c.CaseId)).ToHashSet();
                Expect(subject.Contexts.Count == 4 && subject.Contexts.All(c => c != null && c.Purpose == RequestPurposeEnum.Subject && c.RunId == "nightly" && c.Labels["team"] == "blue" && keys.Contains(c.CaseKey)), "a context with every request");
                Expect(report.Warnings.Any(w => w.Contains("sampling seed", StringComparison.Ordinal)), "a warning about the seed");
            }
        }

        private static async Task DiscoverAsync(CancellationToken token)
        {
            using (HostSubject subject = new HostSubject())
            {
                PerformanceRequest p = new PerformanceRequest { Subject = subject, Probes = new List<string> { PerformanceProbes.ContextWindow } };
                PerformanceResult measured = await new PerformanceEvaluator().RunAsync(p, null, token).ConfigureAwait(false);
                Expect(measured.ContextWindow!.Findings.Single().Tokens == 8192, "the size that the host's endpoint reports");
            }
            SuiteValidationResult valid = await Evaluator().ValidateSuiteSourceAsync(new HostSuite(), token).ConfigureAwait(false);
            Expect(valid.Valid && valid.Suites == 1 && valid.Templates == 2, "a valid suite: " + String.Join("; ", valid.Errors));
            SubjectException busy = new SubjectException("Busy.", new TimeoutException(), 429, true, TimeSpan.FromSeconds(1));
            Expect(busy.RetryAfter != null && busy.InnerException != null, "a delay and a cause");
        }

        private static Task BadSettingAsync(CancellationToken token)
        {
            try
            {
                new EvaluationRequest { Trials = 0 }.ToString();
            }
            catch (WaffleConfigurationException)
            {
                return Task.CompletedTask;
            }
            throw new InvalidOperationException("Expected zero trials to be refused.");
        }
    }
}
