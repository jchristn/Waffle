namespace Test.Shared.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using System.Text;
    using System.Text.Json;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Hosting;
    using Waffle.Judging;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Subjects.ToolLoop;
    using Waffle.Telemetry;

    /// <summary>
    /// What subjects, tools, folders, graders and reports hold arrives in the records.
    /// </summary>
    public static class TelemetryMappingTests
    {
        private const string _Suite = "Telemetry-Mapping";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Telemetry mapping", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "ExchangeComplete", "Changing any property of SubjectExchange changes the attempt record", ct => { ExchangeComplete(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "ExchangeValues", "Measurements arrive under their own names", ct => { ExchangeValues(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "Reasons", "A measurement that is absent has the right reason", ct => { Reasons(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "Headers", "Only listed response headers are kept", ct => { Headers(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "Failure", "A failed attempt keeps status, class and retry advice", ct => { Failure(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "Estimated", "Estimated tokens are marked, also in what is derived from them", EstimatedAsync),
                new TestCaseDescriptor(_Suite, "Request", "Sampling, tools, sizes and limits of a request", ct => { Request(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "Tools", "Tool calls from the loop and from harness logs", ct => { Tools(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "Case", "Cases have sizes and hashes that depend only on their texts", ct => { Case(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "Files", "Created, changed, deleted and binary files", ct => { Files(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "LineEndings", "Line endings and byte order marks", ct => { LineEndings(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "BigDiff", "A very large change is shown as replaced", ct => { BigDiff(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "Check", "Definition, expectation, observation and positions of a check", ct => { Check(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "Scoring", "Scoring records say what went into each score", ct => { Scoring(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "Run", "The run record has the environment, settings and result", ct => { Run(); return Task.CompletedTask; })
            });
        }

        private static AttemptTelemetry Map(SubjectExchange? x)
        {
            AttemptTelemetry a = new AttemptTelemetry();
            RequestMapper.Measured(a, x);
            return a;
        }

        private static void ExchangeComplete()
        {
            string whole = TelemetryJson.ToText(Map(TelemetryScript.Exchange("n")));
            PropertyInfo[] properties = typeof(SubjectExchange).GetProperties();
            CoreAssert.True(properties.Length >= 30, "only " + properties.Length + " properties were found");
            foreach (PropertyInfo p in properties)
            {
                SubjectExchange x = TelemetryScript.Exchange("n");
                object? now = p.GetValue(x);
                CoreAssert.True(now != null, "the script does not set " + p.Name);
                p.SetValue(x, Other(now!, p.Name));
                CoreAssert.True(!String.Equals(whole, TelemetryJson.ToText(Map(x)), StringComparison.Ordinal), "SubjectExchange." + p.Name + " does not reach the attempt record");
            }
        }

        private static object Other(object value, string name)
        {
            switch (value)
            {
                case bool b: return !b;
                case int i: return i + 1;
                case long l: return l + 1;
                case double d: return d + 1;
                case string s: return s + "x";
                case DateTime t: return t.AddSeconds(1);
                case Dictionary<string, string>: return new Dictionary<string, string> { { "server", "other" } };
                case List<StreamPart>: return new List<StreamPart>();
                default: throw new InvalidOperationException("The test cannot change " + name + " of type " + value.GetType() + ".");
            }
        }

        private static void ExchangeValues()
        {
            AttemptTelemetry a = Map(TelemetryScript.Exchange("n"));
            CoreAssert.True(a.DnsMs == 1 && a.ConnectMs == 2 && a.TlsMs == 3 && a.HeadersMs == 4 && a.FirstByteMs == 5 && a.FirstReasoningMs == 6 && a.FirstTextMs == 7 && a.FirstToolCallMs == 8 && a.FirstOutputMs == 9, "times to first events");
            CoreAssert.True(a.LastOutputMs == 109 && a.TotalMs == 110 && a.Chunks == 12 && a.GapMedianMs == 13 && a.GapP95Ms == 14 && a.GapMaxMs == 15, "output timing");
            CoreAssert.True(a.RequestBytes == 16 && a.ResponseBytes == 17 && a.HttpVersion == "2.0" && a.StatusCode == 200 && a.ProviderRequestId == "req-1" && a.EndpointHost == "endpoint.test:8000", "transfer");
            CoreAssert.True(a.ConnectionReused == false && a.StreamRequested == true && a.Streamed == true && a.StreamRefused == true && a.Parts!.Single().Characters == 4 && a.SentUtc!.Value.Year == 2026, "flags");
        }

        private static void Reasons()
        {
            Reason(Map(null), TelemetryMissingEnum.NotMeasuredBySubject, "totalMs", "statusCode", "connectionReused", "parts", "requestBody");
            SubjectExchange plain = new SubjectExchange { StatusCode = 200, ConnectionOpened = false, TotalMs = 5 };
            Reason(Map(plain), TelemetryMissingEnum.EndpointDidNotStream, "firstOutputMs", "gapMaxMs", "chunks", "parts");
            plain.Parts = new List<StreamPart>();
            CoreAssert.True(Map(plain).Parts == null, "an empty list of parts without a stream");
            Reason(Map(plain), TelemetryMissingEnum.ConnectionReused, "dnsMs", "connectMs", "tlsMs");
            Reason(Map(plain), TelemetryMissingEnum.NotReportedByProvider, "providerRequestId", "rateLimitHeaders");
            Reason(Map(plain), TelemetryMissingEnum.CaptureDisabled, "requestBody", "responseBody");
            Reason(Map(new SubjectExchange()), TelemetryMissingEnum.NotReportedByTransport, "connectionReused", "dnsMs", "tlsMs");
            Reason(Map(new SubjectExchange()), TelemetryMissingEnum.NoResponse, "statusCode", "headersMs", "firstByteMs", "firstOutputMs");
            Reason(Map(new SubjectExchange { StatusCode = 200, ConnectionOpened = true, ConnectMs = 1 }), TelemetryMissingEnum.NotApplicable, "dnsMs", "tlsMs");
            Reason(Map(new SubjectExchange { StatusCode = 200, Streamed = true, FirstTextMs = 1 }), TelemetryMissingEnum.NotInResponse, "firstReasoningMs", "firstToolCallMs");
        }

        private static void Reason(TelemetryRecord r, TelemetryMissingEnum reason, params string[] fields)
        {
            foreach (string f in fields)
            {
                TelemetryMissingEnum found = default;
                CoreAssert.True(r.Missing != null && r.Missing.TryGetValue(f, out found) && found == reason, f + ": expected " + reason + " but was " + (r.Missing != null && r.Missing.ContainsKey(f) ? found.ToString() : "none"));
            }
        }

        private static void Headers()
        {
            AttemptTelemetry a = Map(TelemetryScript.Exchange("n"));
            CoreAssert.True(a.ResponseHeaders!.Count == 1 && a.ResponseHeaders["server"] == "test", "headers: " + String.Join(",", a.ResponseHeaders.Keys));
            CoreAssert.True(a.RateLimitHeaders!.Count == 1 && a.RateLimitHeaders["x-ratelimit-remaining"] == "5", "rate limit headers");
        }

        private static void Failure()
        {
            AttemptTelemetry a = new AttemptTelemetry();
            RequestMapper.Failed(a, new SubjectException("gone", 503, true, TimeSpan.FromSeconds(2)) { Failure = SubjectFailureEnum.HttpStatus });
            CoreAssert.True(a.StatusCode == 503 && a.ErrorClass == SubjectFailureEnum.HttpStatus && a.Error == "gone" && a.Transient == true && a.RetryAfterMs == 2000 && a.RetryDecision == TelemetryRetryEnum.Exhausted, "transient failure");
            a = new AttemptTelemetry();
            RequestMapper.Failed(a, new SubjectException("bad", 400));
            CoreAssert.Equal(TelemetryRetryEnum.NotRetryable, a.RetryDecision, "decision");
            Reason(a, TelemetryMissingEnum.NoResponse, "outputTokens", "finishReason");
            a = new AttemptTelemetry();
            RequestMapper.Retried(a, TimeSpan.FromSeconds(-1));
            CoreAssert.Equal(0.0, a.RetryDelayMs, "negative delay");
            CoreAssert.Throws<ArgumentNullException>(() => RequestMapper.Failed(null!, new SubjectException("x")), "null record");
            CoreAssert.Throws<ArgumentNullException>(() => RequestMapper.Failed(a, null!), "null exception");
            CoreAssert.Throws<ArgumentNullException>(() => RequestMapper.Succeeded(a, null!), "null response");
            CoreAssert.Throws<ArgumentNullException>(() => RequestMapper.Measured(null!, null), "null record");
        }

        private static async Task EstimatedAsync(System.Threading.CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            await using (TelemetryRecorder recorder = new TelemetryRecorder("r", new TelemetryOptions { Pricing = new Waffle.PricingSettings { InputPerMillionTokens = 2 } }, sink))
            {
                using (TelemetryScope<RequestTelemetry> r = recorder.Run.Begin(new RequestTelemetry { Purpose = RequestPurposeEnum.Subject }))
                {
                    using (TelemetryScope<AttemptTelemetry> a = r.Begin(new AttemptTelemetry()))
                    {
                        SubjectResponse response = TelemetryScript.Response("x", "n");
                        response.Usage = null;
                        RequestMapper.Succeeded(a.Record, response);
                        RequestMapper.Estimated(a.Record, 1000, 50);
                        a.End();
                    }
                    r.End();
                }
                recorder.Run.End();
            }
            AttemptTelemetry attempt = TelemetryAssert.Final<AttemptTelemetry>(sink.Records()).Single();
            foreach (string f in new string[] { "inputTokens", "outputTokens", "totalTokens", "outputTokensPerSecond" }) CoreAssert.Equal(TelemetryOriginEnum.Estimated, attempt.OriginOf(f), f);
            CoreAssert.True(attempt.TotalTokens == 1050 && attempt.CostUsd == 0.002m, "total " + attempt.TotalTokens + ", cost " + attempt.CostUsd);
            CoreAssert.Equal(TelemetryOriginEnum.Measured, attempt.OriginOf("totalMs"), "usual source");
            RunTelemetry run = TelemetryAssert.Final<RunTelemetry>(sink.Records()).Single();
            CoreAssert.True(run.InputTokens == 1000 && run.OriginOf("inputTokens") == TelemetryOriginEnum.Estimated, "run totals");
            TelemetryAssert.Tree(sink.Records());
        }

        private static void Request()
        {
            SubjectRequest q = new SubjectRequest { System = "s", Sampling = new SamplingSettings { Temperature = 0.5, Seed = 7 }, Streaming = StreamingModeEnum.On, IdleTimeoutSeconds = 30 };
            q.Messages.Add(new ChatMessage { Content = "hello" });
            q.Tools.Add(new ToolDefinition { Name = "ab", Description = "cde", ParametersSchemaJson = "{}" });
            RequestTelemetry r = RequestMapper.From(q, TelemetryScript.Subject(), RequestPurposeEnum.Judge);
            CoreAssert.True(r.Temperature == 0.5 && r.SamplingSeed == 7 && r.StreamingMode == StreamingModeEnum.On && r.IdleTimeoutSeconds == 30 && r.Purpose == RequestPurposeEnum.Judge, "settings");
            CoreAssert.True(r.ToolDefinitions == 1 && r.ToolDefinitionBytes == 7 && r.Messages == 1 && r.EstimatedInputTokens > 0 && r.EndpointHost == "endpoint.test:8000" && r.Provider == "openai", "sizes");
            Reason(r, TelemetryMissingEnum.NotApplicable, "topP", "maxTokens", "attemptTimeoutSeconds");
            r = RequestMapper.From(new EpisodeRequest { Prompt = "go" }, new SubjectInfo { Harness = "codex", Model = "m" });
            CoreAssert.True(r.Provider == "codex" && r.EndpointHost == null, "harness");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => RequestMapper.From(q, TelemetryScript.Subject(), (RequestPurposeEnum)99), "unknown purpose");
            CoreAssert.Throws<ArgumentNullException>(() => RequestMapper.From((SubjectRequest)null!, TelemetryScript.Subject(), RequestPurposeEnum.Judge), "null request");
        }

        private static void Tools()
        {
            ToolCall call = new ToolCall { Id = "1", Name = "read", ArgumentsJson = "{\"é\":1}" };
            ToolCallTelemetry t = RequestMapper.From(call, new ToolExecutionResult { Result = "ok", ExitCode = 3, IsError = true }, 2, 1.5);
            CoreAssert.True(t.CallId == "1" && t.ArgumentsBytes == 8 && t.ResultBytes == 2 && t.ExitCode == 3 && t.Step == 2 && t.DurationMs == 1.5 && t.Valid == true && t.Status == TelemetryStatusEnum.Failed, "call");
            t = RequestMapper.From(call, new ToolExecutionResult { Result = "bad json", Malformed = true }, 0, 1);
            CoreAssert.True(t.Valid == false && t.Status == TelemetryStatusEnum.Failed, "malformed call");
            Reason(t, TelemetryMissingEnum.NotApplicable, "exitCode");
            t = RequestMapper.From(new ToolCallRecord { Name = "ls", ArgumentsJson = "{}", Result = "a", Step = 4 });
            CoreAssert.True(t.Status == TelemetryStatusEnum.Ok && t.Step == 4 && t.DurationMs == null, "harness call");
            Reason(t, TelemetryMissingEnum.NotReportedByHarness, "callId", "durationMs");
        }

        private static void Case()
        {
            CaseTelemetry a = CaseMapper.From(TelemetryScript.Case(1), null, 3, 2.5);
            CaseTelemetry b = CaseMapper.From(TelemetryScript.Case(2), "needs tools", 3, null);
            CoreAssert.True(a.PromptHash == b.PromptHash && a.PromptHash!.Length == 64 && a.PromptBytes == 17 && a.PromptTokens == 5, "prompt " + a.PromptBytes + " bytes, " + a.PromptTokens + " tokens");
            CoreAssert.True(a.Applicable == true && a.TrialsPlanned == 3 && a.Checks == 2 && a.Turns == 1 && a.Graders!.Single() == "rubric" && a.GeneratorMs == 2.5, "case");
            CoreAssert.True(b.Applicable == false && b.ApplicabilityReason == "needs tools" && b.TrialsPlanned == 0 && b.Status == TelemetryStatusEnum.Skipped, "case that does not apply");
            Waffle.Cases.CaseInstance moved = TelemetryScript.Case(1);
            moved.Sessions[0].System = "Be brief";
            moved.Sessions[0].Turns[0].User = ".Say yes.";
            CoreAssert.True(CaseMapper.From(moved, null, 1, null).PromptHash != a.PromptHash, "moving a character between texts keeps the hash");
        }

        private static void Files()
        {
            Dictionary<string, byte[]> before = new Dictionary<string, byte[]> { { "same", "x"u8.ToArray() }, { "gone", "a\nb\n"u8.ToArray() }, { "edit", "1\n2\n3\n4\n"u8.ToArray() }, { "bin", new byte[] { 0, 1 } } };
            Dictionary<string, byte[]> after = new Dictionary<string, byte[]> { { "same", "x"u8.ToArray() }, { "edit", "1\nzwei\n3\n4\n5"u8.ToArray() }, { "bin", new byte[] { 0, 2, 3 } }, { "made", Array.Empty<byte>() } };
            List<FileChangeTelemetry> all = FileChangeMapper.From(before, after);
            CoreAssert.Equal("bin,edit,gone,made", String.Join(",", all.Select(f => f.Path)), "paths");
            CoreAssert.True(all[0].Binary == true && all[0].Diff == null && all[0].BytesBefore == 2 && all[0].BytesAfter == 3, "binary file");
            FileChangeTelemetry edit = all[1];
            CoreAssert.True(edit.Operation == FileOperationEnum.Modified && edit.LinesBefore == 4 && edit.LinesAfter == 5 && edit.LinesAdded == 2 && edit.LinesRemoved == 1 && edit.HashBefore != edit.HashAfter, "changed file");
            CoreAssert.Equal("@@ -2,3 +2,4 @@\n-2\n+zwei\n 3\n 4\n+5\n", edit.Diff, "diff");
            CoreAssert.True(all[2].Operation == FileOperationEnum.Deleted && all[2].LinesRemoved == 2 && all[2].BytesAfter == null, "deleted file");
            CoreAssert.True(all[3].Operation == FileOperationEnum.Created && all[3].BytesAfter == 0 && all[3].LinesAfter == 0 && all[3].Diff == "", "empty new file");
            CoreAssert.Equal(0, FileChangeMapper.From(null, null).Count, "nothing");
            CoreAssert.Equal(1, FileChangeMapper.From(null, new Dictionary<string, byte[]> { { "a", new byte[] { 0xff, 0xfe } } }).Count(f => f.Binary == true), "invalid UTF-8");
        }

        private static void LineEndings()
        {
            Dictionary<string, LineEndingEnum> kinds = new Dictionary<string, LineEndingEnum> { { "a", LineEndingEnum.None }, { "a\nb", LineEndingEnum.Lf }, { "a\r\nb", LineEndingEnum.CrLf }, { "a\rb", LineEndingEnum.Cr }, { "a\r\nb\nc", LineEndingEnum.Mixed }, { "a\r\r\n", LineEndingEnum.Mixed } };
            foreach (KeyValuePair<string, LineEndingEnum> k in kinds)
                CoreAssert.Equal(k.Value, FileChangeMapper.FromText(null, new Dictionary<string, string> { { "f", k.Key } }).Single().LineEndingsAfter, JsonSerializer.Serialize(k.Key, TelemetryJsonContext.Default.String));
            FileChangeTelemetry f = FileChangeMapper.FromText(new Dictionary<string, string> { { "f", "a\r\n" } }, new Dictionary<string, string> { { "f", "\uFEFFa\n" } }).Single();
            CoreAssert.True(f.ByteOrderMarkBefore == false && f.ByteOrderMarkAfter == true && f.LineEndingsBefore == LineEndingEnum.CrLf && f.LinesAdded == 0 && f.LinesRemoved == 0, "only the encoding changed");
        }

        private static void BigDiff()
        {
            string a = String.Concat(Enumerable.Range(0, 3000).Select(i => "a" + i + "\n"));
            string b = String.Concat(Enumerable.Range(0, 3000).Select(i => "b" + i + "\n"));
            FileChangeTelemetry f = FileChangeMapper.FromText(new Dictionary<string, string> { { "f", a } }, new Dictionary<string, string> { { "f", b } }).Single();
            CoreAssert.True(f.LinesAdded == 3000 && f.LinesRemoved == 3000, "lines");
        }

        private static void Check()
        {
            GraderSpec g = TelemetryScript.Grader();
            CheckTelemetry c = CheckMapper.Begin(g.Checks[0], g);
            CheckMapper.Completed(c, new CheckResult { Id = "yes", Status = CheckStatusEnum.Passed, Evidence = "no" }, "no, no, yes");
            CoreAssert.True(c.Expected == "yes" && c.Grader == "rubric" && c.Required == true && c.Observed == "no, no, yes" && c.MatchedPositions!.Select(p => p.Start).SequenceEqual(new int[] { 0, 4 }), "passed check");
            using (JsonDocument d = JsonDocument.Parse(c.Definition!)) CoreAssert.Equal("yes", d.RootElement.GetProperty("id").GetString(), "definition");
            CheckMapper.Completed(c, new CheckResult { Id = "yes", Status = CheckStatusEnum.Failed, Evidence = "said no" }, "text");
            CoreAssert.True(c.Observed == "said no" && c.MatchedPositions == null, "failed check");
            JudgeVoteTelemetry v = CheckMapper.Vote(new ReportJudge { Model = "j", Provider = "p", Kappa = 0.7 }, new JudgeRequest { Criterion = "c", RubricVersion = "3" }, "prompt");
            CheckMapper.Decided(v, new JudgeVerdict { Passed = false, Evidence = "e", Raw = "short" }, "whole reply");
            CoreAssert.True(v.JudgeModel == "j" && v.JudgeKappa == 0.7 && v.Rubric == "c" && v.RubricVersion == "3" && v.Prompt == "prompt" && v.Passed == false && v.RawReply == "whole reply", "vote");
        }

        private static void Scoring()
        {
            List<ScoringTelemetry> all = ScoringMapper.From(TelemetryScript.Report());
            CoreAssert.Equal("overall,output,output.json", String.Join(",", all.Select(s => s.Target)), "records");
            foreach (ScoringTelemetry s in all)
            {
                CoreAssert.True(s.Weight == 1 && s.Score == 0.75 && Math.Abs(s.HalfWidth!.Value - 0.2) < 1e-9 && s.Cases == 1 && s.NotApplicable == 1 && s.IntervalMethod!.Contains("bootstrap", StringComparison.Ordinal), s.Target ?? "no target");
                CoreAssert.Equal("needs tools", s.ExcludedCases!["output.json.basic#1"], "why a case was left out");
                CoreAssert.True(s.Inputs!.ContainsKey("bootstrapResamples") && s.Inputs.ContainsKey("seed"), "inputs");
            }
            CoreAssert.True(all[1].Confidence != null && all[1].ConfidenceRules != null, "confidence");
            CoreAssert.Throws<ArgumentNullException>(() => ScoringMapper.From(null!), "null");
        }

        private static void Run()
        {
            RunTelemetry r = new RunTelemetry();
            RunMapper.Environment(r);
            CoreAssert.True(r.WaffleVersion!.Length > 0 && r.Runtime!.Length > 0 && r.Os!.Length > 0 && r.ProcessorCount > 0 && r.MemoryBytes > 100000000 && r.Container != null && r.TimeZoneOffsetMinutes >= -840 && r.TimeZoneOffsetMinutes <= 840, "environment");
            CoreAssert.True(r.Gpu != null || r.Missing!["gpu"] == TelemetryMissingEnum.NotAvailableOnPlatform, "gpu");
            EvaluationReport report = TelemetryScript.Report();
            report.ConfigurationHash = "hash";
            report.Complete = false;
            report.IncompleteReason = "stopped";
            report.Subject.Model = "m";
            RunMapper.Report(r, report);
            CoreAssert.True(r.ConfigurationHash == "hash" && r.Complete == false && r.IncompleteReason == "stopped" && r.Score == 0.75 && r.RequestedModel == "m", "result");
            Reason(r, TelemetryMissingEnum.NotApplicable, "judgeModel");
        }
    }
}
