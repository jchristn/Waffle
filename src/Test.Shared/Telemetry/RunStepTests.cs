namespace Test.Shared.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Packs;
    using Test.Shared.Performance;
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
                new TestCaseDescriptor(_Suite, "WholeRun", "Limits of the whole run leave the steps what the cases did not use", WholeRunAsync),
                new TestCaseDescriptor(_Suite, "ResumeComplete", "A resumed run keeps a performance result it already has and sends nothing for it", ResumeCompleteAsync),
                new TestCaseDescriptor(_Suite, "ResumePartial", "A performance step that was stopped is measured again, and what it used still counts", ResumePartialAsync),
                new TestCaseDescriptor(_Suite, "ResumeErrors", "Repeating trials that errored measures again, because the endpoint was in trouble", ResumeErrorsAsync),
                new TestCaseDescriptor(_Suite, "FailingEndpoint", "An endpoint that fails during the step leaves the scores, a coded warning and samples without a result", FailingEndpointAsync),
                new TestCaseDescriptor(_Suite, "HostConcurrency", "Workloads with more simultaneous requests than the host allows are skipped with the reason", HostConcurrencyAsync),
                new TestCaseDescriptor(_Suite, "Progress", "The step reports its progress to the request", ProgressAsync),
                new TestCaseDescriptor(_Suite, "Content", "Bodies and error texts can be taken out, also where a reason repeats them", ContentAsync),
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
                // The selection says something only about cases, and `quick` is there when nobody asked for any.
                CoreAssert.True(text.Contains("| Selection |", StringComparison.Ordinal) && !text.Contains("| Steps |", StringComparison.Ordinal), "a report with cases names its selection");
                List<CaseResult> cases = report.Cases;
                report.Cases = new List<CaseResult>();
                text = MarkdownReportWriter.Render(report);
                CoreAssert.True(text.Contains("| Steps | performance, task packs |", StringComparison.Ordinal) && !text.Contains("| Selection |", StringComparison.Ordinal), "a report without cases says what ran: " + text);
                CoreAssert.Equal("performance,packs", String.Join(",", ReportSteps.Of(report)), "steps");
                report.Cases = cases;
                report.Performance = null;
                CoreAssert.Equal("behavior,packs", String.Join(",", ReportSteps.Of(report)), "steps with cases");
                report.Packs = null;
                CoreAssert.True(ReportSteps.WithoutCases(new EvaluationReport()) == null && ReportSteps.WithoutCases(report) == null, "the selection stays");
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
            string machine = MarkdownReportWriter.Render(report).Split('\n').Single(l => l.StartsWith("| Machine |", StringComparison.Ordinal));
            CoreAssert.True(report.Provenance.Machine == "" && report.Provenance.Os.Length > 0 && machine.StartsWith("| Machine | " + report.Provenance.Os.Substring(0, 5), StringComparison.Ordinal), "the name of the computer: " + machine);
            EvaluationReport open = await RunFixture.RunAsync(RunFixture.Request(new RecordingSubject()), token).ConfigureAwait(false);
            CoreAssert.Equal(Environment.MachineName, open.Provenance.Machine, "without the option it is there");
        }

        // The cases of the fixture send one request each; the steps come after them.
        private static async Task WholeRunAsync(CancellationToken token)
        {
            using (RecordingSubject subject = new RecordingSubject())
            using (FakeAgent agent = RecordedRuns.Agent())
            {
                EvaluationReport plain = await RunFixture.RunAsync(RunFixture.Request(subject), token).ConfigureAwait(false);
                long cases = plain.Usage.Requests;
                foreach (bool whole in new bool[] { false, true })
                {
                    EvaluationRequest request = Measuring(subject);
                    request.MaxRequests = cases + 2;
                    request.LimitsCoverSteps = whole;
                    EvaluationReport report = await RunFixture.RunAsync(request, token).ConfigureAwait(false);
                    CoreAssert.True(report.Complete && report.Overall.Score == plain.Overall.Score && Cases(report) == Cases(plain), "the cases, " + String.Join("; ", report.Warnings));
                    CoreAssert.Equal(whole ? 2L : 5L, report.Performance!.Usage.Requests, "requests of the step with whole = " + whole);
                    CoreAssert.Equal(!whole, report.Performance.Complete, "complete with whole = " + whole);
                    CoreAssert.Equal(whole ? 1 : 0, (report.Messages ?? new List<ReportMessage>()).Count(m => m.Code == ReportMessageCodes.StepIncomplete), "warning with whole = " + whole);
                }

                EvaluationRequest spent = Measuring(subject);
                spent.MaxRequests = cases;
                spent.LimitsCoverSteps = true;
                EvaluationReport none = await RunFixture.RunAsync(spent, token).ConfigureAwait(false);
                CoreAssert.True(none.Complete && none.Performance == null && none.Messages!.Any(m => m.Code == ReportMessageCodes.StepSkipped && m.Parameters!["reason"] == ReportMessageCodes.BudgetReached), "nothing left: " + String.Join("; ", none.Warnings));

                spent = Measuring(subject);
                spent.Profile = RunFixture.Profile(_Performance, "\"limits\":{\"maxRequests\":" + (cases + 1) + "},");
                spent.LimitsCoverSteps = true;
                none = await RunFixture.RunAsync(spent, token).ConfigureAwait(false);
                CoreAssert.Equal(1L, none.Performance!.Usage.Requests, "a limit in the defaults of the profile counts for the whole run");

                EvaluationRequest packs = Request(subject, agent);
                packs.MaxRequests = cases + 1;
                packs.LimitsCoverSteps = true;
                none = await RunFixture.RunAsync(packs, token).ConfigureAwait(false);
                CoreAssert.True(none.Performance!.Usage.Requests == 1 && none.Packs == null && agent.Calls == 0, "the measurement used what was left for the packs");
            }
        }

        private static async Task ResumeCompleteAsync(CancellationToken token)
        {
            using (RecordingSubject subject = new RecordingSubject())
            {
                MemoryJournal journal = new MemoryJournal();
                EvaluationRequest request = Measuring(subject);
                request.Journal = journal;
                EvaluationReport first = await RunFixture.RunAsync(request, token).ConfigureAwait(false);
                int sent = subject.Received.Count;
                CoreAssert.True(first.Performance!.Complete && sent > 5, "the first run");
                EvaluationReport again = await SuiteValidationTests.Evaluator().ResumeAsync(Measuring(subject), journal, null, token).ConfigureAwait(false);
                CoreAssert.Equal(sent, subject.Received.Count, "requests after resuming");
                CoreAssert.Equal(PerformanceJson.Serialize(first.Performance), PerformanceJson.Serialize(again.Performance!), "result");
                CoreAssert.Equal(Cases(first), Cases(again), "cases");
            }
        }

        private static async Task ResumePartialAsync(CancellationToken token)
        {
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                int measured = 0;
                using (RecordingSubject subject = new RecordingSubject((q, t) =>
                {
                    if (IsProbe(q) && Interlocked.Increment(ref measured) == 3) stop.Cancel();
                    t.ThrowIfCancellationRequested();
                    return Task.FromResult(RecordingSubject.Red());
                }))
                {
                    MemoryJournal journal = new MemoryJournal();
                    EvaluationRequest request = Measuring(subject);
                    request.Journal = journal;
                    EvaluationReport first = await RunFixture.RunAsync(request, stop.Token).ConfigureAwait(false);
                    long used = first.Performance!.Usage.Requests;
                    CoreAssert.True(first.Complete && !first.Performance.Complete && used >= 2 && used <= 3, "the step was stopped after " + used);
                    CoreAssert.True(first.Messages!.Any(m => m.Code == ReportMessageCodes.StepIncomplete && m.Parameters!["step"] == "performance"), "warning");

                    int before = subject.Received.Count;
                    EvaluationRequest limited = Measuring(subject);
                    limited.Performance!.Settings = new RunSettings { Limits = new RunLimits { MaxRequests = used + 1 } };
                    EvaluationReport second = await SuiteValidationTests.Evaluator().ResumeAsync(limited, journal, null, token).ConfigureAwait(false);
                    CoreAssert.True(second.Performance!.Usage.Requests == 1 && !second.Performance.Complete, "one request was left, sent " + second.Performance.Usage.Requests);
                    CoreAssert.Equal(before + 1, subject.Received.Count, "requests of the second attempt");

                    limited.Performance.Settings = new RunSettings { Limits = new RunLimits { MaxRequests = used + 1 } };
                    EvaluationReport spent = await SuiteValidationTests.Evaluator().ResumeAsync(limited, journal, null, token).ConfigureAwait(false);
                    CoreAssert.True(PerformanceJson.Serialize(spent.Performance!) == PerformanceJson.Serialize(second.Performance) && spent.Messages!.Any(m => m.Code == ReportMessageCodes.StepIncomplete), "with nothing left, the last measurement stands");
                    CoreAssert.Equal(before + 1, subject.Received.Count, "requests of the attempt without a budget");

                    EvaluationReport third = await SuiteValidationTests.Evaluator().ResumeAsync(Measuring(subject), journal, null, token).ConfigureAwait(false);
                    CoreAssert.True(third.Performance!.Complete && third.Performance.Usage.Requests == 5, "the whole measurement");
                    CoreAssert.Equal(Cases(first), Cases(third), "cases");
                }
            }
        }

        private static async Task ResumeErrorsAsync(CancellationToken token)
        {
            bool broken = true;
            using (RecordingSubject subject = new RecordingSubject((q, t) => broken && !IsProbe(q) && RecordingSubject.TemplateOf(q) == "code.a"
                ? Task.FromException<SubjectResponse>(new SubjectException("away", 400)) : Task.FromResult(RecordingSubject.Red())))
            {
                MemoryJournal journal = new MemoryJournal();
                EvaluationRequest request = Measuring(subject);
                request.Journal = journal;
                EvaluationReport first = await RunFixture.RunAsync(request, token).ConfigureAwait(false);
                CoreAssert.True(first.Performance!.Complete && first.Cases.Any(c => c.Trials.Any(t => t.Error != null)), "errors in the cases");
                broken = false;
                int probes = subject.Received.Count(IsProbe);
                request = Measuring(subject);
                request.RetryErroredTrials = true;
                EvaluationReport again = await SuiteValidationTests.Evaluator().ResumeAsync(request, journal, null, token).ConfigureAwait(false);
                CoreAssert.True(again.Performance!.Complete && again.RepeatedTrials > 0, "the second run");
                CoreAssert.Equal(probes * 2, subject.Received.Count(IsProbe), "measured again");
            }
        }

        private static async Task FailingEndpointAsync(CancellationToken token)
        {
            using (RecordingSubject subject = new RecordingSubject((q, t) => IsProbe(q)
                ? Task.FromException<SubjectResponse>(new SubjectException("the endpoint said secret words", 400)) : Task.FromResult(RecordingSubject.Red())))
            {
                EvaluationReport plain = await RunFixture.RunAsync(RunFixture.Request(subject), token).ConfigureAwait(false);
                EvaluationReport report = await RunFixture.RunAsync(Measuring(subject), token).ConfigureAwait(false);
                CoreAssert.True(report.Complete && report.Overall.Score == plain.Overall.Score && Cases(report) == Cases(plain), "the scores");
                CoreAssert.True(report.Performance!.Usage.Requests == 3 && report.Performance.Samples.All(s => !s.Succeeded), "stopped after three failures, sent " + report.Performance.Usage.Requests);
                ReportMessage message = report.Messages!.Single(m => m.Code == ReportMessageCodes.StepIncomplete);
                CoreAssert.True(message.Parameters!["error"].Length > 0 && report.Warnings.Contains(message.Text), message.Text);
                PerformanceContent.Remove(report.Performance);
                CoreAssert.True(!PerformanceJson.Serialize(report.Performance).Contains("secret words", StringComparison.Ordinal), "an error text is still there");
                CoreAssert.True(report.Performance.Samples.All(s => s.Error == PerformanceContent.Removed), "the failures are still marked");
            }
        }

        private static async Task HostConcurrencyAsync(CancellationToken token)
        {
            using (RecordingSubject subject = new RecordingSubject())
            {
                EvaluationRequest request = Measuring(subject);
                request.Performance!.Probes = new List<string> { PerformanceProbes.Concurrency };
                request.Performance.MaxConcurrency = 2;
                EvaluationReport report = await RunFixture.RunAsync(request, token).ConfigureAwait(false);
                List<PerformanceWorkload> skipped = report.Performance!.Workloads.Where(w => w.SkipReason != null).ToList();
                CoreAssert.True(skipped.Count > 0 && skipped.All(w => w.Concurrency > 2 && w.SkipReason!.Contains("2 are allowed", StringComparison.Ordinal)), "skipped workloads: " + skipped.Count);
                CoreAssert.True(report.Performance.Workloads.Any(w => w.SkipReason == null && w.Concurrency == 2), "a workload at the limit runs");
                CoreAssert.True(report.Performance.Samples.All(s => skipped.All(w => w.Name != s.Workload)), "a skipped workload has no samples");
            }
        }

        private static async Task ProgressAsync(CancellationToken token)
        {
            using (RecordingSubject subject = new RecordingSubject())
            {
                List<PerformanceProgress> seen = new List<PerformanceProgress>();
                EvaluationRequest request = Measuring(subject);
                request.Performance!.Progress = new SyncPerformanceProgress(p => { lock (seen) seen.Add(p); });
                EvaluationReport report = await RunFixture.RunAsync(request, token).ConfigureAwait(false);
                CoreAssert.True(report.Performance!.Complete && seen.Count >= 5, "calls: " + seen.Count);
                CoreAssert.Equal(seen[^1].Planned, seen.Max(p => p.Completed), "the end");
            }
        }

        private static Task ContentAsync(CancellationToken token)
        {
            PerformanceResult result = new PerformanceResult { IncompleteReasons = new List<string> { "stopped: bad key abc", "bad" }, Warnings = new List<string> { "latency: bad key" } };
            result.Samples.Add(new PerformanceSample { Error = "bad key", Exchange = new SubjectExchange { RequestBody = "q", ResponseBody = "a", Parts = new List<StreamPart>(), TotalMs = 12, RequestBytes = 7 } });
            result.Samples.Add(new PerformanceSample { Error = "bad key abc" });
            result.Samples.Add(new PerformanceSample());
            result.Workloads.Add(new PerformanceWorkload { IncompleteReason = "3 failures: bad key abc" });
            result.Workloads.Add(new PerformanceWorkload());
            PerformanceContent.RemoveBodies(result);
            SubjectExchange exchange = result.Samples[0].Exchange!;
            CoreAssert.True(exchange.RequestBody == null && exchange.ResponseBody == null && exchange.Parts == null && exchange.TotalMs == 12 && exchange.RequestBytes == 7, "bodies");
            CoreAssert.Equal("bad key", result.Samples[0].Error, "errors stay");
            for (int i = 0; i < 2; i++)
            {
                PerformanceContent.Remove(result);
                CoreAssert.Equal("stopped: removed|bad|latency: removed|3 failures: removed", String.Join("|", result.IncompleteReasons.Concat(result.Warnings).Append(result.Workloads[0].IncompleteReason)), "reasons, pass " + i);
                CoreAssert.True(result.Samples[0].Error == "removed" && result.Samples[1].Error == "removed" && result.Samples[2].Error == null && result.Workloads[1].IncompleteReason == null, "errors");
            }
            return Task.CompletedTask;
        }

        // Five requests that are easy to tell from those of the cases.
        private static EvaluationRequest Measuring(ISubject subject)
        {
            EvaluationRequest request = RunFixture.Request(subject);
            request.Profile = RunFixture.Profile(_Performance.Replace("\"repetitions\":1", "\"repetitions\":5", StringComparison.Ordinal));
            request.Performance = new PerformanceRequest { Probes = new List<string> { PerformanceProbes.Latency } };
            return request;
        }

        private static bool IsProbe(SubjectRequest request)
        {
            string template = RecordingSubject.TemplateOf(request);
            return !template.StartsWith("writing.", StringComparison.Ordinal) && !template.StartsWith("code.", StringComparison.Ordinal);
        }

        private static Task GuardsAsync(CancellationToken token)
        {
            foreach (Action bad in new Action[]
            {
                () => new PackStepRequest { Packs = null! }, () => new PackStepRequest { Packs = new List<TaskPack> { null! } }, () => new PackStepRequest { Tasks = null! }, () => new PackStepRequest { Tasks = new List<string> { null! } },
                () => new PackStepRequest { Workspaces = null! }, () => new PackStepRequest { DefaultTimeoutSeconds = 0 }, () => new PackStepRequest { DefaultTimeoutSeconds = 86401 },
                () => new EvaluationRequest { SkippedSteps = null! }, () => new EvaluationRequest { SkippedSteps = new Dictionary<RunStepEnum, string> { [RunStepEnum.Packs] = " " } }, () => new EvaluationRequest { SkippedSteps = new Dictionary<RunStepEnum, string> { [RunStepEnum.Packs] = null! } },
                () => new PackEvaluationRequest { SecretValues = null! }, () => new PackEvaluationRequest { Labels = null! }, () => new PerformanceRequest { Labels = null! }, () => new PerformanceRequest { SecretValues = null! },
                () => new PerformanceRequest { MaxConcurrency = 0 }, () => new PerformanceRequest { MaxConcurrency = 1025 }, () => PerformanceContent.Remove(null!), () => PerformanceContent.RemoveBodies(null!)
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
            CoreAssert.True(new PerformanceRequest { MaxConcurrency = 1 }.MaxConcurrency == 1 && new PerformanceRequest { MaxConcurrency = 1024 }.MaxConcurrency == 1024 && new PerformanceRequest().MaxConcurrency == null, "simultaneous requests");
            return Task.CompletedTask;
        }

        private static EvaluationRequest Request(ISubject subject, IEpisodeSubject agent)
        {
            EvaluationRequest request = RunFixture.Request(subject);
            request.Profile = RunFixture.Profile(_Performance + ",\"packs\":{\"trials\":1}");
            request.Performance = new PerformanceRequest { Probes = new List<string> { PerformanceProbes.Latency } };
            request.Packs = new PackStepRequest { Packs = new List<TaskPack> { RecordedRuns.Pack() }, Subject = agent, AllowCommands = true };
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
