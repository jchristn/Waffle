namespace Test.Shared.Runs
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Reflection;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Grading;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Exceptions;
    using Waffle.Journaling;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// Sentences of reports and plans carry a code with values.
    /// </summary>
    public static class ReportMessageTests
    {
        private const string _Suite = "ReportMessages";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Codes of report sentences", new List<TestCaseDescriptor>
            {
                Case("Incomplete", "Every reason to stop has its code and numbers", IncompleteAsync),
                Case("Strengths", "Strengths and weaknesses name id, counts, confidence and the knee", StrengthsAsync),
                Case("Warnings", "Warnings of a run and its plan have codes, each sentence once", WarningsAsync),
                Case("Replay", "A replay keeps codes of the old report and adds its own", ReplayAsync),
                Case("Json", "Codes survive a round trip, older reports have none, and secrets are removed from values", JsonAsync),
                Case("Codes", "Codes are unique, and types reject or replace null", CodesAsync),
                Case("Progress", "Progress counts active trials, requests and retries, also over a resume", ProgressAsync)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body)
        {
            return new TestCaseDescriptor(_Suite, id, name, body);
        }

        private static ReportMessage Of(EvaluationReport report, string code)
        {
            ReportMessage? ret = report.Messages?.SingleOrDefault(m => m.Code == code);
            CoreAssert.True(ret != null, code + " is missing from: " + String.Join(",", (report.Messages ?? new List<ReportMessage>()).Select(m => m.Code)));
            CoreAssert.True(report.Warnings.Concat(report.Strengths).Concat(report.Weaknesses).Append(report.IncompleteReason).Contains(ret!.Text), "the report holds the sentence: " + ret.Text);
            return ret;
        }

        private static void Values(ReportMessage message, string expected)
        {
            CoreAssert.Equal(expected, String.Join(";", message.Parameters.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value)), message.Code);
        }

        private static RecordingSubject Failing(string text)
        {
            return new RecordingSubject((q, t) => throw new SubjectException(text, 400, false));
        }

        private static async Task IncompleteAsync(CancellationToken token)
        {
            EvaluationRequest q = RunFixture.Request(new RecordingSubject());
            q.MaxRequests = 3;
            Values(Of(await RunFixture.RunAsync(q, token).ConfigureAwait(false), "budgetReached"), "maxRequests=3;requests=3");

            q = RunFixture.Request(new RecordingSubject());
            q.Profile = RunFixture.Profile("\"behavior\":{\"limits\":{\"maxTokens\":1060}}");
            q.Concurrency = 1;
            Values(Of(await RunFixture.RunAsync(q, token).ConfigureAwait(false), "budgetReached"), "maxTokens=1060;nextTokens=1036;scope=behavior;tokens=36");

            q = RunFixture.Request(new RecordingSubject());
            q.Profile = RunFixture.Profile("", "\"limits\":{\"maxCostUsd\":0.00002},");
            q.Pricing.InputPerMillionTokens = 1;
            q.Concurrency = 1;
            Values(Of(await RunFixture.RunAsync(q, token).ConfigureAwait(false), "budgetReached"), "costUsd=0.00001;maxCostUsd=0.00002;nextCostUsd=0.000012;scope=run");

            q = RunFixture.Request(Failing("no such model"));
            q.StopAfterIdenticalErrors = 2;
            q.Concurrency = 1;
            Values(Of(await RunFixture.RunAsync(q, token).ConfigureAwait(false), "sameError"), "error=no such model;trials=2");

            q = RunFixture.Request(new RecordingSubject((r, t) => RecordingSubject.TemplateOf(r) == "code.a" ? throw new SubjectException("broken", 400, false) : Task.FromResult(RecordingSubject.Red())));
            q.StopAfterIdenticalErrors = 0;
            Values(Of(await RunFixture.RunAsync(q, token).ConfigureAwait(false), "errorRate"), "allowedPercent=5.0;errors=2;percent=33.3;trials=6");

            foreach (string code in new string[] { "runTimeLimit", "stepTimeLimit" })
            {
                q = RunFixture.Request(new RecordingSubject(async (r, t) =>
                {
                    await Task.Delay(450, t).ConfigureAwait(false);
                    return RecordingSubject.Red();
                }));
                q.Concurrency = 1;
                if (code == "runTimeLimit") q.RunTimeoutSeconds = 1;
                else q.StepTimeoutSeconds = 1;
                EvaluationReport late = await RunFixture.RunAsync(q, token).ConfigureAwait(false);
                Values(Of(late, code), "left=" + late.Cases.SelectMany(c => c.Trials).Count(t => t.Status == TrialStatusEnum.NotRun) + ";seconds=1");
            }

            using (CancellationTokenSource source = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                q = RunFixture.Request(new RecordingSubject((r, t) =>
                {
                    source.Cancel();
                    return Task.FromResult(RecordingSubject.Red());
                }));
                q.Concurrency = 1;
                Values(Of(await RunFixture.RunAsync(q, source.Token).ConfigureAwait(false), "canceled"), "");
            }
        }

        private static Task StrengthsAsync(CancellationToken token)
        {
            List<CaseResult> cases = GReports.Many("output", "output.json", "standard", Enumerable.Repeat(1.0, 30).ToArray());
            cases.AddRange(GReports.Many("reasoning", "reasoning.grid", "standard", Enumerable.Repeat(0.25, 30).ToArray()));
            EvaluationReport report = GReports.Report(cases, "m");
            CoreAssert.Equal(report.Strengths.Count + report.Weaknesses.Count, report.Messages!.Count, "every sentence has a code");
            ReportMessage strong = report.Messages.Single(m => m.Code == "strong" && m.Parameters["id"] == "output.json");
            Values(strong, "cases=30;compliant=30;confidence=high;id=output.json");
            CoreAssert.True(report.Strengths.Contains(strong.Text), "strength: " + strong.Text);
            ReportMessage weak = report.Messages.Single(m => m.Code == "weak" && m.Parameters["id"] == "reasoning.grid");
            Values(weak, "cases=30;compliant=0;confidence=medium;id=reasoning.grid;score=0.25");
            CoreAssert.True(report.Weaknesses.Contains(weak.Text), "weakness: " + weak.Text);
            return Task.CompletedTask;
        }

        private static async Task WarningsAsync(CancellationToken token)
        {
            EvaluationRequest q = RunFixture.Request(new RecordingSubject((r, t) => Task.FromResult(new SubjectResponse { Content = "red" })));
            q.Variants = null;
            q.Targets.MinPerDimension = 500;
            EvaluationPlan plan = await SuiteValidationTests.Evaluator().PlanAsync(q, token).ConfigureAwait(false);
            List<ReportMessage> few = plan.Messages!.Where(m => m.Code == "dimensionShort").ToList();
            CoreAssert.True(few.Count == 2 && few.All(m => m.Parameters["target"] == "500" && plan.Warnings.Contains(m.Text) && m.Text.Contains(" has " + m.Parameters["cases"] + " distinct", StringComparison.Ordinal)), "plan: " + String.Join(" / ", plan.Warnings));
            EvaluationReport report = await RunFixture.RunAsync(q, token).ConfigureAwait(false);
            CoreAssert.Equal(2, report.Messages!.Count(m => m.Code == "dimensionShort"), "the run warns like its plan");
            Values(Of(report, "tokensEstimated"), "");
            CoreAssert.Equal(report.Messages!.Count, report.Messages!.Select(m => m.Text).Distinct().Count(), "each sentence once");

            q = RunFixture.Request(new RecordingSubject());
            q.Profile = RunFixture.Profile("\"behavior\":{\"enabled\":false}");
            CoreAssert.True((await SuiteValidationTests.Evaluator().PlanAsync(q, token).ConfigureAwait(false)).Messages!.Any(m => m.Code == "nothingEnabled"), "a profile that turns everything off");

            q = RunFixture.Request(new RecordingSubject());
            q.Journal = new MemoryJournal(3);
            Values(Of(await RunFixture.RunAsync(q, token).ConfigureAwait(false), "journalFailed"), "error=disk full");
            CoreAssert.Equal(null, (await RunFixture.RunAsync(RunFixture.Request(new RecordingSubject(), ""), token).ConfigureAwait(false)).Messages?.FirstOrDefault(m => m.Code == "journalFailed"), "no code without its sentence");
        }

        private static async Task ReplayAsync(CancellationToken token)
        {
            EvaluationRequest q = RunFixture.Request(new RecordingSubject((r, t) => Task.FromResult(new SubjectResponse { Content = "red" })));
            q.Transcripts = TranscriptRetentionEnum.All;
            EvaluationReport report = await RunFixture.RunAsync(q, token).ConfigureAwait(false);
            EvaluationReport replay = await SuiteValidationTests.Evaluator().ReplayAsync(report, null, token).ConfigureAwait(false);
            Values(Of(replay, "replayed"), "runId=" + report.RunId);
            Of(replay, "tokensEstimated");
            List<string> missing = replay.Messages!.Where(m => m.Code == "suiteMissing").Select(m => m.Parameters["suite"]).OrderBy(s => s, StringComparer.Ordinal).ToList();
            CoreAssert.Equal("fixture-code,fixture-writing", String.Join(",", missing), "suites that only the run had");
        }

        private static async Task JsonAsync(CancellationToken token)
        {
            const string secret = "sk-message-secret";
            EvaluationRequest q = RunFixture.Request(Failing("refused " + secret));
            q.StopAfterIdenticalErrors = 2;
            q.SecretValues = new List<string> { secret };
            EvaluationReport report = await RunFixture.RunAsync(q, token).ConfigureAwait(false);
            string json = JsonReportWriter.Serialize(report);
            CoreAssert.True(!json.Contains(secret, StringComparison.Ordinal), "the secret is gone");
            CoreAssert.Equal("refused ***", Of(report, "sameError").Parameters["error"], "value without the secret, and its sentence still matches");
            EvaluationReport back = JsonReportWriter.Deserialize(json);
            CoreAssert.Equal(json, JsonReportWriter.Serialize(back), "round trip");
            JsonObject older = JsonNode.Parse(json)!.AsObject();
            CoreAssert.True(older.Remove("messages"), "the property is written");
            CoreAssert.Equal(null, JsonReportWriter.Deserialize(older.ToJsonString()).Messages, "a report without the property");
        }

        private static Task CodesAsync(CancellationToken token)
        {
            List<string> constants = typeof(ReportMessageCodes).GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()!).OrderBy(c => c, StringComparer.Ordinal).ToList();
            CoreAssert.Equal(String.Join(",", constants), String.Join(",", ReportMessageCodes.All.OrderBy(c => c, StringComparer.Ordinal)), "All lists every constant");
            CoreAssert.Equal(constants.Count, constants.Distinct().Count(), "unique codes");
            string text = File.ReadAllText(Path.Combine(RepoPaths.FindRoot()!, "docs", "REPORT_FORMAT.md"));
            string section = text.Substring(text.IndexOf("## Codes of sentences", StringComparison.Ordinal));
            section = section.Substring(0, section.IndexOf("\n## ", StringComparison.Ordinal));
            CoreAssert.Equal(String.Join(",", constants), String.Join(",", Regex.Matches(section, "^\\| `(\\w+)`", RegexOptions.Multiline).Select(x => x.Groups[1].Value).OrderBy(c => c, StringComparer.Ordinal)), "codes in docs/REPORT_FORMAT.md");
            ReportMessage m = new ReportMessage { Text = null!, Code = null!, Parameters = null! };
            CoreAssert.True(m.Text == "" && m.Code == "" && m.Parameters.Count == 0, "null is stored as empty");
            foreach (string? bad in new string?[] { null, "", " " })
            {
                CoreAssert.Throws<ArgumentException>(() => new ReportMessage(bad!, "text"), "code");
                CoreAssert.Throws<ArgumentException>(() => new ReportMessage("code", bad!), "text");
            }
            CoreAssert.Throws<ArgumentException>(() => new EvaluationReport().Messages = new List<ReportMessage> { null! }, "a null item in a report");
            CoreAssert.Throws<ArgumentException>(() => new EvaluationPlan().Messages = new List<ReportMessage> { null! }, "a null item in a plan");
            EvaluationProgress p = new EvaluationProgress { ActiveTrials = -1, Requests = -1, Retries = -1 };
            CoreAssert.True(p.ActiveTrials == 0 && p.Requests == 0 && p.Retries == 0, "counts are clamped");
            return Task.CompletedTask;
        }

        private static async Task ProgressAsync(CancellationToken token)
        {
            // Each prompt fails once, so each trial needs two requests.
            HashSet<string> failed = new HashSet<string>(StringComparer.Ordinal);
            RecordingSubject flaky = new RecordingSubject(async (r, t) =>
            {
                lock (failed) if (failed.Add(r.Messages[^1].Content)) throw new SubjectException("busy", 503, true);
                await Task.Delay(20, t).ConfigureAwait(false);
                return RecordingSubject.Red();
            });
            MemoryJournal journal = new MemoryJournal();
            using CancellationTokenSource source = CancellationTokenSource.CreateLinkedTokenSource(token);
            List<EvaluationProgress> seen = new List<EvaluationProgress>();
            SyncProgress progress = new SyncProgress(p =>
            {
                lock (seen) seen.Add(p);
                if (p.CompletedTrials == 2) source.Cancel();
            });
            EvaluationRequest q = RunFixture.Request(flaky);
            q.Concurrency = 2;
            q.Journal = journal;
            await SuiteValidationTests.Evaluator().RunAsync(q, progress, source.Token).ConfigureAwait(false);
            CoreAssert.True(seen.Any(p => p.ActiveTrials == 1) && seen.All(p => p.ActiveTrials <= 2) && seen[^1].ActiveTrials == 0, "active trials: " + String.Join(",", seen.Select(p => p.ActiveTrials)));
            CoreAssert.True(seen[^1].Retries >= 2 && seen[^1].Requests >= 4, "requests and retries: " + seen[^1].Requests + ", " + seen[^1].Retries);
            int before = seen[^1].CompletedTrials;

            List<EvaluationProgress> again = new List<EvaluationProgress>();
            q = RunFixture.Request(flaky);
            await SuiteValidationTests.Evaluator().ResumeAsync(q, journal, new SyncProgress(p => { lock (again) again.Add(p); }), token).ConfigureAwait(false);
            CoreAssert.True(again[0].TotalTrials == 6 && again[0].CompletedTrials == before, "a resumed run starts with what it had: " + again[0].CompletedTrials + " of " + again[0].TotalTrials);
            CoreAssert.True(again.All(p => p.CompletedTrials >= before), "and never counts back");
            CoreAssert.True(again[^1].CompletedTrials == 6 && again[^1].Retries >= 2 && again[^1].Requests >= 6 + again[^1].Retries, "both attempts together: " + again[^1].Requests + " requests, " + again[^1].Retries + " retries");
        }
    }
}
