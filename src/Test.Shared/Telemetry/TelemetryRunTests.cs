namespace Test.Shared.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Test.Shared.Packs;
    using Test.Shared.Performance;
    using Test.Shared.Runs;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Hosting;
    using Waffle.Packs;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;
    using Waffle.Telemetry;

    /// <summary>
    /// Records of real runs.
    /// </summary>
    public static class TelemetryRunTests
    {
        private const string _Suite = "Telemetry-Runs";

        /// <summary>
        /// Telemetry-Runs.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Telemetry of real runs", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Coverage", "Real runs together fill every field of the catalog", CoverageAsync),
                new TestCaseDescriptor(_Suite, "Reasons", "A field without a value in a real run always has a reason of its own", ReasonsAsync),
                new TestCaseDescriptor(_Suite, "Secrets", "No secret reaches a record, a spool file or a trace file at any level", SecretsAsync),
                new TestCaseDescriptor(_Suite, "SecretsControl", "The search for secrets finds one that Waffle was not told about", SecretsControlAsync),
                new TestCaseDescriptor(_Suite, "SameResults", "Scores, checks and the configuration hash are the same at every level and without telemetry", SameResultsAsync),
                new TestCaseDescriptor(_Suite, "FailingSink", "A sink that fails or is slow changes no result", FailingSinkAsync),
                new TestCaseDescriptor(_Suite, "Canceled", "Canceling a run closes every record", CanceledAsync),
                new TestCaseDescriptor(_Suite, "Refused", "A run that is refused ends its records and names the error", RefusedAsync),
                new TestCaseDescriptor(_Suite, "ToolCalls", "Tool calls and file changes stand below the turn and trial that made them", ToolCallsAsync),
                new TestCaseDescriptor(_Suite, "Harness", "An episode stands below its attempt with its process, events and file changes", HarnessAsync),
                new TestCaseDescriptor(_Suite, "Votes", "Each vote stands below its check with its own requests", VotesAsync),
                new TestCaseDescriptor(_Suite, "Attempts", "Retries are attempts of one request, and the event of a trial states the same times", AttemptsAsync),
                new TestCaseDescriptor(_Suite, "Steps", "Performance and pack steps are phases of the same run", StepsAsync),
                new TestCaseDescriptor(_Suite, "Resumed", "The parts of a resumed run share no ids and together hold every trial once", ResumedAsync),
                new TestCaseDescriptor(_Suite, "Parts", "A run resumed several times records only the trials of each part, under ids of that part", PartsAsync),
                new TestCaseDescriptor(_Suite, "Repeated", "An errored trial that runs again gets a new record, its first attempt stays, and other trials are not recorded again", RepeatedAsync),
                new TestCaseDescriptor(_Suite, "PackParts", "A pack run that takes over finished trials records only the others, under new ids", PackPartsAsync),
                new TestCaseDescriptor(_Suite, "Limits", "Limits that stop a run or a trial are events", LimitsAsync),
                new TestCaseDescriptor(_Suite, "ProfileLevel", "The profile sets the level, and the request replaces it", ProfileLevelAsync),
                new TestCaseDescriptor(_Suite, "ScopedContent", "Content is kept for the dimensions and steps that ask for it", ScopedContentAsync),
                new TestCaseDescriptor(_Suite, "NoSink", "Without a sink nothing is captured for records", NoSinkAsync),
                new TestCaseDescriptor(_Suite, "Parallel", "Runs at the same time keep their records apart", ParallelAsync)
            });
        }

        // Fields that no test run can fill, each with the reason.
        private static readonly Dictionary<string, string> _Exempt = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Run.gpu"] = "only on Linux with an Nvidia driver",
            ["Harness.inputPricePerMillion"] = "a harness has no price list of Waffle; it reports its cost",
            ["Harness.outputPricePerMillion"] = "a harness has no price list of Waffle; it reports its cost",
            ["PerformanceSample.requestBody"] = "kept once, on the attempt below the sample",
            ["PerformanceSample.responseBody"] = "kept once, on the attempt below the sample",
            ["PerformanceSample.reasoning"] = "kept once, on the attempt below the sample",
            ["PerformanceSample.parts"] = "kept once, on the attempt below the sample"
        };

        private static async Task CoverageAsync(CancellationToken token)
        {
            List<TelemetryRecord> all = new List<TelemetryRecord>();
            List<Func<ITelemetrySink, ITelemetrySink, Task>> runs = new List<Func<ITelemetrySink, ITelemetrySink, Task>>
            {
                (a, b) => RecordedRuns.EverythingAsync(a, new TelemetryOptions { Level = TelemetryLevelEnum.Full, CaptureContent = true }, null, token),
                (a, b) => RecordedRuns.BuiltInAsync(a, Full(), null, token),
                (a, b) => RecordedRuns.HarnessAsync(a, Full(), "codex", "events", token),
                (a, b) => RecordedRuns.HarnessAsync(a, Full(), "claude-code", "result", token),
                (a, b) => RecordedRuns.StoppedAndResumedAsync(a, b, Full(), token),
                async (a, b) =>
                {
                    using (PacedModelServer server = RecordedRuns.Endpoint())
                    using (OpenAiCompatibleSubject subject = RecordedRuns.Subject(server)) await RecordedRuns.PerformanceAsync(a, Full(), subject, token).ConfigureAwait(false);
                },
                async (a, b) =>
                {
                    using (RecordingSubject subject = RecordedRuns.Hosted()) await RecordedRuns.PerformanceAsync(a, Full(), subject, token).ConfigureAwait(false);
                }
            };
            foreach (Func<ITelemetrySink, ITelemetrySink, Task> run in runs)
            {
                MemoryTelemetrySink first = new MemoryTelemetrySink();
                MemoryTelemetrySink second = new MemoryTelemetrySink();
                await run(first, second).ConfigureAwait(false);
                foreach (List<TelemetryRecord> records in new[] { first.Records(), second.Records() })
                {
                    if (records.Count > 0) TelemetryAssert.Tree(records);
                    all.AddRange(records);
                }
            }

            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (TelemetryRecord r in all)
                using (JsonDocument doc = JsonDocument.Parse(RecordedRuns.Text(new[] { r })))
                    foreach (JsonProperty p in doc.RootElement.EnumerateObject())
                        if (p.Value.ValueKind != JsonValueKind.Null) seen.Add(r.Kind + "." + p.Name);
            List<string> fields = TelemetryCatalog.Kinds.SelectMany(k => TelemetryCatalog.Fields(k.Kind).Select(f => k.Kind + "." + f.Name)).ToList();
            List<string> never = fields.Where(n => !seen.Contains(n) && !_Exempt.ContainsKey(n)).ToList();
            CoreAssert.True(never.Count == 0, "never filled: " + String.Join(", ", never));
            List<string> stale = _Exempt.Keys.Where(n => !fields.Contains(n) || (seen.Contains(n) && n != "Run.gpu")).ToList();
            CoreAssert.True(stale.Count == 0, "exempt, but filled or not in the catalog: " + String.Join(", ", stale));
        }

        private static async Task ReasonsAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            await RecordedRuns.EverythingAsync(sink, Full(), null, token).ConfigureAwait(false);
            MemoryTelemetrySink harness = new MemoryTelemetrySink();
            await RecordedRuns.HarnessAsync(harness, Full(), "codex", "events", token).ConfigureAwait(false);
            MemoryTelemetrySink builtIn = new MemoryTelemetrySink();
            await RecordedRuns.BuiltInAsync(builtIn, Full(), null, token).ConfigureAwait(false);
            // Not every system lets the processor time of a short command be read.
            List<string> open = Ended(sink.Records()).Concat(Ended(harness.Records())).Concat(Ended(builtIn.Records())).Where(r => r.Missing != null)
                .SelectMany(r => r.Missing!.Where(m => m.Value == TelemetryMissingEnum.NotRecorded).Select(m => r.Kind + "." + m.Key)).Where(n => n != "WorkspaceCommand.cpuMs" && n != "WorkspaceCommand.peakMemoryBytes").Distinct().ToList();
            CoreAssert.True(open.Count == 0, "nothing says why these are missing: " + String.Join(", ", open));
        }

        private static async Task SecretsAsync(CancellationToken token)
        {
            int spooled = 0;
            foreach (TelemetryLevelEnum level in Enum.GetValues<TelemetryLevelEnum>())
            {
                foreach (bool? content in new bool?[] { null, true })
                {
                    await TelemetryAssert.InFolderAsync(async folder =>
                    {
                        string spool = Path.Combine(folder, "spool");
                        Directory.CreateDirectory(spool);
                        string trace = Path.Combine(folder, "a" + JsonLinesTelemetrySink.Extension);
                        JsonLinesTelemetrySink file = new JsonLinesTelemetrySink(trace);
                        SpyingSink spy = new SpyingSink(file, () =>
                        {
                            foreach (string path in Directory.EnumerateFiles(spool, "*", SearchOption.AllDirectories))
                            {
                                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                                using (StreamReader reader = new StreamReader(stream))
                                {
                                    string text = reader.ReadToEnd();
                                    if (text.Length > 0) Interlocked.Increment(ref spooled);
                                    Clean(text, level + " spool");
                                }
                            }
                        });
                        TelemetryOptions options = new TelemetryOptions { Level = level, CaptureContent = content, Transcripts = TranscriptRetentionEnum.All, SpoolDirectory = spool, MaxQueuedContentBytes = 32768, BatchSize = 5, FlushIntervalMs = 0 };
                        EvaluationReport report = await RecordedRuns.EverythingAsync(spy, options, r => r.SecretValues.AddRange(RecordedRuns.Canaries), token).ConfigureAwait(false);
                        CoreAssert.True(report.Performance != null && report.Packs != null, "steps: " + String.Join("; ", report.Warnings));
                        Clean(JsonReportWriter.Serialize(report), level + " report");
                        string text = RecordedRuns.Text(await TelemetryAssert.ReadAsync(trace, true, token).ConfigureAwait(false));
                        Clean(text, level + " trace");
                        if (level != TelemetryLevelEnum.Full && content == null) return;
                        if (level == TelemetryLevelEnum.Summary) return;
                        CoreAssert.True(text.Contains("overloaded", StringComparison.Ordinal) && (level != TelemetryLevelEnum.Full || text.Contains("thinking about", StringComparison.Ordinal)), level + " has no content to search");
                    }).ConfigureAwait(false);

                    // Keys and headers are kept out of the records even when the host forgot to list them.
                    MemoryTelemetrySink sink = new MemoryTelemetrySink();
                    TelemetryOptions plain = new TelemetryOptions { Level = level, CaptureContent = content, Transcripts = TranscriptRetentionEnum.All };
                    await RecordedRuns.EverythingAsync(sink, plain, null, token).ConfigureAwait(false);
                    await RecordedRuns.HarnessAsync(sink, plain, "codex", "events", token).ConfigureAwait(false);
                    using (PacedModelServer server = RecordedRuns.Endpoint())
                    using (OpenAiCompatibleSubject subject = RecordedRuns.Subject(server)) await RecordedRuns.PerformanceAsync(sink, plain, subject, token).ConfigureAwait(false);
                    Clean(RecordedRuns.Text(sink.Records()), level + " harness and performance");
                }
            }
            CoreAssert.True(spooled > 0, "no spool file was ever read");
        }

        private static async Task SecretsControlAsync(CancellationToken token)
        {
            const string unknown = "canary-nobody-knows-31c7";
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            using (RecordingSubject subject = new RecordingSubject((r, t) => Task.FromResult(new SubjectResponse { Content = "red " + unknown, Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } })))
            {
                EvaluationRequest request = RunFixture.Request(subject);
                request.TelemetrySink = sink;
                request.Telemetry = Full();
                await RunFixture.RunAsync(request, token).ConfigureAwait(false);
                CoreAssert.True(RecordedRuns.Text(sink.Records()).Contains(unknown, StringComparison.Ordinal), "the unknown value is not in the records");
                sink = new MemoryTelemetrySink();
                request.TelemetrySink = sink;
                request.SecretValues.Add(unknown);
                await RunFixture.RunAsync(request, token).ConfigureAwait(false);
                CoreAssert.True(!(RecordedRuns.Text(sink.Records()).Contains(unknown, StringComparison.Ordinal)), "a listed value is in the records");
            }
        }

        private static async Task SameResultsAsync(CancellationToken token)
        {
            string everything = Outcome(await RecordedRuns.EverythingAsync(null, null, null, token).ConfigureAwait(false), false);
            string builtIn = Outcome(await RecordedRuns.BuiltInAsync(null, null, new Sycophant(), token).ConfigureAwait(false), true);
            string harness = Outcome(await RecordedRuns.HarnessAsync(null, null, "codex", "events", token).ConfigureAwait(false), true);
            foreach (TelemetryLevelEnum level in Enum.GetValues<TelemetryLevelEnum>())
            {
                foreach (bool? content in new bool?[] { null, false, true })
                {
                    TelemetryOptions o = new TelemetryOptions { Level = level, CaptureContent = content };
                    string name = level + " " + content;
                    CoreAssert.Equal(everything, Outcome(await RecordedRuns.EverythingAsync(new MemoryTelemetrySink(), o, null, token).ConfigureAwait(false), false), name);
                    CoreAssert.Equal(builtIn, Outcome(await RecordedRuns.BuiltInAsync(new MemoryTelemetrySink(), o, new Sycophant(), token).ConfigureAwait(false), true), name + " built in");
                }
                CoreAssert.Equal(harness, Outcome(await RecordedRuns.HarnessAsync(new MemoryTelemetrySink(), new TelemetryOptions { Level = level }, "codex", "events", token).ConfigureAwait(false), true), level + " harness");
            }
        }

        private static async Task FailingSinkAsync(CancellationToken token)
        {
            string expected = Outcome(await RecordedRuns.BuiltInAsync(null, null, null, token).ConfigureAwait(false), true);
            ScriptedSink failing = new ScriptedSink((n, t) => throw new IOException("the disk is full"));
            EvaluationReport report = await RecordedRuns.BuiltInAsync(failing, new TelemetryOptions { SinkRetries = 0, SinkRetryDelayMs = 0 }, null, token).ConfigureAwait(false);
            CoreAssert.Equal(expected, Outcome(report, true), "failing sink");
            CoreAssert.True(report.Warnings.Any(w => w.Contains("elemetry", StringComparison.Ordinal)), "no warning: " + String.Join("; ", report.Warnings));
            ScriptedSink slow = new ScriptedSink((n, t) => Task.Delay(TimeSpan.FromMinutes(5), t));
            Stopwatch sw = Stopwatch.StartNew();
            report = await RecordedRuns.BuiltInAsync(slow, new TelemetryOptions { Level = TelemetryLevelEnum.Full, DrainTimeoutSeconds = 1 }, null, token).ConfigureAwait(false);
            CoreAssert.Equal(expected, Outcome(report, true), "slow sink");
            CoreAssert.True(sw.Elapsed < TimeSpan.FromSeconds(60), "the run waited " + sw.Elapsed);
            CoreAssert.True(report.Warnings.Any(w => w.Contains("elemetry", StringComparison.Ordinal)), "no warning for the slow sink");
        }

        private static async Task CanceledAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                int calls = 0;
                using (RecordingSubject subject = new RecordingSubject(async (r, t) =>
                {
                    if (Interlocked.Increment(ref calls) == 3) await stop.CancelAsync().ConfigureAwait(false);
                    if (calls >= 3) await Task.Delay(Timeout.Infinite, t).ConfigureAwait(false);
                    return RecordingSubject.Red();
                }))
                {
                    EvaluationRequest request = RunFixture.Request(subject);
                    request.Concurrency = 2;
                    request.TelemetrySink = sink;
                    request.Telemetry = Full();
                    EvaluationReport report = await RunFixture.RunAsync(request, stop.Token).ConfigureAwait(false);
                    CoreAssert.True(!(report.Complete), "complete");
                }
            }
            List<TelemetryRecord> records = sink.Records();
            TelemetryAssert.Tree(records);
            CoreAssert.True(sink.Completed, "the sink was not completed");
            List<TrialTelemetry> trials = TelemetryAssert.Final<TrialTelemetry>(records);
            CoreAssert.Equal(6, trials.Count, "trials");
            CoreAssert.True(trials.Any(t => t.Status == TelemetryStatusEnum.Canceled && t.Outcome == "NotRun") && trials.Any(t => t.Status == TelemetryStatusEnum.Ok), "outcomes");
            RunTelemetry run = TelemetryAssert.Final<RunTelemetry>(records).Single();
            CoreAssert.Equal(TelemetryStatusEnum.Canceled, run.Status, "run");
            CoreAssert.True(run.Complete == false && run.IncompleteReason!.Contains("canceled", StringComparison.Ordinal), "reason " + run.IncompleteReason);

            // Canceling a pack run raises, and closes its records too.
            MemoryTelemetrySink packs = new MemoryTelemetrySink();
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
            using (FakeAgent agent = new FakeAgent(async (r, call, t) =>
            {
                await stop.CancelAsync().ConfigureAwait(false);
                await Task.Delay(Timeout.Infinite, t).ConfigureAwait(false);
                return "";
            }))
            {
                PackEvaluationRequest request = new PackEvaluationRequest { TelemetrySink = packs, RunId = "packs-canceled" };
                request.Packs.Add(RecordedRuns.Pack());
                bool canceled = false;
                try
                {
                    await new TaskPackEvaluator { AllowCommands = true, Judge = new VotingJudge("P") }.EvaluatePacksAsync(request, agent, stop.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    canceled = true;
                }
                CoreAssert.True(canceled, "the pack run did not raise");
            }
            TelemetryAssert.Tree(packs.Records());
            CoreAssert.Equal(TelemetryStatusEnum.Canceled, TelemetryAssert.Final<RunTelemetry>(packs.Records()).Single().Status, "pack run");
        }

        private static async Task RefusedAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            using (RecordingSubject subject = new RecordingSubject())
            {
                EvaluationRequest request = RunFixture.Request(subject);
                request.Dimensions = new List<string> { "no-such-thing" };
                request.TelemetrySink = sink;
                bool refused = false;
                try
                {
                    await RunFixture.RunAsync(request, token).ConfigureAwait(false);
                }
                catch (WaffleException)
                {
                    refused = true;
                }
                CoreAssert.True(refused, "not refused");
            }
            TelemetryAssert.Tree(sink.Records());
            CoreAssert.True(sink.Completed, "the sink was not completed");
            RunTelemetry run = TelemetryAssert.Final<RunTelemetry>(sink.Records()).Single();
            CoreAssert.True(run.Status == TelemetryStatusEnum.Error && run.IncompleteReason!.Contains("no-such-thing", StringComparison.Ordinal), run.Status + " " + run.IncompleteReason);
            CoreAssert.True(TelemetryAssert.Final<EventTelemetry>(sink.Records()).Any(e => e.EventType == TelemetryEventEnum.Error && e.Message!.Contains("no-such-thing", StringComparison.Ordinal)), "no error event");
        }

        private static async Task ToolCallsAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            EvaluationReport report = await RecordedRuns.BuiltInAsync(sink, Full(), null, token).ConfigureAwait(false);
            Dictionary<string, TelemetryRecord> byId = ById(sink.Records());
            List<ToolCallTelemetry> calls = TelemetryAssert.Final<ToolCallTelemetry>(sink.Records());
            CoreAssert.True(calls.Count > 50, calls.Count + " tool calls");
            CoreAssert.True(calls.All(c => byId[c.ParentId!] is TurnTelemetry && c.CaseId != null && c.Trial == 1 && c.Name != null && c.Arguments != null && c.Result != null && c.ArgumentParseMs >= 0 && c.DurationMs >= 0), "a call is incomplete");
            RunTelemetry run = TelemetryAssert.Final<RunTelemetry>(sink.Records()).Single();
            CoreAssert.Equal((long?)calls.Count, run.ToolCalls, "calls of the run");
            CoreAssert.Equal((long?)report.Cases.Sum(c => c.Trials.Count(t => t.Status == TrialStatusEnum.Graded)), run.Trials, "trials of the run");
            CoreAssert.Equal((long?)report.Cases.Sum(c => c.Trials.Sum(t => t.Checks.Count)), run.Checks, "checks of the run " + String.Join(", ", TelemetryAssert.Final<CheckTelemetry>(sink.Records()).Where(k => !report.Cases.Any(c => c.CaseId == k.CaseId && c.Trials.Any(t => t.Checks.Any(x => x.Id == k.CheckId)))).Select(k => k.CaseId + "/" + k.CheckId + "/" + k.Grader + "/" + k.Outcome).Take(5)));
            CoreAssert.Equal(report.Overall.Score, run.Score, "score");
            CoreAssert.Equal(report.ConfigurationHash, run.ConfigurationHash, "hash");
            CoreAssert.True(TelemetryAssert.Final<FileChangeTelemetry>(sink.Records()).Any(f => f.Diff != null && byId[f.ParentId!] is SessionTelemetry), "no file change");
            foreach (CaseResult c in report.Cases)
                foreach (TrialResult t in c.Trials.Where(t => t.Status == TrialStatusEnum.Graded))
                    CoreAssert.Equal((double?)t.Score, TelemetryAssert.Final<TrialTelemetry>(sink.Records().Where(r => r.CaseId == c.CaseId && r.Trial == t.Trial)).Single().Score, c.CaseId);
        }

        private static async Task HarnessAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            await RecordedRuns.HarnessAsync(sink, Full(), "codex", "events", token).ConfigureAwait(false);
            Dictionary<string, TelemetryRecord> byId = ById(sink.Records());
            List<HarnessTelemetry> episodes = TelemetryAssert.Final<HarnessTelemetry>(sink.Records());
            CoreAssert.Equal(3, episodes.Count, "episodes");
            foreach (HarnessTelemetry h in episodes)
            {
                CoreAssert.True(byId[h.ParentId!] is AttemptTelemetry, "parent");
                CoreAssert.True(h.SessionId == "thread-1" && h.Version == "fake-harness 1.0" && h.ReportedTurns == 1 && h.ReportedToolCalls == 1 && h.ExitCode == 0 && h.TimedOut == false, "episode " + RecordedRuns.Text(new[] { h }));
                CoreAssert.True(h.ProcessStartedUtc != null && h.ProcessStartMs >= 0 && h.FirstEventMs > 0 && h.FirstEventMs <= h.DurationMs, "times " + h.FirstEventMs + " of " + h.DurationMs);
                List<HarnessEventTelemetry> events = TelemetryAssert.Final<HarnessEventTelemetry>(sink.Records()).Where(e => e.ParentId == h.Id).OrderBy(e => e.Index).ToList();
                CoreAssert.Equal((long?)4, h.Events, "events");
                CoreAssert.Equal("0,1,2,3", String.Join(",", events.Select(e => e.Index)), "indexes");
                CoreAssert.Equal("thread.started,item.completed,item.completed,turn.completed", String.Join(",", events.Select(e => e.Type)), "types");
                CoreAssert.Equal("command_execution", events[1].ToolName, "tool");
            }
            CoreAssert.Equal(3, TelemetryAssert.Final<FileChangeTelemetry>(sink.Records()).Count(f => f.Path == "fake-output.txt" && f.Operation == FileOperationEnum.Created && byId[f.ParentId!] is TurnTelemetry), "files");
            CoreAssert.True(TelemetryAssert.Final<TrialTelemetry>(sink.Records()).All(t => t.SetupMs > 0 && t.CleanupMs > 0 && t.GradingMs > 0 && t.QueueMs >= 0), "stages");

            // A failed episode keeps what is known.
            sink = new MemoryTelemetrySink();
            await RecordedRuns.HarnessAsync(sink, Full(), "codex", "fail-exit", token).ConfigureAwait(false);
            TelemetryAssert.Tree(sink.Records());
            CoreAssert.True(TelemetryAssert.Final<HarnessTelemetry>(sink.Records()).All(h => h.Status == TelemetryStatusEnum.Error && h.ExitCode == 3 && h.Stderr!.Contains("fake harness failure", StringComparison.Ordinal)), "failed episodes");
        }

        private static async Task VotesAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            EvaluationReport report = await RecordedRuns.EverythingAsync(sink, Full(), null, token).ConfigureAwait(false);
            Dictionary<string, TelemetryRecord> byId = ById(sink.Records());
            List<JudgeVoteTelemetry> votes = TelemetryAssert.Final<JudgeVoteTelemetry>(sink.Records());
            List<JudgeVoteTelemetry> cases = votes.Where(v => !v.CaseId!.StartsWith("pack:", StringComparison.Ordinal)).ToList();
            CoreAssert.Equal(6, cases.Count, "votes for two cases");
            CoreAssert.Equal(1, votes.Count - cases.Count, "votes for the pack task");
            CoreAssert.True(votes.All(v => byId[v.ParentId!] is CheckTelemetry && v.Prompt != null && v.RawReply != null && v.Passed == true && v.AgreesWithResult == true && v.JudgeModel == "m-1"), "a vote is incomplete: " + RecordedRuns.Text(votes.Where(v => !(byId[v.ParentId!] is CheckTelemetry && v.Prompt != null && v.RawReply != null && v.Passed == true && v.AgreesWithResult == true && v.JudgeModel == "m-1"))));
            CoreAssert.Equal(1L, votes.Sum(v => v.ParseFailures ?? 0), "replies without a verdict");
            CoreAssert.True(cases.GroupBy(v => v.ParentId).All(g => String.Join(",", g.Select(v => v.Vote).Order()) == "1,2,3"), "numbers");
            CoreAssert.True(TelemetryAssert.Final<CheckTelemetry>(sink.Records()).Where(c => c.Judged == true && !c.CaseId!.StartsWith("pack:", StringComparison.Ordinal)).All(c => c.Votes == 3 && c.Agreement == 1), "agreement");
            CoreAssert.Equal(8, TelemetryAssert.Final<RequestTelemetry>(sink.Records()).Count(r => r.Purpose == RequestPurposeEnum.Judge && byId[r.ParentId!] is JudgeVoteTelemetry), "judge requests");
            PhaseTelemetry phase = TelemetryAssert.Final<PhaseTelemetry>(sink.Records()).Single(p => p.Phase == TelemetryPhaseEnum.Judge);
            CoreAssert.True(phase.ItemsPlanned == 6 && phase.ItemsCompleted == 6 && phase.ActiveMs > 0, "judge phase " + phase.ItemsPlanned + " " + phase.ItemsCompleted);
            CoreAssert.Equal(7L, report.Usage.JudgeRequests, "judge requests of the report");
        }

        private static async Task AttemptsAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            List<TrialMeasurement> measured = new List<TrialMeasurement>();
            using (RecordingSubject subject = RecordedRuns.Hosted())
            using (Runs.RecordingLimiter limiter = new Runs.RecordingLimiter(1))
            {
                EvaluationRequest request = RunFixture.Request(subject);
                request.Limiter = limiter;
                request.Telemetry = Full();
                request.TelemetrySink = sink;
                EvaluationEvents events = new EvaluationEvents { TrialMeasured = m => { lock (measured) measured.Add(m); } };
                await RunFixture.RunAsync(request, token, events).ConfigureAwait(false);
            }
            List<AttemptTelemetry> attempts = TelemetryAssert.Final<AttemptTelemetry>(sink.Records());
            Dictionary<string, TelemetryRecord> byId = ById(sink.Records());
            CoreAssert.Equal(measured.Sum(m => m.Attempts.Count), attempts.Count, "attempts");
            foreach (TrialMeasurement m in measured)
            {
                List<AttemptTelemetry> mine = attempts.Where(a => a.CaseId == m.CaseId && a.Trial == m.Trial).OrderBy(a => a.Number).ToList();
                CoreAssert.Equal(String.Join(";", m.Attempts.Select(a => a.Number + " " + a.DurationMs + " " + a.LimiterWaitMs + " " + a.RateLimitWaitMs)), String.Join(";", mine.Select(a => a.Number + " " + a.DurationMs + " " + a.LimiterWaitMs + " " + a.RateLimitWaitMs)), m.CaseId);
                TrialTelemetry trial = TelemetryAssert.Final<TrialTelemetry>(sink.Records().Where(r => r.CaseId == m.CaseId)).Single(t => t.Trial == m.Trial);
                CoreAssert.True(trial.QueueMs == m.PlaceWaitMs && (m.GradingMs <= 0 || trial.GradingMs == m.GradingMs), "stages of " + m.CaseId);
            }
            AttemptTelemetry retried = attempts.Single(a => a.RetryDecision == TelemetryRetryEnum.Retried);
            CoreAssert.True(retried.Number == 1 && retried.StatusCode == 503 && retried.ErrorClass != null, "first attempt");
            RequestTelemetry parent = (RequestTelemetry)byId[retried.ParentId!];
            CoreAssert.True(parent.Attempts == 2 && parent.Retries == 1 && parent.Status == TelemetryStatusEnum.Ok, "request");
            CoreAssert.Equal(1, TelemetryAssert.Final<EventTelemetry>(sink.Records()).Count(e => e.EventType == TelemetryEventEnum.Retry), "retry events");
        }

        private static async Task StepsAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            EvaluationReport report = await RecordedRuns.EverythingAsync(sink, Full(), null, token).ConfigureAwait(false);
            CoreAssert.True(TelemetryAssert.Final<RunTelemetry>(sink.Records()).Single().Id == report.RunId && report.RunId == "run-everything", "one run");
            Dictionary<TelemetryPhaseEnum, PhaseTelemetry> phases = TelemetryAssert.Final<PhaseTelemetry>(sink.Records()).ToDictionary(p => p.Phase!.Value);
            CoreAssert.Equal(Enum.GetValues<TelemetryPhaseEnum>().Length, phases.Count, "phases");
            List<TelemetryRecord> all = sink.Records().ToList();
            foreach (TelemetryPhaseEnum step in new[] { TelemetryPhaseEnum.Evaluate, TelemetryPhaseEnum.Judge, TelemetryPhaseEnum.Performance, TelemetryPhaseEnum.Packs })
            {
                int opened = all.FindIndex(r => r.Id == phases[step].Id && r.Status == TelemetryStatusEnum.Running);
                int closed = all.FindIndex(r => r.Id == phases[step].Id && r.Status != TelemetryStatusEnum.Running);
                CoreAssert.True(opened >= 0 && opened < closed && all.FindIndex(r => r.ParentId == phases[step].Id) is int child && (child < 0 || opened < child), "a step is written when it starts: " + step + " " + opened + " " + closed);
            }
            List<PerformanceSampleTelemetry> samples = TelemetryAssert.Final<PerformanceSampleTelemetry>(sink.Records());
            CoreAssert.Equal(report.Performance!.Samples.Count, samples.Count, "samples");
            CoreAssert.True(samples.All(s => s.ParentId == phases[TelemetryPhaseEnum.Performance].Id), "parents");
            foreach (PerformanceSample p in report.Performance.Samples.Where(p => p.Succeeded))
                CoreAssert.True(samples.Any(s => s.Workload == p.Workload && s.Repetition == p.Iteration && s.OutputTokensPerSecond == p.OutputTokensPerSecond && s.TotalMs == p.TotalMs), "sample of " + p.Workload);
            List<TrialTelemetry> packs = TelemetryAssert.Final<TrialTelemetry>(sink.Records()).Where(t => t.CaseId!.StartsWith("pack:", StringComparison.Ordinal)).ToList();
            CoreAssert.Equal(report.Packs!.PlannedTrials, packs.Count, "pack trials");
            CoreAssert.True(packs.All(t => t.Status == TelemetryStatusEnum.Ok && t.SetupMs > 0 && t.CleanupMs > 0 && t.GradingMs > 0), "pack stages");
            CoreAssert.True(TelemetryAssert.Final<FileChangeTelemetry>(sink.Records()).Any(f => f.Path == "added.txt" && f.LineEndingsAfter == LineEndingEnum.CrLf && f.LinesAdded == 2), "file change");
            WorkspaceCommandTelemetry command = TelemetryAssert.Final<WorkspaceCommandTelemetry>(sink.Records()).Single();
            CoreAssert.True(ById(sink.Records())[command.ParentId!] is CheckTelemetry && command.Executable == (PackBuilder.HasShell ? "sh" : "cmd") && command.ExitCode == 0 && command.StdoutBytes == (PackBuilder.HasShell ? 4 : 5) && command.StderrBytes > 0 && command.Output!.Count == 2, "command " + RecordedRuns.Text(new[] { command }));
        }

        private static async Task ResumedAsync(CancellationToken token)
        {
            MemoryTelemetrySink a = new MemoryTelemetrySink();
            MemoryTelemetrySink b = new MemoryTelemetrySink();
            List<EvaluationReport> reports = await RecordedRuns.StoppedAndResumedAsync(a, b, Full(), token).ConfigureAwait(false);
            List<EvaluationReport> plain = await RecordedRuns.StoppedAndResumedAsync(null, null, null, token).ConfigureAwait(false);
            CoreAssert.Equal(Outcome(plain[1], true), Outcome(reports[1], true), "resumed result");
            HashSet<string> first = new HashSet<string>(a.Records().Where(r => !(r is RunTelemetry)).Select(r => r.Id), StringComparer.Ordinal);
            List<string> twice = b.Records().Where(r => !(r is RunTelemetry) && first.Contains(r.Id)).Select(r => r.Id).ToList();
            CoreAssert.True(twice.Count == 0, "ids in both parts: " + String.Join(", ", twice.Take(5)));
            CoreAssert.True(a.Records().Concat(b.Records()).All(r => r.RunId == "run-in-parts"), "run id");
            List<string> finished = TelemetryAssert.Final<TrialTelemetry>(a.Records()).Where(t => t.Outcome != "NotRun").Concat(TelemetryAssert.Final<TrialTelemetry>(b.Records())).Select(t => t.CaseId + "#" + t.Trial).ToList();
            CoreAssert.True(finished.Count == finished.Distinct().Count(), "a trial ran twice");
            CoreAssert.Equal(reports[1].Cases.Sum(c => c.Trials.Count(t => t.Status != TrialStatusEnum.NotApplicable)), finished.Count, "trials of both parts");
            EventTelemetry resumed = TelemetryAssert.Final<EventTelemetry>(b.Records()).Single(e => e.EventType == TelemetryEventEnum.Resumed);
            CoreAssert.True(resumed.Attributes!["part"] == "1" && Int32.Parse(resumed.Attributes["finishedTrials"], CultureInfo.InvariantCulture) > 0, "resumed event after " + reports[0].IncompleteReason);
            CoreAssert.True(!(TelemetryAssert.Final<EventTelemetry>(a.Records()).Any(e => e.EventType == TelemetryEventEnum.Resumed)), "the first part says it was resumed");
        }

        private static async Task PartsAsync(CancellationToken token)
        {
            // Every part but the last is canceled while a trial is under way, so that this trial runs again in the next one.
            MemoryJournal journal = new MemoryJournal();
            HashSet<string> finished = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            int interrupted = 0;
            EvaluationReport? report = null;
            for (int part = 0; part < 4; part++)
            {
                MemoryTelemetrySink sink = new MemoryTelemetrySink();
                int calls = 0;
                using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    bool last = part == 3;
                    using (RecordingSubject subject = new RecordingSubject(async (r, t) =>
                    {
                        if (Interlocked.Increment(ref calls) == 2 && !last)
                        {
                            await stop.CancelAsync().ConfigureAwait(false);
                            await Task.Delay(Timeout.Infinite, t).ConfigureAwait(false);
                        }
                        return RecordingSubject.Red();
                    }))
                    {
                        EvaluationRequest request = RunFixture.Request(subject);
                        request.Concurrency = 1;
                        request.RunId = "run-parts";
                        request.TelemetrySink = sink;
                        if (part == 0) request.Journal = journal;
                        report = part == 0 ? await RunFixture.RunAsync(request, stop.Token).ConfigureAwait(false) : await SuiteValidationTests.Evaluator().ResumeAsync(request, journal, null, stop.Token).ConfigureAwait(false);
                    }
                }
                List<TelemetryRecord> records = sink.Records();
                TelemetryAssert.Tree(records);
                List<TrialTelemetry> trials = TelemetryAssert.Final<TrialTelemetry>(records);
                foreach (TrialTelemetry t in trials) CoreAssert.True(!finished.Contains(t.CaseId + "#" + t.Trial), "part " + part + " records the restored trial " + t.CaseId + "#" + t.Trial);
                List<AttemptTelemetry> attempts = TelemetryAssert.Final<AttemptTelemetry>(records);
                CoreAssert.Equal(calls, attempts.Count, "attempts of part " + part);
                foreach (string id in records.Where(r => !(r is RunTelemetry)).Select(r => r.Id).Distinct()) CoreAssert.True(ids.Add(id), "part " + part + " uses the id " + id + " again");
                if (part > 0) CoreAssert.True(trials.All(t => t.Id.Contains("~p" + part, StringComparison.Ordinal)), "ids of part " + part);
                finished.UnionWith(trials.Where(t => t.Status == TelemetryStatusEnum.Ok).Select(t => t.CaseId + "#" + t.Trial));
                interrupted += trials.Count(t => t.Status == TelemetryStatusEnum.Canceled && attempts.Any(a => a.CaseId == t.CaseId && a.Trial == t.Trial));
            }
            CoreAssert.True(report!.Complete && finished.Count == report.Cases.Sum(c => c.Trials.Count), "every trial finished in one part: " + finished.Count);
            CoreAssert.Equal(3, interrupted, "trials that ran again");
        }

        private static async Task RepeatedAsync(CancellationToken token)
        {
            foreach (bool repeat in new[] { false, true })
            {
                MemoryJournal journal = new MemoryJournal();
                List<List<TelemetryRecord>> parts = new List<List<TelemetryRecord>>();
                EvaluationReport? report = null;
                // The endpoint is away for one template in the first two parts, and back in the third.
                for (int part = 0; part < 3; part++)
                {
                    bool away = part < 2;
                    MemoryTelemetrySink sink = new MemoryTelemetrySink();
                    using (RecordingSubject subject = new RecordingSubject((r, t) => away && RecordingSubject.TemplateOf(r) == "writing.a" ? throw new SubjectException("away", 400) : Task.FromResult(RecordingSubject.Red())))
                    {
                        EvaluationRequest request = RunFixture.Request(subject);
                        request.RunId = "run-repeated";
                        request.MaxErrorRate = 0;
                        request.RetryErroredTrials = repeat;
                        request.TelemetrySink = sink;
                        if (part == 0) request.Journal = journal;
                        report = part == 0 ? await RunFixture.RunAsync(request, token).ConfigureAwait(false) : await SuiteValidationTests.Evaluator().ResumeAsync(request, journal, null, token).ConfigureAwait(false);
                    }
                    TelemetryAssert.Tree(sink.Records());
                    parts.Add(sink.Records());
                }
                List<List<TrialTelemetry>> trials = parts.Select(p => TelemetryAssert.Final<TrialTelemetry>(p)).ToList();
                CoreAssert.Equal("Error", String.Join(",", trials[0].Where(t => t.CaseId!.StartsWith("writing.a", StringComparison.Ordinal)).Select(t => t.Outcome).Distinct()), "first attempts");
                int errored = trials[0].Count(t => t.Status == TelemetryStatusEnum.Error);
                CoreAssert.True(errored > 0 && errored < trials[0].Count, "errored trials " + errored);
                CoreAssert.Equal(repeat ? errored : 0, trials[1].Count, "trials of the second part");
                CoreAssert.Equal(repeat ? errored : 0, trials[2].Count, "trials of the third part");
                CoreAssert.True(trials[1].All(t => t.Status == TelemetryStatusEnum.Error) && trials[2].All(t => t.Status == TelemetryStatusEnum.Ok), "how the later attempts ended");
                List<string> ids = parts.SelectMany(p => p.Where(r => !(r is RunTelemetry)).Select(r => r.Id).Distinct()).ToList();
                CoreAssert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count(), "an id was used in two parts");
                CoreAssert.Equal(report!.Complete, repeat, "complete");
                if (!repeat) continue;
                string Trials(IEnumerable<TrialTelemetry> list) => String.Join(",", list.Select(t => t.CaseId + "#" + t.Trial).Order(StringComparer.Ordinal));
                CoreAssert.Equal(Trials(trials[0].Where(t => t.Status == TelemetryStatusEnum.Error)), Trials(trials[2]), "the errored trials and no others");
                CoreAssert.Equal((int?)(2 * errored), report.RepeatedTrials, "the report counts them");
            }
        }

        private static async Task PackPartsAsync(CancellationToken token)
        {
            TaskPack pack = new PackBuilder().Add("rubric.md", "The answer says done.").Task("a", "{'type':'rubric','rubric':'rubric.md'}").Task("b", "{'type':'rubric','rubric':'rubric.md'}").Valid();
            List<TaskResult> finished = new List<TaskResult>();
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            for (int part = 0; part < 4; part++)
            {
                MemoryTelemetrySink sink = new MemoryTelemetrySink();
                using (FakeAgent agent = new FakeAgent((r, n, t) => Task.FromResult("done")))
                {
                    PackEvaluationRequest request = new PackEvaluationRequest { Packs = new List<TaskPack> { pack }, RunId = "packs-in-parts", TelemetrySink = sink, Settings = new RunSettings { Trials = 2, Concurrency = 1 }, Finished = finished.ToList() };
                    // The first continuation needs no number.
                    if (part > 1) request.Telemetry = new TelemetryOptions { Part = part };
                    int before = finished.Count;
                    // One trial, then nothing new but a limit that is already reached, then the rest.
                    if (part < 2) request.Settings.Limits = new RunLimits { MaxRequests = part + 1, IncludeJudge = false };
                    if (part == 2) request.Settings.Limits = new RunLimits { MaxRequests = 2, IncludeJudge = false };
                    PackEvaluation result = await new TaskPackEvaluator { Judge = new VotingJudge("P") }.EvaluatePacksAsync(request, agent, token).ConfigureAwait(false);
                    TelemetryAssert.Tree(sink.Records());
                    List<TrialTelemetry> trials = TelemetryAssert.Final<TrialTelemetry>(sink.Records());
                    CoreAssert.Equal(4 - before, trials.Count, "trial records of part " + part);
                    CoreAssert.Equal(part == 2 ? 0 : part == 3 ? 2 : 1, trials.Count(t => t.Outcome == "Passed"), "trials that ran in part " + part);
                    CoreAssert.Equal(agent.Calls, TelemetryAssert.Final<HarnessTelemetry>(sink.Records()).Count, "episodes of part " + part);
                    foreach (TaskResult done in finished) CoreAssert.True(!trials.Any(t => t.CaseId == "pack:small/" + done.Task && t.Trial == done.Trial + 1), "part " + part + " records a trial that was taken over");
                    foreach (string id in sink.Records().Where(r => !(r is RunTelemetry)).Select(r => r.Id).Distinct()) CoreAssert.True(ids.Add(id), "part " + part + " uses the id " + id + " again");
                    CoreAssert.Equal(part == 3, result.Complete, "complete");
                    finished = result.Packs.SelectMany(p => p.Tasks.SelectMany(t => t.Trials)).ToList();
                }
            }
            CoreAssert.Equal(4, finished.Count, "all trials");
        }

        private static async Task LimitsAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            await RecordedRuns.StoppedAndResumedAsync(sink, null, null, token).ConfigureAwait(false);
            EventTelemetry limit = TelemetryAssert.Final<EventTelemetry>(sink.Records()).Single(e => e.EventType == TelemetryEventEnum.Limit);
            CoreAssert.True(limit.Limit == "limits.maxTokens" && limit.Attributes!["used"].EndsWith(" of 1060", StringComparison.Ordinal), "limit " + limit.Limit);
            CoreAssert.Equal("limits.maxTokens", String.Join(",", TelemetryAssert.Final<PhaseTelemetry>(sink.Records()).Single(p => p.Phase == TelemetryPhaseEnum.Evaluate).LimitsReached!), "phase");
            foreach (string name in new[] { "limits.maxRequests", "stepTimeoutSeconds", "runTimeoutSeconds", "trialTimeoutSeconds", "stopAfterIdenticalErrors" })
            {
                MemoryTelemetrySink each = new MemoryTelemetrySink();
                using (RecordingSubject subject = new RecordingSubject(async (r, t) =>
                {
                    if (name == "stopAfterIdenticalErrors") throw new SubjectException("always the same", 400);
                    if (name.EndsWith("TimeoutSeconds", StringComparison.Ordinal)) await Task.Delay(Timeout.Infinite, t).ConfigureAwait(false);
                    return RecordingSubject.Red();
                }))
                {
                    EvaluationRequest request = RunFixture.Request(subject);
                    request.Concurrency = 1;
                    if (name == "limits.maxRequests") request.Profile = RunFixture.Profile("\"behavior\":{\"limits\":{\"maxRequests\":2}}");
                    if (name == "stepTimeoutSeconds") request.StepTimeoutSeconds = 1;
                    if (name == "runTimeoutSeconds") request.RunTimeoutSeconds = 1;
                    if (name == "stopAfterIdenticalErrors") request.StopAfterIdenticalErrors = 2;
                    if (name == "trialTimeoutSeconds")
                    {
                        request.TrialTimeoutSeconds = 1;
                        request.StopAfterIdenticalErrors = 0;
                        request.Concurrency = 8;
                    }
                    request.TelemetrySink = each;
                    await RunFixture.RunAsync(request, token).ConfigureAwait(false);
                }
                TelemetryAssert.Tree(each.Records());
                List<EventTelemetry> limits = TelemetryAssert.Final<EventTelemetry>(each.Records()).Where(e => e.EventType == TelemetryEventEnum.Limit).ToList();
                CoreAssert.True(limits.Count > 0 && limits.All(e => e.Limit == name), name + " but got " + String.Join(",", limits.Select(e => e.Limit)));
                if (name == "trialTimeoutSeconds") CoreAssert.True(TelemetryAssert.Final<TrialTelemetry>(each.Records()).All(t => t.Status == TelemetryStatusEnum.TimedOut && t.StopReason == name), "trials");
            }
        }

        private static async Task ProfileLevelAsync(CancellationToken token)
        {
            foreach (TelemetryLevelEnum? given in new TelemetryLevelEnum?[] { null, TelemetryLevelEnum.Full })
            {
                foreach (string level in new[] { "summary", "standard", "full" })
                {
                    MemoryTelemetrySink sink = new MemoryTelemetrySink();
                    using (RecordingSubject subject = new RecordingSubject())
                    {
                        EvaluationRequest request = RunFixture.Request(subject);
                        request.Profile = RunFixture.Profile("\"judging\":{}", "\"telemetryLevel\":\"" + level + "\",");
                        request.TelemetrySink = sink;
                        if (given != null) request.Telemetry = new TelemetryOptions { Level = given.Value };
                        await RunFixture.RunAsync(request, token).ConfigureAwait(false);
                    }
                    string expected = given == null ? level : "full";
                    RunTelemetry run = TelemetryAssert.Final<RunTelemetry>(sink.Records()).Single();
                    CoreAssert.Equal(expected, run.TelemetryLevel, "level");
                    CoreAssert.Equal(expected, run.Settings!["telemetryLevel"], "setting");
                    CoreAssert.Equal(expected != "summary", sink.Records().Any(r => r is AttemptTelemetry), expected + " attempts");
                    CoreAssert.True(sink.Records().Any(r => r is TrialTelemetry), expected + " trials");
                }
            }
        }

        private static async Task ScopedContentAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            using (RecordingSubject subject = new RecordingSubject())
            {
                EvaluationRequest request = RunFixture.Request(subject);
                request.Profile = RunFixture.Profile("\"behavior\":{\"captureContent\":false,\"dimensions\":{\"writing\":{\"captureContent\":true}}},\"judging\":{\"captureContent\":false}");
                request.Judge = new VotingJudge("P");
                request.TelemetrySink = sink;
                await RunFixture.RunAsync(request, token).ConfigureAwait(false);
                CoreAssert.True(subject.Received.All(r => r.CaptureContent == RecordingSubject.TemplateOf(r).StartsWith("writing", StringComparison.Ordinal)), "what the subject was asked for");
            }
            List<TurnTelemetry> turns = TelemetryAssert.Final<TurnTelemetry>(sink.Records());
            CoreAssert.True(turns.Count == 8, turns.Count + " turns");
            foreach (TurnTelemetry t in turns)
            {
                bool writing = t.CaseId!.StartsWith("writing", StringComparison.Ordinal);
                CoreAssert.Equal(writing, t.UserText != null, "text of " + t.CaseId);
                if (!writing) CoreAssert.Equal(TelemetryMissingEnum.CaptureDisabled, t.Missing!["userText"], "reason");
                CoreAssert.True(t.InputBytes > 0, "size");
            }
            List<JudgeVoteTelemetry> votes = TelemetryAssert.Final<JudgeVoteTelemetry>(sink.Records());
            CoreAssert.True(votes.Count == 2 && votes.All(v => v.Evidence == null && v.Missing!["evidence"] == TelemetryMissingEnum.CaptureDisabled), "judging has a setting of its own");
        }

        private static async Task NoSinkAsync(CancellationToken token)
        {
            using (RecordingSubject subject = new RecordingSubject())
            {
                EvaluationRequest request = RunFixture.Request(subject);
                request.Telemetry = Full();
                EvaluationReport report = await RunFixture.RunAsync(request, token).ConfigureAwait(false);
                CoreAssert.True(subject.Received.Count > 0 && subject.Received.All(r => !r.CaptureContent), "content was asked for");
                CoreAssert.True(!(report.ResolvedSettings!.Any(r => r.Setting == "telemetryLevel" && r.Value == "full")), "options without a sink changed a setting");
            }
        }

        private static async Task ParallelAsync(CancellationToken token)
        {
            List<Task<List<TelemetryRecord>>> runs = Enumerable.Range(0, 6).Select(i => Task.Run(async () =>
            {
                MemoryTelemetrySink sink = new MemoryTelemetrySink();
                using (RecordingSubject subject = new RecordingSubject(async (r, t) =>
                {
                    await Task.Delay(1, t).ConfigureAwait(false);
                    return RecordingSubject.Red();
                }))
                {
                    EvaluationRequest request = RunFixture.Request(subject);
                    request.RunId = "run-" + i;
                    request.Variants = 20;
                    request.Trials = 2;
                    request.Concurrency = 16;
                    request.Judge = new VotingJudge("PPF");
                    request.Votes = 3;
                    request.TelemetrySink = sink;
                    await RunFixture.RunAsync(request, token).ConfigureAwait(false);
                }
                return sink.Records();
            }, token)).ToList();
            List<TelemetryRecord>[] all = await Task.WhenAll(runs).ConfigureAwait(false);
            for (int i = 0; i < all.Length; i++)
            {
                TelemetryAssert.Tree(all[i]);
                CoreAssert.True(all[i].All(r => r.RunId == "run-" + i), "records of another run in " + i);
                CoreAssert.Equal(160, TelemetryAssert.Final<TrialTelemetry>(all[i]).Count, "trials");
                CoreAssert.Equal(120, TelemetryAssert.Final<JudgeVoteTelemetry>(all[i]).Count, "votes");
                CoreAssert.Equal((long?)160, TelemetryAssert.Final<RunTelemetry>(all[i]).Single().Trials, "total");
            }
        }

        private static void Clean(string text, string where)
        {
            foreach (string c in RecordedRuns.Canaries) CoreAssert.True(!(text.Contains(c, StringComparison.Ordinal)), c + " is in the " + where);
        }

        // Everything about a report that telemetry could change. What a sink adds to the warnings is left out.
        private static string Outcome(EvaluationReport report, bool transcripts)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(report.ConfigurationHash).Append(' ').Append(report.Overall.Score).Append(' ').Append(report.Complete).Append('\n');
            foreach (DimensionResult d in report.Dimensions) sb.Append(d.Id).Append(' ').Append(d.Score).Append('\n');
            foreach (CaseResult c in report.Cases)
                foreach (TrialResult t in c.Trials)
                {
                    // Which case meets the failing first request depends on timing where several run at once.
                    sb.Append(c.CaseId).Append(' ').Append(t.Trial).Append(' ').Append(t.Status).Append(' ').Append(t.Score);
                    if (transcripts) sb.Append(' ').Append(t.Usage?.InputTokens).Append(' ').Append(t.Usage?.OutputTokens);
                    sb.Append(' ').AppendJoin(',', t.Checks.Select(k => k.Id + "=" + k.Status)).Append('\n');
                }
            return sb.ToString();
        }

        private static IEnumerable<TelemetryRecord> Ended(IEnumerable<TelemetryRecord> records)
        {
            return records.Where(r => r.Status != TelemetryStatusEnum.Running);
        }

        private static Dictionary<string, TelemetryRecord> ById(IEnumerable<TelemetryRecord> records)
        {
            return Ended(records).ToDictionary(r => r.Id, StringComparer.Ordinal);
        }

        private static TelemetryOptions Full()
        {
            return new TelemetryOptions { Level = TelemetryLevelEnum.Full, Transcripts = TranscriptRetentionEnum.All };
        }
    }
}
