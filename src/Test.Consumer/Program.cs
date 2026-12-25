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
    using Waffle.Reporting;
    using Waffle.Subjects;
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
