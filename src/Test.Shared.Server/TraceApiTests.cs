namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle.Server;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Runs;
    using Waffle.Server.Core.Services;
    using Waffle.Telemetry;

    /// <summary>
    /// The server's telemetry sink, fed by a real recorder and read over HTTP.
    /// </summary>
    public static class TraceApiTests
    {
        /// <summary>
        /// The suite for one database.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            TracingExecutor executor = new TracingExecutor();
            ApiSuite suite = new ApiSuite("ServerTraceApi", "Telemetry of runs", kind) { Options = () => new ServerOptions { Executors = new List<Func<ServerServices, IRunExecutor>> { services => executor } } };
            suite.Add("Rows", "Every kind of record becomes rows that refer to each other, and the report completes them", RowsAsync);
            suite.Add("Values", "Timing, tokens, decisions and content arrive unchanged", ValuesAsync);
            suite.Add("Repeated", "Batches that are written twice store nothing twice", RepeatedAsync);
            suite.Add("Live", "Results can be browsed before the run ends", (h, ct) => LiveAsync(h, executor, ct));
            suite.Add("Again", "A trial that runs again shows its last conversation, and keeps all requests", (h, ct) => AgainAsync(h, executor, ct));
            suite.Add("NoContent", "Without content capture no text is stored, even when records have it", NoContentAsync);
            suite.Add("Summary", "Without detailed telemetry the report's conversations are used", SummaryAsync);
            suite.Add("Dropped", "A run says when telemetry was lost", DroppedAsync);
            suite.Add("Guards", "The sink refuses null and ignores nothing to write", (h, ct) => GuardsAsync(h, executor, ct));
            return suite.Build();
        }

        private static async Task<Run> StartAsync(ServerHost host, string name, CancellationToken ct, bool capture = true)
        {
            string subject = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "s " + Guid.NewGuid().ToString("N"), access = "api", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "m" }, ct).ConfigureAwait(false);
            return (await host.Admin.PostAsync("/api/v1/runs", new { name, subjectId = subject, selection = new string[] { "ambiguity" }, settings = new { captureContent = capture } }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
        }

        private static async Task<Run> WaitAsync(ServerHost host, string id, RunStateEnum state, CancellationToken ct)
        {
            Run run = (await host.Admin.GetAsync("/api/v1/runs/" + id, ct).ConfigureAwait(false)).Expect(200).As<Run>();
            for (int i = 0; i < 2400 && run.State != state; i++)
            {
                await Task.Delay(25, ct).ConfigureAwait(false);
                run = (await host.Admin.GetAsync("/api/v1/runs/" + id, ct).ConfigureAwait(false)).Expect(200).As<Run>();
            }
            CoreAssert.Equal(state, run.State, "state of " + run.Name + " (" + run.ErrorCode + " " + run.ErrorMessage + ")");
            return run;
        }

        private static async Task<string> DoneAsync(ServerHost host, string name, CancellationToken ct, bool capture = true)
        {
            Run run = await StartAsync(host, name, ct, capture).ConfigureAwait(false);
            await WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            return run.Id;
        }

        private static async Task<List<T>> ListAsync<T>(ServerHost host, string run, string list, CancellationToken ct) where T : class
        {
            return (await host.Admin.GetAsync("/api/v1/runs/" + run + "/" + list + "?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<T>>().Objects;
        }

        /// <summary>Wait until the two trials of each case count in its score so far.</summary>
        internal static async Task CasesEndedAsync(ServerHost host, string run, CancellationToken ct)
        {
            List<RunCase> cases = new List<RunCase>();
            for (int i = 0; i < 2400; i++)
            {
                cases = await ListAsync<RunCase>(host, run, "cases", ct).ConfigureAwait(false);
                if (cases.Count == 2 && cases.TrueForAll(c => c.Status == "graded" && c.CompletedTrials == 2 && c.TrialCount == 2 && c.Score != null)) return;
                await Task.Delay(20, ct).ConfigureAwait(false);
            }
            throw new InvalidOperationException("Cases: " + String.Join(", ", cases.Select(c => c.CaseKey + " " + c.Status + " " + c.CompletedTrials)));
        }

        internal static async Task<string> CountsAsync(ServerHost host, string run, CancellationToken ct)
        {
            List<string> ret = new List<string>();
            foreach (string list in new string[] { "phases", "cases", "trials", "sessions", "turns", "requests", "attempts", "tool-calls", "commands", "file-changes", "harness-events", "checks", "judge-votes", "performance/samples" })
            {
                object reply = (await host.Admin.GetAsync("/api/v1/runs/" + run + "/" + list + "?maxResults=1", ct).ConfigureAwait(false)).Expect(200).Json.GetProperty("totalRecords").GetInt64();
                ret.Add(list + " " + reply);
            }
            return String.Join(", ", ret);
        }

        internal static string Expected(int turns, int requests, int attempts)
        {
            return "phases 2, cases 2, trials 4, sessions 4, turns " + turns + ", requests " + requests + ", attempts " + attempts + ", tool-calls 8, commands 4, file-changes 4, harness-events 4, checks 8, judge-votes 12, performance/samples 1";
        }

        private static async Task ConnectedAsync(ServerHost host, string run, CancellationToken ct)
        {
            HashSet<string> trials = (await ListAsync<Trial>(host, run, "trials", ct).ConfigureAwait(false)).Select(t => t.Id).ToHashSet();
            HashSet<string> sessions = (await ListAsync<TrialSession>(host, run, "sessions", ct).ConfigureAwait(false)).Select(s => s.Id).ToHashSet();
            List<Turn> turns = await ListAsync<Turn>(host, run, "turns", ct).ConfigureAwait(false);
            HashSet<string> turnIds = turns.Select(t => t.Id).ToHashSet();
            HashSet<string> checks = (await ListAsync<Check>(host, run, "checks", ct).ConfigureAwait(false)).Select(c => c.Id).ToHashSet();
            List<ModelRequest> requests = await ListAsync<ModelRequest>(host, run, "requests", ct).ConfigureAwait(false);
            HashSet<string> requestIds = requests.Select(r => r.Id).ToHashSet();
            CoreAssert.True(turns.All(t => sessions.Contains(t.SessionId) && trials.Contains(t.TrialId)), "turns belong to sessions");
            CoreAssert.True(requests.All(r => trials.Contains(r.TrialId!) && (r.TurnId == null || turnIds.Contains(r.TurnId)) && (r.CheckId == null || checks.Contains(r.CheckId))), "requests belong to turns and checks");
            CoreAssert.True((await ListAsync<RequestAttempt>(host, run, "attempts", ct).ConfigureAwait(false)).All(a => requestIds.Contains(a.RequestId)), "attempts belong to requests");
            CoreAssert.True((await ListAsync<ToolCallRecord>(host, run, "tool-calls", ct).ConfigureAwait(false)).All(c => sessions.Contains(c.SessionId!)), "tool calls belong to sessions");
            CoreAssert.True((await ListAsync<FileChange>(host, run, "file-changes", ct).ConfigureAwait(false)).All(f => sessions.Contains(f.SessionId!)), "files belong to sessions");
            CoreAssert.True((await ListAsync<JudgeVote>(host, run, "judge-votes", ct).ConfigureAwait(false)).All(v => checks.Contains(v.CheckId!) && requestIds.Contains(v.RequestId!)), "votes belong to checks and requests");
        }

        private static async Task RowsAsync(ServerHost host, CancellationToken ct)
        {
            string run = await DoneAsync(host, "rows", ct).ConfigureAwait(false);
            CoreAssert.Equal(Expected(4, 20, 22), await CountsAsync(host, run, ct).ConfigureAwait(false), "rows");
            await ConnectedAsync(host, run, ct).ConfigureAwait(false);
            List<ModelRequest> requests = await ListAsync<ModelRequest>(host, run, "requests", ct).ConfigureAwait(false);
            CoreAssert.True(requests.Count(r => r.Purpose == "subject" && r.TurnId != null && r.CheckId == null) == 8 && requests.Count(r => r.Purpose == "judge" && r.TurnId == null && r.CheckId != null) == 12, "who asked");
        }

        private static async Task ValuesAsync(ServerHost host, CancellationToken ct)
        {
            string run = await DoneAsync(host, "values", ct).ConfigureAwait(false);
            List<Trial> trials = await ListAsync<Trial>(host, run, "trials", ct).ConfigureAwait(false);
            CoreAssert.True(trials.All(t => t.StartedUtc != null && t.StartOffsetMs >= 0 && t.QueueMs >= 0 && t.GradingMs >= 0 && t.HasTranscript && t.Status == "graded" && t.Dimension == "output"), "trials keep their timing");
            foreach (Trial t in trials)
            {
                double model = (t.FirstOutputWaitMs ?? 0) + (t.GeneratingMs ?? 0) + (t.ResponseMs ?? 0);
                double sum = (t.QueueMs ?? 0) + (t.SetupMs ?? 0) + (t.RequestWaitMs ?? 0) + (t.RetryWaitMs ?? 0) + model + (t.ToolMs ?? 0) + (t.GradingMs ?? 0) + (t.CleanupMs ?? 0) + (t.OtherMs ?? 0);
                CoreAssert.True(t.TotalMs > 0 && Math.Abs(t.TotalMs.Value - sum) < 0.01 && Math.Abs(t.ModelMs!.Value - model) < 0.01, "the parts of " + t.Id + " add up to " + sum + " of " + t.TotalMs);
                CoreAssert.True(t.FirstOutputWaitMs > 0 && t.Missing.ContainsKey("setupMs") == (t.SetupMs == null), "parts have a value or a reason: " + String.Join(", ", t.Missing.Select(m => m.Key + " " + m.Value)));
                CoreAssert.True(t.Missing.Keys.All(k => k.EndsWith("Ms", StringComparison.Ordinal)), "reasons are about times");
            }
            RequestAttempt busy = (await ListAsync<RequestAttempt>(host, run, "attempts", ct).ConfigureAwait(false)).First(a => a.RetryDecision == "retried");
            CoreAssert.True(busy.StatusCode == 200 && busy.Number == 1 && busy.ErrorClass == "httpStatus" && busy.Error == "busy" && busy.RetryDelayMs == 20, "a retried attempt: " + busy.StatusCode + " " + busy.ErrorClass + " " + busy.Error);
            RequestAttempt good = (await ListAsync<RequestAttempt>(host, run, "attempts", ct).ConfigureAwait(false)).First(a => a.RetryDecision == null);
            CoreAssert.True(good.DnsMs == 1 && good.ConnectMs == 2 && good.TlsMs == 3 && good.HeadersMs == 4 && good.FirstByteMs == 5 && good.FirstReasoningMs == 6 && good.FirstTextMs == 7 && good.FirstToolCallMs == 8 && good.FirstOutputMs == 9 && good.LastOutputMs == 109 && good.TotalMs == 110, "times of an attempt");
            CoreAssert.True(good.OutputParts == 12 && good.GapMedianMs == 13 && good.GapP95Ms == 14 && good.GapMaxMs == 15 && good.RequestBytes == 16 && good.ResponseBytes == 17 && good.HttpVersion == "2.0" && good.ProviderRequestId == "req-1" && good.LimiterWaitMs == 0.5 && good.ConnectionOpened == true, "sizes of an attempt");
            CoreAssert.True(good.ResponseHeaders.ContainsKey("server") && good.ResponseHeaders["x-ratelimit-remaining"] == "5" && !good.ResponseHeaders.ContainsKey("set-cookie"), "headers");
            ModelRequest request = (await ListAsync<ModelRequest>(host, run, "requests", ct).ConfigureAwait(false)).First(r => r.Attempts == 2);
            CoreAssert.True(request.Status == "succeeded" && request.InputTokens == 100 && request.OutputTokens == 20 && request.TokensSource == "reported" && request.Streamed == true && request.EndpointHost == "endpoint.test:8000" && request.ServedModel == "model-a-1" && request.RefusedBy == "tokenBudget" && request.RequestPayloadId != null && request.ResponsePayloadId != null, "a request");
            CoreAssert.True((await host.Admin.GetAsync("/api/v1/payloads/" + request.ResponsePayloadId + "/content", ct).ConfigureAwait(false)).Expect(200).Text.Contains(TracingExecutor.Note, StringComparison.Ordinal), "response body");
            Check failed = (await ListAsync<Check>(host, run, "checks", ct).ConfigureAwait(false)).First(c => c.CheckKey == "yes" && c.Status == "failed");
            CoreAssert.True(failed.Expected == "yes" && failed.Observed == TracingExecutor.Note && failed.DurationMs >= 0, "a check keeps what was expected and observed: " + failed.Expected + " " + failed.Observed);
            JudgeVote vote = (await ListAsync<JudgeVote>(host, run, "judge-votes", ct).ConfigureAwait(false)).First(v => v.VoteNumber == 3);
            CoreAssert.True(vote.Passed == false && vote.Evidence == "polite" && vote.JudgeModel == "judge" && vote.PromptPayloadId != null && vote.ReplyPayloadId != null, "a vote");
            List<ToolCallRecord> calls = (await ListAsync<ToolCallRecord>(host, run, "tool-calls", ct).ConfigureAwait(false)).Where(c => c.TrialId == trials[0].Id).OrderBy(c => c.Position).ToList();
            CoreAssert.True(calls.Count == 2 && calls[0].Position == 0 && calls[1].Position == 1 && calls[0].ExitCode == 0 && !calls[0].IsError && calls[1].IsError && calls[1].RepeatedCount == 1 && calls[1].Step == 1 && calls[0].ResultPreview == TracingExecutor.Note, "tool calls");
            WorkspaceCommand command = (await ListAsync<WorkspaceCommand>(host, run, "commands", ct).ConfigureAwait(false))[0];
            CoreAssert.True(command.Executable == "make" && command.Arguments.Single() == "test" && command.EnvironmentNames.Single() == "PATH" && command.DurationMs == 4 && command.StdoutPayloadId != null && command.StderrPayloadId == null, "a command");
            FileChange file = (await ListAsync<FileChange>(host, run, "file-changes", ct).ConfigureAwait(false))[0];
            CoreAssert.True(file.Path == "a.txt" && file.Operation == "modified" && file.LineEndings == "lf" && file.LinesBefore == 1 && file.ByteOrderMark == false && file.BeforePayloadId != null && file.AfterPayloadId != null, "a file, with its text from the report");
            TrialSession session = (await ListAsync<TrialSession>(host, run, "sessions", ct).ConfigureAwait(false))[0];
            CoreAssert.True(session.MessageCount == 2 && session.TurnCount == 1, "session counts");
            CoreAssert.True((await host.Admin.GetAsync("/api/v1/payloads/" + session.TranscriptPayloadId + "/content", ct).ConfigureAwait(false)).Expect(200).Text.Contains("Say yes.", StringComparison.Ordinal), "conversation");
            HarnessEvent harness = (await ListAsync<HarnessEvent>(host, run, "harness-events", ct).ConfigureAwait(false))[0];
            CoreAssert.True(harness.EventType == "message" && harness.OffsetMs == 3 && harness.PayloadId != null, "a harness event");
            PerformanceSample sample = (await ListAsync<PerformanceSample>(host, run, "performance/samples", ct).ConfigureAwait(false)).Single();
            CoreAssert.True(sample.Probe == "latency" && sample.Workload == "short" && sample.FirstOutputMs == 9 && sample.Status == "succeeded" && sample.Concurrency == 1 && sample.Exclusive == false, "a sample");
            RunPhase phase = (await ListAsync<RunPhase>(host, run, "phases", ct).ConfigureAwait(false)).First(p => p.Name == "load");
            CoreAssert.True(phase.Status == "completed" && phase.ItemCount == 1 && phase.CompletedCount == 1 && phase.DurationMs >= 0, "a phase");
        }

        private static async Task RepeatedAsync(ServerHost host, CancellationToken ct)
        {
            string run = await DoneAsync(host, "repeat", ct).ConfigureAwait(false);
            CoreAssert.Equal(Expected(4, 20, 22), await CountsAsync(host, run, ct).ConfigureAwait(false), "rows");
            await ConnectedAsync(host, run, ct).ConfigureAwait(false);
            foreach (IGrouping<string, ToolCallRecord> calls in (await ListAsync<ToolCallRecord>(host, run, "tool-calls", ct).ConfigureAwait(false)).GroupBy(c => c.TrialId))
                CoreAssert.Equal("0,1", String.Join(",", calls.Select(c => c.Position).Order()), "places");
        }

        private static async Task LiveAsync(ServerHost host, TracingExecutor executor, CancellationToken ct)
        {
            Run run = await StartAsync(host, "live", ct).ConfigureAwait(false);
            string counts = "";
            for (int i = 0; i < 2400 && counts != Expected(4, 20, 22); i++)
            {
                await Task.Delay(25, ct).ConfigureAwait(false);
                counts = await CountsAsync(host, run.Id, ct).ConfigureAwait(false);
            }
            CoreAssert.Equal(Expected(4, 20, 22), counts, "rows during the run");
            await WaitAsync(host, run.Id, RunStateEnum.Running, ct).ConfigureAwait(false);
            await ConnectedAsync(host, run.Id, ct).ConfigureAwait(false);
            CoreAssert.True((await ListAsync<JudgeVote>(host, run.Id, "judge-votes", ct).ConfigureAwait(false)).Count == 12, "votes");
            await CasesEndedAsync(host, run.Id, ct).ConfigureAwait(false);
            CoreAssert.True((await ExecutorApiTests.ReadAsync(host, run.Id, ct).ConfigureAwait(false)).OverallScore == null, "the run has no score yet");
            executor.Release.TrySetResult();
            await WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True((await ListAsync<RunCase>(host, run.Id, "cases", ct).ConfigureAwait(false)).All(c => c.Status == "graded" && c.Score == 0.75), "cases have the results of the report");
            CoreAssert.Equal(counts, await CountsAsync(host, run.Id, ct).ConfigureAwait(false), "rows afterwards");
        }

        private static async Task AgainAsync(ServerHost host, TracingExecutor executor, CancellationToken ct)
        {
            Run run = await StartAsync(host, "again", ct).ConfigureAwait(false);
            await WaitAsync(host, run.Id, RunStateEnum.Paused, ct).ConfigureAwait(false);
            HashSet<string> before = (await ListAsync<TrialSession>(host, run.Id, "sessions", ct).ConfigureAwait(false)).Select(s => s.Id).ToHashSet();
            CoreAssert.Equal(4, before.Count, "sessions of the first attempt");
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/resume", null, ct).ConfigureAwait(false)).Expect(202);
            await WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            // Every attempt of the run has phases and a sample of its own, and sends its own requests.
            CoreAssert.Equal(Expected(4, 40, 44).Replace("phases 2", "phases 4", StringComparison.Ordinal).Replace("performance/samples 1", "performance/samples 2", StringComparison.Ordinal), await CountsAsync(host, run.Id, ct).ConfigureAwait(false), "rows");
            CoreAssert.True((await ListAsync<TrialSession>(host, run.Id, "sessions", ct).ConfigureAwait(false)).All(s => !before.Contains(s.Id)), "only the last conversation is left");
            await ConnectedAsync(host, run.Id, ct).ConfigureAwait(false);

            ServerTelemetrySink first = executor.Sinks[run.Id].First();
            string counts = await CountsAsync(host, run.Id, ct).ConfigureAwait(false);
            await first.WriteAsync(new List<TelemetryRecord> { new PhaseTelemetry { Id = "phase:late", RunId = "x", Phase = TelemetryPhaseEnum.Score, Status = TelemetryStatusEnum.Ok } }, ct).ConfigureAwait(false);
            CoreAssert.True(first.Lost && counts == await CountsAsync(host, run.Id, ct).ConfigureAwait(false), "a sink of an earlier attempt writes nothing and does not fail");
        }

        private static async Task NoContentAsync(ServerHost host, CancellationToken ct)
        {
            string run = await DoneAsync(host, "bare", ct, false).ConfigureAwait(false);
            CoreAssert.Equal(Expected(4, 20, 22), await CountsAsync(host, run, ct).ConfigureAwait(false), "rows");
            foreach (string list in new string[] { "trials", "sessions", "turns", "requests", "attempts", "tool-calls", "commands", "file-changes", "harness-events", "checks", "judge-votes", "performance/samples" })
            {
                string text = (await host.Admin.GetAsync("/api/v1/runs/" + run + "/" + list + "?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).Text;
                CoreAssert.True(!text.Contains(TracingExecutor.Note, StringComparison.Ordinal) && !text.Contains("\"pay_", StringComparison.Ordinal) && !text.Contains("\"busy\"", StringComparison.Ordinal), "no content in " + list);
            }
        }

        private static async Task SummaryAsync(ServerHost host, CancellationToken ct)
        {
            string run = await DoneAsync(host, "summary", ct).ConfigureAwait(false);
            string counts = await CountsAsync(host, run, ct).ConfigureAwait(false);
            CoreAssert.Equal("phases 2, cases 2, trials 4, sessions 4, turns 4, requests 0, attempts 0, tool-calls 0, commands 0, file-changes 4, harness-events 0, checks 8, judge-votes 4, performance/samples 1", counts, "rows");
            CoreAssert.True((await ListAsync<Trial>(host, run, "trials", ct).ConfigureAwait(false)).All(t => t.QueueMs >= 0), "trials keep their timing");
        }

        private static async Task DroppedAsync(ServerHost host, CancellationToken ct)
        {
            string run = await DoneAsync(host, "dropped", ct).ConfigureAwait(false);
            Run stored = await WaitAsync(host, run, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(!stored.TelemetryComplete && stored.DroppedRecords == 7, "lost: " + stored.TelemetryComplete + " " + stored.DroppedRecords);
            Run whole = await WaitAsync(host, await DoneAsync(host, "whole", ct).ConfigureAwait(false), RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(whole.TelemetryComplete && whole.DroppedRecords == 0, "nothing lost");
        }

        private static async Task GuardsAsync(ServerHost host, TracingExecutor executor, CancellationToken ct)
        {
            string run = await DoneAsync(host, "guards", ct).ConfigureAwait(false);
            ServerTelemetrySink sink = executor.Sinks[run].First();
            CoreAssert.Throws<ArgumentNullException>(() => new ServerTelemetrySink(null!), "no execution");
            bool refused = false;
            try
            {
                await sink.WriteAsync(null!, ct).ConfigureAwait(false);
            }
            catch (ArgumentNullException)
            {
                refused = true;
            }
            CoreAssert.True(refused, "no records");
            string counts = await CountsAsync(host, run, ct).ConfigureAwait(false);
            await sink.WriteAsync(new List<TelemetryRecord>(), ct).ConfigureAwait(false);
            await sink.WriteAsync(new List<TelemetryRecord> { new EventTelemetry { Id = "event1" }, new CaseTelemetry { Id = "case:none" }, new TurnTelemetry { Id = "lost", Status = TelemetryStatusEnum.Ok }, new CheckTelemetry { Id = "lost2", Status = TelemetryStatusEnum.Ok } }, ct).ConfigureAwait(false);
            CoreAssert.Equal(counts, await CountsAsync(host, run, ct).ConfigureAwait(false), "records without a place are left out");
        }
    }
}
