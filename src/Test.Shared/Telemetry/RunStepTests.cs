namespace Test.Shared.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Packs;
    using Test.Shared.Runs;
    using Test.Shared.Subjects;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Packs;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Telemetry;

    /// <summary>
    /// The performance and packs steps of an evaluation: when they run, what they leave alone and what happens when they fail.
    /// </summary>
    public static class RunStepTests
    {
        private const string _Suite = "Run-Steps";
        private const string _Performance = "\"performance\":{\"warmupIterations\":0,\"repetitions\":1,\"inputTokens\":[200],\"outputTokens\":16}";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Steps of a run", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Alone", "The steps change no score, no case and no configuration hash", AloneAsync),
                new TestCaseDescriptor(_Suite, "NotGiven", "A step without what it needs is a warning, and so is a request without its step", NotGivenAsync),
                new TestCaseDescriptor(_Suite, "Skipped", "A step that the host leaves out gives the host's reason once, also when the step was given", SkippedAsync),
                new TestCaseDescriptor(_Suite, "Limits", "The limits of the packs step replace those of the profile", LimitsAsync),
                new TestCaseDescriptor(_Suite, "Markdown", "The Markdown report has both sections, and neither without the steps", MarkdownAsync),
                new TestCaseDescriptor(_Suite, "Failing", "A step that fails or is refused keeps the results of the cases and of the other step", FailingAsync),
                new TestCaseDescriptor(_Suite, "Stopped", "A run that was stopped does not begin the steps", StoppedAsync),
                new TestCaseDescriptor(_Suite, "CanceledStep", "Canceling during a step keeps the results of the cases", CanceledStepAsync),
                new TestCaseDescriptor(_Suite, "Json", "The sections survive JSON and are left out when there are none", JsonAsync),
                new TestCaseDescriptor(_Suite, "Private", "The sections hold no secret and no endpoint that must be hidden", PrivateAsync),
                new TestCaseDescriptor(_Suite, "Guards", "Properties refuse null and values out of range", GuardsAsync)
            });
        }

        private static async Task AloneAsync(CancellationToken token)
        {
            using (RecordingSubject subject = new RecordingSubject())
            using (FakeAgent agent = RecordedRuns.Agent())
            {
                EvaluationReport with = await RunFixture.RunAsync(Request(subject, agent), token).ConfigureAwait(false);
                EvaluationRequest plain = RunFixture.Request(subject);
                EvaluationReport without = await RunFixture.RunAsync(plain, token).ConfigureAwait(false);
                CoreAssert.True(with.Performance != null && with.Packs != null, "steps: " + String.Join("; ", with.Warnings));
                CoreAssert.True(without.Performance == null && without.Packs == null, "sections without steps");
                CoreAssert.Equal(without.ConfigurationHash, with.ConfigurationHash, "configuration hash");
                CoreAssert.Equal(without.Overall.Score, with.Overall.Score, "score");
                CoreAssert.Equal(Cases(without), Cases(with), "cases");
                CoreAssert.True(with.Complete, "complete");
                CoreAssert.Equal(without.Usage.Requests, with.Usage.Requests, "requests of the steps are not requests of the cases");
            }
        }

        private static async Task NotGivenAsync(CancellationToken token)
        {
            using (RecordingSubject subject = new RecordingSubject())
            using (FakeAgent agent = RecordedRuns.Agent())
            {
                EvaluationRequest request = Request(subject, agent);
                request.Performance = null;
                request.Packs = null;
                EvaluationReport report = await RunFixture.RunAsync(request, token).ConfigureAwait(false);
                CoreAssert.True(report.Performance == null && report.Packs == null && report.Complete, "sections");
                Warned(report, "EvaluationRequest.Performance was not given", "EvaluationRequest.Packs was not given");

                request = Request(subject, agent);
                request.Profile = RunFixture.Profile("\"judging\":{},\"performance\":{\"enabled\":false}");
                report = await RunFixture.RunAsync(request, token).ConfigureAwait(false);
                CoreAssert.True(report.Performance == null && report.Packs == null && agent.Calls == 0, "a step ran that was not turned on");
                Warned(report, "EvaluationRequest.Performance was given", "EvaluationRequest.Packs was given");
            }
        }

        private static async Task SkippedAsync(CancellationToken token)
        {
            using (RecordingSubject subject = new RecordingSubject())
            using (FakeAgent agent = RecordedRuns.Agent())
            {
                EvaluationRequest request = Request(subject, agent);
                request.Performance = null;
                request.SkippedSteps[RunStepEnum.Performance] = "the host says no";
                request.SkippedSteps[RunStepEnum.Packs] = "nobody allowed it";
                EvaluationReport report = await RunFixture.RunAsync(request, token).ConfigureAwait(false);
                CoreAssert.True(report.Performance == null && report.Packs == null && report.Complete && agent.Calls == 0, "a skipped step ran");
                CoreAssert.Equal(1, report.Warnings.Count(w => w == "The performance step did not run: the host says no."), "performance warning");
                CoreAssert.Equal(1, report.Warnings.Count(w => w == "The packs step did not run: nobody allowed it."), "packs warning");
                CoreAssert.True(!report.Warnings.Any(w => w.Contains("EvaluationRequest.", StringComparison.Ordinal)), "the reason replaces the hint for developers");

                request = RunFixture.Request(subject);
                request.SkippedSteps[RunStepEnum.Packs] = "nobody allowed it";
                report = await RunFixture.RunAsync(request, token).ConfigureAwait(false);
                CoreAssert.True(!report.Warnings.Any(w => w.Contains("packs step", StringComparison.Ordinal)), "a reason for a step that is off is not a warning");
            }
        }

        private static async Task LimitsAsync(CancellationToken token)
        {
            using (RecordingSubject subject = new RecordingSubject())
            using (FakeAgent agent = RecordedRuns.Agent())
            {
                EvaluationRequest request = Request(subject, agent);
                request.Profile = RunFixture.Profile("\"packs\":{\"trials\":4,\"concurrency\":1,\"limits\":{\"maxRequests\":3}}");
                request.Performance = null;
                EvaluationReport report = await RunFixture.RunAsync(request, token).ConfigureAwait(false);
                CoreAssert.True(report.Packs!.Requests <= 3 && !report.Packs.Complete, "the limit of the profile");
                request = Request(subject, agent);
                request.Performance = null;
                request.Profile = RunFixture.Profile("\"packs\":{\"trials\":4,\"concurrency\":1,\"limits\":{\"maxRequests\":3}}");
                request.Packs!.Limits = new RunLimits { MaxRequests = 1 };
                report = await RunFixture.RunAsync(request, token).ConfigureAwait(false);
                CoreAssert.True(report.Packs!.Requests == 1 && !report.Packs.Complete && report.Complete, "the limit of the request, got " + report.Packs.Requests);
            }
        }

        private static async Task MarkdownAsync(CancellationToken token)
        {
            using (RecordingSubject subject = new RecordingSubject())
            using (FakeAgent agent = RecordedRuns.Agent())
            {
                EvaluationReport report = await RunFixture.RunAsync(Request(subject, agent), token).ConfigureAwait(false);
                report.Performance!.Warnings.Add("one\n# two");
                report.Performance.Workloads[0].Name = "a|b";
                report.Packs!.StopReason = "limit\n# three";
                report.Packs.Complete = false;
                string text = MarkdownReportWriter.Render(report);
                foreach (string part in new string[] { "## Performance\n\nThis step never enters a score.", "| a\\|b | 1 | 0 |", "- Warning: one # two\n", "**Incomplete: limit # three**", "## Task packs\n\nThis step never enters a score.", "Content hash " + report.Packs.Packs[0].ContentHash, "| Task | Pass rate |" })
                    CoreAssert.True(text.Contains(part, StringComparison.Ordinal), "no '" + part + "' in " + text);
                CoreAssert.True(text.IndexOf("## Performance", StringComparison.Ordinal) < text.IndexOf("## Task packs", StringComparison.Ordinal) && text.IndexOf("## Task packs", StringComparison.Ordinal) < text.IndexOf("## Usage and cost", StringComparison.Ordinal), "order");
                report.Performance = null;
                report.Packs = null;
                text = MarkdownReportWriter.Render(report);
                CoreAssert.True(!text.Contains("## Performance", StringComparison.Ordinal) && !text.Contains("## Task packs", StringComparison.Ordinal), "sections without steps");
            }
        }

        private static async Task FailingAsync(CancellationToken token)
        {
            using (RecordingSubject subject = new RecordingSubject())
            using (FakeAgent agent = RecordedRuns.Agent())
            {
                string expected = Cases(await RunFixture.RunAsync(RunFixture.Request(subject), token).ConfigureAwait(false));

                // The host's code raises something Waffle does not know.
                MemoryTelemetrySink sink = new MemoryTelemetrySink();
                EvaluationRequest request = Request(subject, agent);
                request.Performance!.Probes = new List<string> { PerformanceProbes.Latency };
                request.Performance.Subject = new RecordingSubject((r, t) => throw new InvalidOperationException("the host broke"));
                request.Packs!.Workspaces = new BrokenWorkspaces();
                request.TelemetrySink = sink;
                EvaluationReport report = await RunFixture.RunAsync(request, token).ConfigureAwait(false);
                CoreAssert.Equal(expected, Cases(report), "cases after broken steps");
                CoreAssert.True(report.Complete, "complete");
                TelemetryAssert.Tree(sink.Records());

                // The subject of the run cannot do pack tasks, and no other was given.
                request = Request(subject, agent);
                request.Packs!.Subject = null;
                sink = new MemoryTelemetrySink();
                request.TelemetrySink = sink;
                report = await RunFixture.RunAsync(request, token).ConfigureAwait(false);
                CoreAssert.Equal(expected, Cases(report), "cases after a refused step");
                CoreAssert.True(report.Performance != null && report.Packs == null, "the other step has its result");
                Warned(report, "The packs step failed", "PackStepRequest.Subject");
                CoreAssert.True(TelemetryAssert.Final<EventTelemetry>(sink.Records()).Any(e => e.EventType == TelemetryEventEnum.Error && e.Message!.Contains("packs step failed", StringComparison.Ordinal)), "no event");
                TelemetryAssert.Tree(sink.Records());

                if (!PackBuilder.HasShell) return;
                request = Request(subject, agent);
                request.Packs!.AllowCommands = false;
                int before = agent.Calls;
                report = await RunFixture.RunAsync(request, token).ConfigureAwait(false);
                CoreAssert.True(report.Packs == null && agent.Calls == before, "the agent worked without consent to run commands");
                Warned(report, "runs commands", "content hash");
                CoreAssert.Equal(expected, Cases(report), "cases without consent");
            }
        }

        private static async Task StoppedAsync(CancellationToken token)
        {
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
            using (RecordingSubject subject = new RecordingSubject(async (r, t) =>
            {
                await stop.CancelAsync().ConfigureAwait(false);
                return RecordingSubject.Red();
            }))
            using (FakeAgent agent = RecordedRuns.Agent())
            {
                EvaluationRequest request = Request(subject, agent);
                request.Concurrency = 1;
                EvaluationReport report = await RunFixture.RunAsync(request, stop.Token).ConfigureAwait(false);
                CoreAssert.True(!report.Complete && report.Performance == null && report.Packs == null && agent.Calls == 0, "a step ran after the stop");
                Warned(report, "The performance step did not run", "The packs step did not run");
            }
        }

        private static async Task CanceledStepAsync(CancellationToken token)
        {
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
            using (RecordingSubject subject = new RecordingSubject())
            using (FakeAgent agent = new FakeAgent(async (r, call, t) =>
            {
                await stop.CancelAsync().ConfigureAwait(false);
                await Task.Delay(Timeout.Infinite, t).ConfigureAwait(false);
                return "";
            }))
            {
                string expected = Cases(await RunFixture.RunAsync(RunFixture.Request(subject), token).ConfigureAwait(false));
                MemoryTelemetrySink sink = new MemoryTelemetrySink();
                EvaluationRequest request = Request(subject, agent);
                request.TelemetrySink = sink;
                EvaluationReport report = await RunFixture.RunAsync(request, stop.Token).ConfigureAwait(false);
                CoreAssert.Equal(expected, Cases(report), "cases");
                CoreAssert.True(report.Performance != null && report.Packs == null, "sections");
                Warned(report, "The packs step was stopped");
                TelemetryAssert.Tree(sink.Records());
                CoreAssert.True(sink.Completed, "the sink was not completed");
            }
        }

        private static async Task JsonAsync(CancellationToken token)
        {
            using (RecordingSubject subject = new RecordingSubject())
            using (FakeAgent agent = RecordedRuns.Agent())
            {
                EvaluationReport report = await RunFixture.RunAsync(Request(subject, agent), token).ConfigureAwait(false);
                string json = JsonReportWriter.Serialize(report);
                EvaluationReport again = JsonReportWriter.Deserialize(json);
                CoreAssert.Equal(json, JsonReportWriter.Serialize(again), "read and written again");
                CoreAssert.True(again.Performance!.Samples.Count == report.Performance!.Samples.Count && again.Packs!.Packs.Single().Tasks.Count == report.Packs!.Packs.Single().Tasks.Count, "sections");
                json = JsonReportWriter.Serialize(await RunFixture.RunAsync(RunFixture.Request(subject), token).ConfigureAwait(false));
                again = JsonReportWriter.Deserialize(json);
                CoreAssert.True(again.Performance == null && again.Packs == null, "sections without steps");
            }
        }

        private static async Task PrivateAsync(CancellationToken token)
        {
            string host = "";
            EvaluationReport report = await RecordedRuns.EverythingAsync(null, null, r =>
            {
                r.SecretValues.AddRange(RecordedRuns.Canaries);
                r.RedactEndpoint = true;
                host = new Uri(r.Subject!.Info.Endpoint!).Authority;
            }, token).ConfigureAwait(false);
            CoreAssert.True(report.Performance != null && report.Packs != null && host.Length > 0, "steps: " + String.Join("; ", report.Warnings));
            string json = JsonReportWriter.Serialize(report);
            foreach (string secret in RecordedRuns.Canaries.Append(host)) CoreAssert.True(!json.Contains(secret, StringComparison.Ordinal), secret + " is in the report");
        }

        private static Task GuardsAsync(CancellationToken token)
        {
            foreach (Action bad in new Action[]
            {
                () => new PackStepRequest { Packs = null! }, () => new PackStepRequest { Packs = new List<TaskPack> { null! } }, () => new PackStepRequest { Tasks = null! }, () => new PackStepRequest { Tasks = new List<string> { null! } },
                () => new PackStepRequest { Workspaces = null! }, () => new PackStepRequest { DefaultTimeoutSeconds = 0 }, () => new PackStepRequest { DefaultTimeoutSeconds = 86401 },
                () => new EvaluationRequest { SkippedSteps = null! }, () => new EvaluationRequest { SkippedSteps = new Dictionary<RunStepEnum, string> { [RunStepEnum.Packs] = " " } }, () => new EvaluationRequest { SkippedSteps = new Dictionary<RunStepEnum, string> { [RunStepEnum.Packs] = null! } },
                () => new PackEvaluationRequest { SecretValues = null! }, () => new PackEvaluationRequest { Labels = null! }, () => new PerformanceRequest { Labels = null! }, () => new PerformanceRequest { SecretValues = null! }
            })
            {
                bool refused = false;
                try
                {
                    bad();
                }
                catch (Exception e) when (e is ArgumentException || e is WaffleException)
                {
                    refused = true;
                }
                CoreAssert.True(refused, "a bad value was accepted");
            }
            CoreAssert.True(new PackStepRequest { DefaultTimeoutSeconds = 86400 }.DefaultTimeoutSeconds == 86400 && new PackStepRequest { DefaultTimeoutSeconds = 1 }.DefaultTimeoutSeconds == 1, "limits");
            return Task.CompletedTask;
        }

        private static EvaluationRequest Request(ISubject subject, IEpisodeSubject agent)
        {
            EvaluationRequest request = RunFixture.Request(subject);
            request.Profile = RunFixture.Profile(_Performance + ",\"packs\":{\"trials\":1}");
            request.Performance = new PerformanceRequest { Probes = new List<string> { PerformanceProbes.Latency } };
            request.Packs = new PackStepRequest { Packs = new List<TaskPack> { RecordedRuns.Pack() }, Subject = agent, AllowCommands = PackBuilder.HasShell };
            return request;
        }

        private static string Cases(EvaluationReport report)
        {
            return String.Join("\n", report.Cases.Select(c => c.CaseId + " " + c.Score + " " + String.Join(",", c.Trials.Select(t => t.Status + " " + t.Score))));
        }

        private static void Warned(EvaluationReport report, params string[] texts)
        {
            foreach (string text in texts) CoreAssert.True(report.Warnings.Any(w => w.Contains(text, StringComparison.Ordinal)), "no warning says '" + text + "': " + String.Join("; ", report.Warnings));
        }
    }
}
