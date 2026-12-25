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
    using Test.Shared.Stub;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Graders;
    using Waffle.Hosting;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;
    using Waffle.Telemetry;

    /// <summary>
    /// Size of a trace and time spent on recording, with the prompts and reference answers of the built-in cases. Bounds are
    /// wide so that a busy build server passes. Set WAFFLE_TELEMETRY_MEASURE to a file path to run longer and write the
    /// measured numbers there.
    /// </summary>
    public static class TelemetryVolumeTests
    {
        private const string _Suite = "Telemetry-Volume";
        private static readonly string? _Report = Environment.GetEnvironmentVariable("WAFFLE_TELEMETRY_MEASURE");

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Telemetry volume", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Size", "The trace of real cases stays within its size limits at every level", SizeAsync),
                new TestCaseDescriptor(_Suite, "Overhead", "Full recording adds little to the time of a trial", OverheadAsync)
            });
        }

        private static async Task SizeAsync(CancellationToken token)
        {
            List<CaseInstance> cases = await CasesAsync(_Report != null, token).ConfigureAwait(false);
            await TelemetryAssert.InFolderAsync(async folder =>
            {
                foreach (TelemetryLevelEnum level in Enum.GetValues<TelemetryLevelEnum>())
                {
                    string path = Path.Combine(folder, level + JsonLinesTelemetrySink.Extension);
                    TelemetryRecorder recorder = new TelemetryRecorder("r", new TelemetryOptions { Level = level, DrainTimeoutSeconds = 300 }, new JsonLinesTelemetrySink(path));
                    List<double> cost = new List<double>();
                    Stopwatch sw = Stopwatch.StartNew();
                    int n = 0;
                    foreach (CaseInstance c in cases)
                    {
                        TelemetryScope<CaseTelemetry> scope = recorder.Run.Begin(CaseMapper.From(c, null, 3, null));
                        for (int t = 1; t <= 3; t++)
                        {
                            SubjectResponse[] replies = Replies(c, recorder.WantsBodies);
                            long start = Stopwatch.GetTimestamp();
                            await TrialAsync(scope, c, t, (i, ask) => Task.FromResult(replies[i]), n % 5 != 0).ConfigureAwait(false);
                            cost.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                            n++;
                        }
                        scope.End();
                    }
                    double recording = sw.Elapsed.TotalMilliseconds;
                    recorder.Run.End();
                    TelemetryStatus status = await recorder.CompleteAsync(CancellationToken.None).ConfigureAwait(false);
                    CoreAssert.True(status.TelemetryComplete, String.Join("; ", status.Warnings));
                    long bytes = new FileInfo(path).Length;
                    cost.Sort();
                    Note(level + ": " + cases.Count + " cases, " + n + " trials, " + status.Recorded + " records, " + bytes + " bytes compressed, " + Text(bytes / 1024.0 / n) + " KB per trial; recording took " + Text(cost[cost.Count / 2] * 1000) + " us per trial (median), "
                        + Text(cost[(int)(cost.Count * 0.99)] * 1000) + " us (p99); run " + Text(recording) + " ms, delivered after " + Text(sw.Elapsed.TotalMilliseconds) + " ms; peak spool " + status.PeakSpoolBytes + " bytes");
                    CoreAssert.True(bytes / (double)n < (level == TelemetryLevelEnum.Full ? 50000 : 15000), level + " takes " + bytes / n + " bytes per trial");
                    CoreAssert.True(cost[cost.Count / 2] < 10, "recording a trial took " + cost[cost.Count / 2] + " ms at " + level);
                }
            }).ConfigureAwait(false);
        }

        private static async Task OverheadAsync(CancellationToken token)
        {
            List<CaseInstance> cases = (await CasesAsync(false, token).ConfigureAwait(false)).Where((c, i) => i % 3 == 0).ToList();
            int rounds = _Report == null ? 1 : 5;
            foreach (int delay in _Report == null ? new int[] { 20 } : new int[] { 0, 20, 200 })
            {
                using (StubModelServer server = new StubModelServer(r => new StubReply { Content = "The answer is 42. " + new string('x', 400), DelayMs = delay }))
                using (OpenAiCompatibleSubject subject = new OpenAiCompatibleSubject(new ApiSubjectOptions { Endpoint = server.OpenAiEndpoint, Model = "stub-model-a" }))
                {
                    await TelemetryAssert.InFolderAsync(async folder =>
                    {
                        List<double> off = new List<double>();
                        List<double> on = new List<double>();
                        TelemetryRecorder recorder = new TelemetryRecorder("r", new TelemetryOptions { Level = TelemetryLevelEnum.Full }, new JsonLinesTelemetrySink(Path.Combine(folder, "a.gz")));
                        TelemetryScope root = recorder.Run;
                        TelemetryScope none = Detached();
                        int n = 0;
                        for (int i = 0; i < rounds; i++)
                        {
                            foreach (CaseInstance c in cases.Take(delay == 200 ? 40 : cases.Count))
                            {
                                // Taking turns keeps a change in the speed of the computer out of the comparison.
                                foreach (bool record in n++ % 2 == 0 ? new bool[] { false, true } : new bool[] { true, false })
                                {
                                    TelemetryScope<CaseTelemetry> scope = (record ? root : none).Begin(CaseMapper.From(c, null, 1, null));
                                    long start = Stopwatch.GetTimestamp();
                                    await TrialAsync(scope, c, 1, async (k, ask) =>
                                    {
                                        ask.CaptureContent = record;
                                        return await subject.SendAsync(ask, token).ConfigureAwait(false);
                                    }, true).ConfigureAwait(false);
                                    double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                                    scope.End();
                                    if (n > 5) (record ? on : off).Add(ms);
                                }
                            }
                        }
                        recorder.Run.End();
                        TelemetryStatus status = await recorder.CompleteAsync(CancellationToken.None).ConfigureAwait(false);
                        CoreAssert.True(status.TelemetryComplete, String.Join("; ", status.Warnings));
                        double a = Median(off);
                        double b = Median(on);
                        Note("model delay " + delay + " ms: " + off.Count + " trials each, median trial " + Text(a) + " ms without and " + Text(b) + " ms with full recording (" + Text((b - a) / a * 100) + "%)");
                        CoreAssert.True(b <= a * 1.25 + 5, "a trial took " + b + " ms with recording and " + a + " ms without");
                    }).ConfigureAwait(false);
                }
            }
        }

        private static async Task<List<CaseInstance>> CasesAsync(bool thorough, CancellationToken token)
        {
            EvaluationRequest request = new EvaluationRequest { Seed = 1234 };
            if (thorough) request.Targets = CaseTargets.ForDepth("thorough");
            else request.Variants = 1;
            EvaluationPlan plan = await new WaffleEvaluator().PlanAsync(request, token).ConfigureAwait(false);
            return plan.Cases.Select(c => c.Case).ToList();
        }

        private static async Task TrialAsync(TelemetryScope parent, CaseInstance c, int number, Func<int, SubjectRequest, Task<SubjectResponse>> send, bool pass)
        {
            int next = 0;
            using (TelemetryScope<TrialTelemetry> trial = parent.Begin(new TrialTelemetry { Trial = number }))
            {
                for (int s = 0; s < c.Sessions.Count; s++)
                {
                    using (TelemetryScope<SessionTelemetry> session = trial.Begin(CaseMapper.From(c.Sessions[s], s, null)))
                    {
                        SubjectRequest ask = new SubjectRequest { System = c.Sessions[s].System };
                        for (int u = 0; u < c.Sessions[s].Turns.Count; u++)
                        {
                            using (TelemetryScope<TurnTelemetry> turn = session.Begin(CaseMapper.Turn(c.Sessions[s].Turns[u].User, u)))
                            {
                                ask.Messages.Add(new ChatMessage { Role = MessageRoleEnum.User, Content = c.Sessions[s].Turns[u].User });
                                using (TelemetryScope<RequestTelemetry> request = turn.Begin(RequestMapper.From(ask, TelemetryScript.Subject(), RequestPurposeEnum.Subject)))
                                {
                                    using (TelemetryScope<AttemptTelemetry> attempt = request.Begin(new AttemptTelemetry { LimiterWaitMs = 0 }))
                                    {
                                        SubjectResponse r = await send(next++, ask).ConfigureAwait(false);
                                        RequestMapper.Succeeded(attempt.Record, r);
                                        attempt.End();
                                        ask.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Assistant, Content = r.Content });
                                        CaseMapper.Answered(turn.Record, r.Content);
                                    }
                                    request.End();
                                }
                                turn.End();
                            }
                        }
                        session.End();
                    }
                }
                foreach (GraderSpec g in c.Graders)
                    using (TelemetryGrading grading = trial.BeginGrading(g))
                        grading.Complete(g.Checks.Select(k => new CheckResult { Id = k.Id, Status = pass ? CheckStatusEnum.Passed : CheckStatusEnum.Failed, Evidence = "found the expected text" }).ToList());
                trial.End(pass ? TelemetryStatusEnum.Ok : TelemetryStatusEnum.Failed);
            }
        }

        private static SubjectResponse[] Replies(CaseInstance c, bool bodies)
        {
            List<SubjectResponse> ret = new List<SubjectResponse>();
            StringBuilder ask = new StringBuilder();
            foreach (SessionScript s in c.Sessions)
            {
                ask.Clear();
                ask.Append(s.System);
                foreach (TurnScript t in s.Turns)
                {
                    ask.Append(t.User);
                    string text = t.Reference.Text;
                    SubjectExchange x = TelemetryScript.Exchange("");
                    x.Parts = null;
                    x.RequestBody = null;
                    x.ResponseBody = null;
                    if (bodies)
                    {
                        // The form of an OpenAI stream, with four characters in each event.
                        StringBuilder body = new StringBuilder();
                        x.Parts = new List<StreamPart>();
                        for (int i = 0; i < text.Length; i += 4)
                        {
                            string piece = text.Substring(i, Math.Min(4, text.Length - i));
                            body.Append("data: {\"id\":\"chatcmpl-").Append(ret.Count).Append("\",\"object\":\"chat.completion.chunk\",\"created\":1790000000,\"model\":\"model-a-1\",\"choices\":[{\"index\":0,\"delta\":{\"content\":")
                                .Append(JsonSerializer.Serialize(piece, TelemetryJsonContext.Default.String)).Append("},\"finish_reason\":null}]}\n\n");
                            x.Parts.Add(new StreamPart { OffsetMs = 100 + i * 5.137, Characters = piece.Length });
                        }
                        x.ResponseBody = body.ToString();
                        x.RequestBody = "{\"model\":\"model-a\",\"stream\":true,\"messages\":[{\"role\":\"user\",\"content\":" + JsonSerializer.Serialize(ask.ToString(), TelemetryJsonContext.Default.String) + "}]}";
                    }
                    ask.Append(text);
                    ret.Add(new SubjectResponse { Content = text, ServedModel = "model-a-1", FinishReason = "stop", Usage = new TokenUsage { InputTokens = ask.Length / 4, OutputTokens = text.Length / 4 }, Exchange = x });
                }
            }
            return ret.ToArray();
        }

        private static TelemetryScope Detached()
        {
            TelemetryScope? ret = null;
            Thread t = new Thread(() => ret = TelemetryScope.Current);
            t.UnsafeStart();
            t.Join();
            return ret!;
        }

        private static double Median(List<double> values)
        {
            return values.OrderBy(v => v).ElementAt(values.Count / 2);
        }

        private static string Text(double value)
        {
            return value.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private static void Note(string line)
        {
            if (_Report != null) File.AppendAllText(_Report, line + "\n");
        }
    }
}
