namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.IO.Compression;
    using System.Linq;
    using System.Text;
    using System.Globalization;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Test.Shared.Core;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle.Comparison;
    using Waffle.Reporting;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Jobs;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Settings;
    using Waffle.Server.Core.Transfer;
    using Comparison = Waffle.Server.Core.Models.Comparison;

    /// <summary>
    /// Imports, results, content, comparisons, trends, exports, jobs and retention over HTTP.
    /// </summary>
    public static class ResultApiTests
    {
        /// <summary>
        /// The suite for one database.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ApiSuite suite = new ApiSuite("ServerResultApi", "Result routes", kind);
            suite.Settings["WAFFLE_REST_MAX_UPLOAD_BYTES"] = "10000000";
            suite.Add("Import", "An imported report gives every result it holds", ImportAsync);
            suite.Add("Votes", "Votes of an imported report are kept, and an older report gives its one verdict", VotesAsync);
            suite.Add("Rest", "An import keeps usage by purpose, settings, changed lines and mutants", RestAsync);
            suite.Add("Again", "The same report is stored once, plain, packed or many times at once", AgainAsync);
            suite.Add("Wrong", "Files that are not reports are refused at once", WrongAsync);
            suite.Add("Trace", "Conversations of an imported report can be browsed as turns, tool calls and a timeline", TraceAsync);
            suite.Add("Content", "Captured content is read in parts, and by viewers only when the tenant allows it", ContentAsync);
            suite.Add("Comparisons", "Runs are compared, with regressions found and wrong pairs refused", ComparisonsAsync);
            suite.Add("Baselines", "Baselines point to runs with results", BaselinesAsync);
            suite.Add("Trends", "Scores, latency and usage are summed up and filtered", TrendsAsync);
            suite.Add("Exports", "Exports give the report back, as JSON, Markdown or zip", ExportsAsync);
            suite.Add("Changed", "A comparison lists the cases that changed, and anybody who may read it can download it", ChangedAsync);
            suite.Add("Leaderboard", "The leaderboard comes in pages, with GET and POST, and only with models of the tenant", LeaderboardAsync);
            suite.Add("Selections", "Scores say what they cover, so runs with different selections can be told apart", SelectionsAsync);
            suite.Add("DeleteRun", "The run of a baseline is not deleted, and comparisons go with their run", DeleteRunAsync);
            suite.Add("Jobs", "Jobs that ended cannot be cancelled or repeated unless they failed", JobsAsync);
            suite.Add("Retention", "Retention removes old content, keeps results and spares pinned runs", RetentionAsync);
            suite.Add("Journals", "Retention deletes journals of runs that did not complete, and of paused runs only when asked", JournalsAsync);
            return suite.Build();
        }

        private static async Task<string> RunAsync(ServerHost host, string kind, CancellationToken ct)
        {
            byte[] report = await (kind == "good" ? TestReports.GoodAsync() : kind == "worse" ? TestReports.WorseAsync() : TestReports.OtherAsync()).ConfigureAwait(false);
            return (await SampleWorld.ImportAsync(host.Admin, report, kind, ct).ConfigureAwait(false)).RunId!;
        }

        private static async Task<EnumerationResult<T>> ListAsync<T>(ApiClient client, string path, CancellationToken ct) where T : class
        {
            return (await client.GetAsync("/api/v1/" + path + (path.Contains('?', StringComparison.Ordinal) ? "&" : "?") + "maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<T>>();
        }

        private static async Task ImportAsync(ServerHost host, CancellationToken ct)
        {
            EvaluationReport report = TestReports.Parse(await TestReports.GoodAsync().ConfigureAwait(false));
            string id = await RunAsync(host, "good", ct).ConfigureAwait(false);
            Run run = (await host.Viewer.GetAsync("/api/v1/runs/" + id, ct).ConfigureAwait(false)).Expect(200).As<Run>();
            CoreAssert.True(run.Name == "good" && run.Source == RunSourceEnum.Import && run.State == RunStateEnum.Completed && run.Complete, "run");
            CoreAssert.True(run.OverallScore == report.Overall.Score && run.Seed == report.Settings.Seed && run.ConfigurationHash == report.ConfigurationHash && run.Requests == report.Usage.Requests, "values of the run");
            CoreAssert.True(Math.Abs((run.StartedUtc!.Value - report.StartedUtc).TotalMilliseconds) < 1, "start");
            List<RunDimension> dimensions = (await ListAsync<RunDimension>(host.Viewer, "runs/" + id + "/dimensions", ct).ConfigureAwait(false)).Objects;
            CoreAssert.Equal(String.Join(",", report.Dimensions.Select(d => d.Id + "=" + d.Score)), String.Join(",", dimensions.Select(d => d.Dimension + "=" + d.Score)), "dimensions");
            CoreAssert.Equal((long)report.Dimensions.Sum(d => d.SubDimensions.Count), (await ListAsync<RunSubDimension>(host.Viewer, "runs/" + id + "/subdimensions", ct).ConfigureAwait(false)).TotalRecords, "sub-dimensions");
            List<RunCase> cases = (await ListAsync<RunCase>(host.Viewer, "runs/" + id + "/cases", ct).ConfigureAwait(false)).Objects;
            CoreAssert.Equal(String.Join(",", report.Cases.Select(c => c.CaseId + "=" + c.Score)), String.Join(",", cases.Select(c => c.CaseKey + "=" + c.Score)), "cases in the order of the report");
            List<Trial> trials = (await ListAsync<Trial>(host.Viewer, "runs/" + id + "/trials", ct).ConfigureAwait(false)).Objects;
            CoreAssert.Equal(report.Cases.Sum(c => c.Trials.Count), trials.Count, "trials");
            CoreAssert.True(trials.All(t => t.TotalMs == null && t.ModelMs == null && t.RequestWaitMs == null && t.OtherMs == null && t.Missing["totalMs"] == "notRecorded" && t.Missing["modelMs"] == "notRecorded" && t.Missing["generatingMs"] == "notRecorded"), "a report does not say where the time went");
            CoreAssert.Equal((long)report.Cases.Sum(c => c.Trials.Sum(t => t.Checks.Count)), (await ListAsync<Check>(host.Viewer, "runs/" + id + "/checks", ct).ConfigureAwait(false)).TotalRecords, "checks");
            CoreAssert.True(cases.All(c => trials.Count(t => t.CaseId == c.Id) == c.TrialCount), "trials point to their case");

            string template = cases[0].Template;
            CoreAssert.Equal((long)cases.Count(c => c.Template == template), (await ListAsync<RunCase>(host.Viewer, "runs/" + id + "/cases?template=" + template, ct).ConfigureAwait(false)).TotalRecords, "filter by template");
            CoreAssert.Equal((long)cases.Count(c => c.Score >= 0.99), (await ListAsync<RunCase>(host.Viewer, "runs/" + id + "/cases?minScore=0.99", ct).ConfigureAwait(false)).TotalRecords, "filter by score");
            List<RunCase> sorted = (await ListAsync<RunCase>(host.Viewer, "runs/" + id + "/cases?ordering=scoreAscending", ct).ConfigureAwait(false)).Objects;
            CoreAssert.True(sorted.Zip(sorted.Skip(1)).All(p => (p.First.Score ?? -1) <= (p.Second.Score ?? 2)), "sorted by score");
            RunUsage usage = (await host.Viewer.GetAsync("/api/v1/runs/" + id + "/usage", ct).ConfigureAwait(false)).Expect(200).As<RunUsage>();
            CoreAssert.True(usage.InputTokens == report.Usage.InputTokens && usage.ByDimension.Count == report.Dimensions.Count, "usage: " + usage.InputTokens + " " + report.Usage.InputTokens + " " + usage.ByDimension.Count);
            CoreAssert.Equal(await TestReports.GoodAsync().ConfigureAwait(false) is byte[] bytes ? Encoding.UTF8.GetString(bytes) : "", (await host.Admin.GetAsync("/api/v1/runs/" + id + "/report", ct).ConfigureAwait(false)).Expect(200).Text, "the report comes back unchanged");
        }

        private static async Task<string> ImportAsync(ServerHost host, JsonNode report, string name, CancellationToken ct)
        {
            report["runId"] = "wfr_" + Guid.NewGuid().ToString("N");
            return (await SampleWorld.ImportAsync(host.Admin, Encoding.UTF8.GetBytes(report.ToJsonString()), name, ct).ConfigureAwait(false)).RunId!;
        }

        private static async Task<List<T>> ListAsync<T>(ApiClient client, string run, string list, CancellationToken ct) where T : class
        {
            return (await client.GetAsync("/api/v1/runs/" + run + "/" + list + "?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<T>>().Objects;
        }

        private static async Task VotesAsync(ServerHost host, CancellationToken ct)
        {
            JsonNode report = JsonNode.Parse(await TestReports.SmallAsync().ConfigureAwait(false))!;
            JsonArray checks = report["cases"]!.AsArray().First(c => c!["trials"]!.AsArray().Count > 0 && c["trials"]![0]!["checks"]!.AsArray().Count > 0)!["trials"]![0]!["checks"]!.AsArray();
            JsonNode check = checks[0]!;
            check["judged"] = true;
            check["status"] = "Failed";
            check["evidence"] = "it rambles";
            JsonObject bare = report["cases"]!.AsArray().SelectMany(c => c!["trials"]!.AsArray()).SelectMany(t => t!["checks"]!.AsArray()).Last(c => !ReferenceEquals(c, check))!.AsObject();
            foreach (string name in new string[] { "evidence", "expected", "observed" }) bare.Remove(name);
            report["judge"] = new JsonObject { ["model"] = "judge-1" };
            report["schemaVersion"] = "1.0";
            string old = await ImportAsync(host, report, "one verdict", ct).ConfigureAwait(false);
            JudgeVote only = (await ListAsync<JudgeVote>(host.Admin, old, "judge-votes", ct).ConfigureAwait(false)).Single();
            Check judged = (await ListAsync<Check>(host.Admin, old, "checks", ct).ConfigureAwait(false)).Single(c => c.Judged);
            CoreAssert.True(only.VoteNumber == 1 && only.Passed == false && only.Evidence == "it rambles" && only.JudgeModel == "judge-1" && only.CheckId == judged.Id && only.TrialId == judged.TrialId && only.Agreement == null, "one verdict: " + ServerJson.Serialize(only));

            report["schemaVersion"] = "1.1";
            check["votes"] = new JsonArray(new JsonObject { ["passed"] = false, ["evidence"] = "a" }, new JsonObject { ["passed"] = true, ["evidence"] = "b" }, new JsonObject { ["error"] = "no verdict" });
            check["voteAgreement"] = 0.5;
            string three = await ImportAsync(host, report, "three votes", ct).ConfigureAwait(false);
            List<JudgeVote> votes = (await ListAsync<JudgeVote>(host.Admin, three, "judge-votes", ct).ConfigureAwait(false)).OrderBy(v => v.VoteNumber).ToList();
            CoreAssert.Equal("1:False:a:0.5;2:True:b:0.5;3::no verdict:0.5", String.Join(";", votes.Select(v => v.VoteNumber + ":" + v.Passed + ":" + v.Evidence + ":" + v.Agreement?.ToString(CultureInfo.InvariantCulture))), "votes");
            CoreAssert.True(votes.Select(v => v.Id).Distinct().Count() == 3, "ids");

            check["status"] = "NotGraded";
            check.AsObject().Remove("votes");
            CoreAssert.Equal(0, (await ListAsync<JudgeVote>(host.Admin, await ImportAsync(host, report, "no verdict", ct).ConfigureAwait(false), "judge-votes", ct).ConfigureAwait(false)).Count, "a check nobody judged has no vote");

            // Only what is really hidden is marked.
            List<JudgeVote> hidden = await ListAsync<JudgeVote>(host.Viewer, three, "judge-votes", ct).ConfigureAwait(false);
            CoreAssert.True(hidden.Count == 3 && hidden.All(v => v.ContentWithheld && v.Evidence == null) && votes.All(v => !v.ContentWithheld), "evidence is hidden");
            List<Check> before = await ListAsync<Check>(host.Admin, three, "checks", ct).ConfigureAwait(false);
            List<Check> after = await ListAsync<Check>(host.Viewer, three, "checks", ct).ConfigureAwait(false);
            foreach (Check item in after)
            {
                Check whole = before.Single(c => c.Id == item.Id);
                CoreAssert.Equal(!String.IsNullOrEmpty(whole.Evidence) || !String.IsNullOrEmpty(whole.Expected) || !String.IsNullOrEmpty(whole.Observed), item.ContentWithheld, "mark of check " + item.CheckKey);
            }
            CoreAssert.True(after.Any(c => c.ContentWithheld) && after.Any(c => !c.ContentWithheld), "the report has checks with and without content");
            CoreAssert.True((await ListAsync<Trial>(host.Viewer, three, "trials", ct).ConfigureAwait(false)).All(t => !t.ContentWithheld), "trials without an error hide nothing");
        }

        private static async Task RestAsync(ServerHost host, CancellationToken ct)
        {
            JsonNode report = JsonNode.Parse(await TestReports.GoodAsync().ConfigureAwait(false))!;
            report["schemaVersion"] = "1.1";
            report["usage"]!["judgeRequests"] = 3;
            report["packs"] = JsonNode.Parse("{\"complete\":true,\"packs\":[{\"id\":\"p\",\"name\":\"Pack\",\"contentHash\":\"sha256:1\",\"tasks\":[{\"id\":\"t\",\"trials\":[{\"task\":\"t\",\"trial\":1,\"outcome\":\"failed\",\"reason\":\"a mutant lives\",\"mutants\":[{\"id\":\"m1\",\"applied\":true,\"killed\":true,\"reason\":\"\"},{\"id\":\"m2\",\"applied\":true,\"killed\":false,\"reason\":\"the tests still pass\"}]}]}]}]}");
            string run = await ImportAsync(host, report, "rest", ct).ConfigureAwait(false);
            TaskResult task = (await ListAsync<TaskResult>(host.Admin, run, "tasks", ct).ConfigureAwait(false)).Single();
            CoreAssert.True(task.PackName == "Pack" && task.Outcome == "failed" && task.Reason == "a mutant lives", "task: " + ServerJson.Serialize(task));
            CoreAssert.Equal("m1:True:True:;m2:True:False:the tests still pass", String.Join(";", task.Mutants.Select(m => m.Id + ":" + m.Applied + ":" + m.Killed + ":" + m.Reason)), "mutants");
            RunUsage usage = (await host.Viewer.GetAsync("/api/v1/runs/" + run + "/usage", ct).ConfigureAwait(false)).Expect(200).As<RunUsage>();
            CoreAssert.Equal("judge:3:0;subject:" + usage.Requests + ":" + usage.InputTokens, String.Join(";", usage.ByPurpose.Select(g => g.Key + ":" + g.Requests + ":" + g.InputTokens)), "usage by purpose from the totals");
            List<RunSetting> settings = await ListAsync<RunSetting>(host.Viewer, run, "settings", ct).ConfigureAwait(false);
            RunSetting trials = settings.Single(s => s.Name == "trials");
            CoreAssert.True(settings.All(s => s.Origin == "report" && s.OriginName == null) && trials.Group.Length > 0 && trials.AffectsResults == true && settings.Single(s => s.Name == "maxTokens").Unit == "tokens", "settings: " + ServerJson.Serialize(trials));
            List<FileChange> files = await ListAsync<FileChange>(host.Admin, run, "file-changes", ct).ConfigureAwait(false);
            FileChange file = files.First(f => f.Operation == "modified" || f.Operation == "created");
            string diff = (await host.Admin.GetAsync("/api/v1/payloads/" + file.DiffPayloadId + "/content", ct).ConfigureAwait(false)).Expect(200).Text;
            CoreAssert.True(diff.StartsWith("@@ -", StringComparison.Ordinal) && diff.Split('\n').Count(l => l.StartsWith('+')) == file.LinesAdded && diff.Split('\n').Count(l => l.StartsWith('-')) == file.LinesRemoved, "diff " + file.LinesAdded + " " + file.LinesRemoved + ": " + diff);
            (await host.Viewer.GetAsync("/api/v1/payloads/" + file.DiffPayloadId + "/content", ct).ConfigureAwait(false)).Fails(403, "contentForbidden");
        }

        private static async Task AgainAsync(ServerHost host, CancellationToken ct)
        {
            string first = await RunAsync(host, "good", ct).ConfigureAwait(false);
            byte[] report = await TestReports.GoodAsync().ConfigureAwait(false);
            using MemoryStream packed = new MemoryStream();
            using (GZipStream zip = new GZipStream(packed, CompressionLevel.Fastest, true)) zip.Write(report);
            CoreAssert.Equal(first, (await SampleWorld.ImportAsync(host.Admin, packed.ToArray(), "packed", ct).ConfigureAwait(false)).RunId, "a packed copy");
            string other = (await SampleWorld.ImportAsync(host.OtherAdmin, report, "theirs", ct).ConfigureAwait(false)).RunId!;
            CoreAssert.True(other != first, "another tenant has its own run");
            byte[] calibration = await TestReports.OtherAsync().ConfigureAwait(false);
            Job[] jobs = await Task.WhenAll(Enumerable.Range(0, 5).Select(i => SampleWorld.ImportAsync(host.OtherAdmin, calibration, "n" + i, ct))).ConfigureAwait(false);
            CoreAssert.Equal(1, jobs.Select(j => j.RunId).Distinct().Count(), "runs of five uploads at once");
            CoreAssert.Equal(2L, (await ListAsync<Run>(host.OtherAdmin, "runs", ct).ConfigureAwait(false)).TotalRecords, "runs of the other tenant");
            (await host.OtherAdmin.DeleteAsync("/api/v1/runs/" + other, ct).ConfigureAwait(false)).Expect(204);
            (await host.Admin.GetAsync("/api/v1/runs/" + first + "/report", ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.True((await SampleWorld.ImportAsync(host.OtherAdmin, report, "theirs again", ct).ConfigureAwait(false)).RunId != other, "a deleted run can be imported again");
        }

        private static async Task WrongAsync(ServerHost host, CancellationToken ct)
        {
            byte[] report = await TestReports.GoodAsync().ConfigureAwait(false);
            foreach (byte[] bad in new byte[][] { Array.Empty<byte>(), Encoding.UTF8.GetBytes("{}"), Encoding.UTF8.GetBytes("[]"), Encoding.UTF8.GetBytes("text"), report.Take(report.Length / 2).ToArray(), new byte[] { 0xff, 0xfe, 0x00 }, new byte[] { 0x1f, 0x8b, 1, 2, 3 } })
            {
                (await host.Admin.PostAsync("/api/v1/imports", bad, ct).ConfigureAwait(false)).Fails(400, "reportInvalid");
            }
            (await host.Admin.PostAsync("/api/v1/imports?name=" + new string('n', 300), report, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "name");
            using MemoryStream bomb = new MemoryStream();
            using (GZipStream zip = new GZipStream(bomb, CompressionLevel.Optimal, true)) for (int i = 0; i < 50; i++) zip.Write(new byte[1000000]);
            (await host.Admin.PostAsync("/api/v1/imports", bomb.ToArray(), ct).ConfigureAwait(false)).Fails(413, "tooLarge");
            (await host.Admin.PostAsync("/api/v1/imports", new byte[10000001], ct).ConfigureAwait(false)).Fails(413, "tooLarge");
        }

        private static async Task TraceAsync(ServerHost host, CancellationToken ct)
        {
            EvaluationReport report = TestReports.Parse(await TestReports.GoodAsync().ConfigureAwait(false));
            string id = await RunAsync(host, "good", ct).ConfigureAwait(false);
            EnumerationResult<Turn> turns = await ListAsync<Turn>(host.Admin, "runs/" + id + "/turns", ct).ConfigureAwait(false);
            EnumerationResult<TrialSession> sessions = await ListAsync<TrialSession>(host.Admin, "runs/" + id + "/sessions", ct).ConfigureAwait(false);
            EnumerationResult<ToolCallRecord> calls = await ListAsync<ToolCallRecord>(host.Admin, "runs/" + id + "/tool-calls", ct).ConfigureAwait(false);
            CoreAssert.True(report.Transcripts.Count > 0 && sessions.TotalRecords >= report.Transcripts.Count && turns.TotalRecords >= sessions.TotalRecords && calls.TotalRecords > 0, "sessions " + sessions.TotalRecords + ", turns " + turns.TotalRecords + ", calls " + calls.TotalRecords);
            string trial = calls.Objects[0].TrialId;
            EnumerationResult<TimelineItem> timeline = await ListAsync<TimelineItem>(host.Admin, "trials/" + trial + "/timeline", ct).ConfigureAwait(false);
            CoreAssert.True(timeline.Objects.Any(t => t.Name == calls.Objects[0].Name) && timeline.Objects.Select(t => t.Kind).Distinct().Count() >= 2, "timeline kinds: " + String.Join(", ", timeline.Objects.Select(t => t.Kind).Distinct()));
            CoreAssert.True((await ListAsync<ToolCallRecord>(host.Admin, "runs/" + id + "/tool-calls?trialId=" + trial, ct).ConfigureAwait(false)).Objects.All(c => c.TrialId == trial), "calls of one trial");
            CoreAssert.True((await ListAsync<ToolCallRecord>(host.Admin, "telemetry/tool-calls?name=" + calls.Objects[0].Name, ct).ConfigureAwait(false)).TotalRecords > 0, "calls across runs");
        }

        private static async Task ContentAsync(ServerHost host, CancellationToken ct)
        {
            string id = await RunAsync(host, "good", ct).ConfigureAwait(false);
            EnumerationResult<ToolCallRecord> calls = await ListAsync<ToolCallRecord>(host.Admin, "runs/" + id + "/tool-calls", ct).ConfigureAwait(false);
            string payload = calls.Objects.First(c => c.ArgumentsPayloadId != null).ArgumentsPayloadId!;
            ApiReply whole = (await host.Admin.GetAsync("/api/v1/payloads/" + payload + "/content", ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.True(whole.Bytes.Length > 2 && whole.Headers["x-total-bytes"] == whole.Bytes.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) && whole.Headers["content-disposition"].StartsWith("attachment", StringComparison.Ordinal), "whole content");
            ApiReply part = (await host.Admin.GetAsync("/api/v1/payloads/" + payload + "/content?offset=1&length=2", ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.True(part.Bytes.SequenceEqual(whole.Bytes.Skip(1).Take(2)), "a part");
            CoreAssert.Equal(0, (await host.Admin.GetAsync("/api/v1/payloads/" + payload + "/content?offset=99999999", ct).ConfigureAwait(false)).Expect(200).Bytes.Length, "past the end");
            foreach (string bad in new string[] { "offset=-1", "offset=x", "length=0", "length=1048577" }) (await host.Admin.GetAsync("/api/v1/payloads/" + payload + "/content?" + bad, ct).ConfigureAwait(false)).Fails(400, "validationFailed", bad.Split('=')[0]);
            (await host.Viewer.GetAsync("/api/v1/payloads/" + payload + "/content", ct).ConfigureAwait(false)).Fails(403, "contentForbidden");
            ToolCallRecord hidden = (await ListAsync<ToolCallRecord>(host.Viewer, "runs/" + id + "/tool-calls", ct).ConfigureAwait(false)).Objects[0];
            CoreAssert.True(hidden.ContentWithheld && hidden.ArgumentsPreview == null && calls.Objects[0].ArgumentsPreview != null && !calls.Objects[0].ContentWithheld, "previews");
            (await host.Viewer.GetAsync("/api/v1/runs/" + id + "/checks?search=a", ct).ConfigureAwait(false)).Fails(403, "contentForbidden");
            (await host.Viewer.PostAsync("/api/v1/telemetry/checks/enumerate", new { search = "a" }, ct).ConfigureAwait(false)).Fails(403, "contentForbidden");
            EvaluationReport stripped = TestReports.Parse((await host.Viewer.GetAsync("/api/v1/runs/" + id + "/report", ct).ConfigureAwait(false)).Expect(200).Bytes);
            CoreAssert.True(stripped.Transcripts.Count == 0 && stripped.Cases.All(c => c.Trials.All(t => t.Checks.All(k => k.Evidence == null))) && stripped.Overall.Score != null, "report for a viewer");
            CoreAssert.True((await host.Admin.GetAsync("/api/v1/audit-events?search=contentRead", ct).ConfigureAwait(false)).Expect(200).Text.Contains(payload, StringComparison.Ordinal), "the read is in the audit log");

            (await host.System.PutAsync("/api/v1/tenants/" + host.Admin.TenantId, new { allowViewerContent = true }, ct).ConfigureAwait(false)).Expect(200);
            (await host.Viewer.GetAsync("/api/v1/payloads/" + payload + "/content", ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.True((await ListAsync<ToolCallRecord>(host.Viewer, "runs/" + id + "/tool-calls", ct).ConfigureAwait(false)).Objects[0].ArgumentsPreview != null, "previews once allowed");
            (await host.System.PutAsync("/api/v1/tenants/" + host.Admin.TenantId, new { allowViewerContent = false }, ct).ConfigureAwait(false)).Expect(200);
        }

        private static async Task ComparisonsAsync(ServerHost host, CancellationToken ct)
        {
            string good = await RunAsync(host, "good", ct).ConfigureAwait(false);
            string worse = await RunAsync(host, "worse", ct).ConfigureAwait(false);
            string other = await RunAsync(host, "other", ct).ConfigureAwait(false);
            Comparison down = (await host.Admin.PostAsync("/api/v1/comparisons", new { baselineRunId = good, candidateRunId = worse }, ct).ConfigureAwait(false)).Expect(201).As<Comparison>();
            CoreAssert.True(down.Regression && down.Name == "good vs worse" && down.Report != null && down.Tolerance == ComparisonOptions.DefaultTolerance, "a worse run is a regression: " + down.Result);
            Comparison up = (await host.Admin.PostAsync("/api/v1/comparisons", new { name = "up", baselineRunId = worse, candidateRunId = good, tolerance = 0.2 }, ct).ConfigureAwait(false)).Expect(201).As<Comparison>();
            CoreAssert.True(!up.Regression && up.Tolerance == 0.2, "a better run is none");
            CoreAssert.True((await ListAsync<Comparison>(host.Viewer, "comparisons", ct).ConfigureAwait(false)).Objects.All(c => c.Report == null), "a list leaves the reports out");
            CoreAssert.True((await host.Viewer.GetAsync("/api/v1/comparisons/" + up.Id, ct).ConfigureAwait(false)).Expect(200).As<Comparison>().Report != null, "one record has it");
            (await host.Admin.PostAsync("/api/v1/comparisons", new { baselineRunId = good, candidateRunId = good }, ct).ConfigureAwait(false)).Fails(400, "comparisonInvalid");
            (await host.Admin.PostAsync("/api/v1/comparisons", new { baselineRunId = good, candidateRunId = other }, ct).ConfigureAwait(false)).Fails(400, "comparisonInvalid");
            (await host.Admin.PostAsync("/api/v1/comparisons", new { baselineRunId = good }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "candidateRunId");
            (await host.Admin.PostAsync("/api/v1/comparisons", new { candidateRunId = good }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "baselineRunId");
            (await host.Admin.PostAsync("/api/v1/comparisons", new { baselineRunId = good, candidateRunId = worse, tolerance = 2 }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "tolerance");
            CoreAssert.Equal("new", (await host.Admin.PutAsync("/api/v1/comparisons/" + up.Id, new { name = "new" }, ct).ConfigureAwait(false)).Expect(200).As<Comparison>().Name, "renamed");
            (await host.Admin.PutAsync("/api/v1/comparisons/" + up.Id, new { tolerance = 0.3 }, ct).ConfigureAwait(false)).Fails(400, "validationFailed");
            (await host.Admin.DeleteAsync("/api/v1/comparisons/" + up.Id, ct).ConfigureAwait(false)).Expect(204);
        }

        private static async Task BaselinesAsync(ServerHost host, CancellationToken ct)
        {
            string good = await RunAsync(host, "good", ct).ConfigureAwait(false);
            string worse = await RunAsync(host, "worse", ct).ConfigureAwait(false);
            Baseline baseline = (await host.Admin.PostAsync("/api/v1/baselines", new { name = "main", runId = worse }, ct).ConfigureAwait(false)).Expect(201).As<Baseline>();
            (await host.Admin.PostAsync("/api/v1/baselines", new { name = "main", runId = good }, ct).ConfigureAwait(false)).Fails(409, "conflict");
            (await host.Admin.PostAsync("/api/v1/baselines", new { name = "x" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "runId");
            Run empty = await host.Server.Services.Database.Runs.CreateAsync(new Run { TenantId = host.Admin.TenantId, Name = "empty", State = RunStateEnum.Failed }, ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/baselines", new { name = "x", runId = empty.Id }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "runId");
            CoreAssert.Equal(good, (await host.Admin.PutAsync("/api/v1/baselines/" + baseline.Id, new { runId = good }, ct).ConfigureAwait(false)).Expect(200).As<Baseline>().RunId, "moved");
            Comparison comparison = (await host.Admin.PostAsync("/api/v1/comparisons", new { baselineId = baseline.Id, candidateRunId = worse }, ct).ConfigureAwait(false)).Expect(201).As<Comparison>();
            CoreAssert.True(comparison.BaselineRunId == good && comparison.BaselineId == baseline.Id, "a comparison against the baseline");
            (await host.Admin.PostAsync("/api/v1/comparisons", new { baselineId = baseline.Id, baselineRunId = good, candidateRunId = worse }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "baselineId");
            (await host.Admin.DeleteAsync("/api/v1/baselines/" + baseline.Id, ct).ConfigureAwait(false)).Expect(204);
            (await host.Admin.GetAsync("/api/v1/runs/" + good, ct).ConfigureAwait(false)).Expect(200);
        }

        private static async Task TrendsAsync(ServerHost host, CancellationToken ct)
        {
            string good = await RunAsync(host, "good", ct).ConfigureAwait(false);
            await RunAsync(host, "worse", ct).ConfigureAwait(false);
            EnumerationResult<ScorePoint> scores = await ListAsync<ScorePoint>(host.Viewer, "analytics/scores", ct).ConfigureAwait(false);
            Run run = (await host.Viewer.GetAsync("/api/v1/runs/" + good, ct).ConfigureAwait(false)).Expect(200).As<Run>();
            CoreAssert.True(scores.Objects.Any(s => s.RunId == good && s.Score == run.OverallScore), "overall score of a run");
            EnumerationResult<ScorePoint> agency = await ListAsync<ScorePoint>(host.Viewer, "analytics/scores?dimension=agency", ct).ConfigureAwait(false);
            CoreAssert.True(agency.TotalRecords > 0 && agency.Objects.All(s => s.Dimension == "agency"), "scores of a dimension");
            CoreAssert.True((await ListAsync<LatencyGroup>(host.Viewer, "analytics/latency", ct).ConfigureAwait(false)).Objects.All(g => g.Count > 0 && g.MinimumMs <= g.MedianMs && g.MedianMs <= g.MaximumMs), "latency");
            long requests = (await ListAsync<Run>(host.Viewer, "runs", ct).ConfigureAwait(false)).Objects.Sum(r => r.Requests + r.MeasurementRequests + r.PackRequests + r.JudgeRequests + r.EarlierRequests);
            foreach (string by in new string[] { "", "?groupBy=model", "?groupBy=day" }) CoreAssert.Equal(requests, (await ListAsync<UsageGroup>(host.Viewer, "analytics/usage" + by, ct).ConfigureAwait(false)).Objects.Sum(g => g.Requests), "requests " + by);
            (await host.Viewer.GetAsync("/api/v1/analytics/usage?groupBy=moon", ct).ConfigureAwait(false)).Fails(400, "validationFailed", "groupBy");
            foreach (decimal?[] price in new decimal?[][] { new decimal?[] { 1.5m, 100 }, new decimal?[] { null, 200 }, new decimal?[] { null, 0 }, new decimal?[] { 0m, 100 } })
                await host.Server.Services.Database.Runs.CreateAsync(new Run { TenantId = host.Admin.TenantId, Name = "priced", State = RunStateEnum.Failed, Model = "partly-priced", InputTokens = (long)price[1]!.Value, EstimatedCostUsd = price[0] }, ct).ConfigureAwait(false);
            await host.Server.Services.Database.Runs.CreateAsync(new Run { TenantId = host.Admin.TenantId, Name = "free", State = RunStateEnum.Failed, Model = "without-prices", OutputTokens = 5 }, ct).ConfigureAwait(false);
            foreach (string by in new string[] { "model", "day" })
            {
                UsageGroup partly = (await ListAsync<UsageGroup>(host.Viewer, "analytics/usage?groupBy=" + by + "&model=partly-priced", ct).ConfigureAwait(false)).Objects.Single();
                CoreAssert.True(partly.Runs == 4 && partly.CostUsd == 1.5m && partly.PricedRuns == 2 && partly.UnpricedRuns == 1, "a run without tokens is not one without prices, by " + by);
                UsageGroup none = (await ListAsync<UsageGroup>(host.Viewer, "analytics/usage?groupBy=" + by + "&model=without-prices", ct).ConfigureAwait(false)).Objects.Single();
                CoreAssert.True(none.CostUsd == null && none.PricedRuns == 0 && none.UnpricedRuns == 1, "an unknown cost is not 0, by " + by);
            }
            CoreAssert.Equal(0L, (await ListAsync<ScorePoint>(host.Viewer, "analytics/scores?createdAfterUtc=2099-01-01T00:00:00Z", ct).ConfigureAwait(false)).TotalRecords, "a range without runs");
        }

        private static async Task<ApiReply> ExportAsync(ServerHost host, object body, CancellationToken ct)
        {
            Job job = (await host.Admin.PostAsync("/api/v1/exports", body, ct).ConfigureAwait(false)).Expect(202).As<Job>();
            await SampleWorld.WaitJobAsync(host.Admin, job.Id, ct).ConfigureAwait(false);
            return (await host.Admin.GetAsync("/api/v1/exports/" + job.Id + "/content", ct).ConfigureAwait(false)).Expect(200);
        }

        private static async Task ExportsAsync(ServerHost host, CancellationToken ct)
        {
            Names();
            string good = await RunAsync(host, "good", ct).ConfigureAwait(false);
            string worse = await RunAsync(host, "worse", ct).ConfigureAwait(false);
            List<byte> expected = (await TestReports.GoodAsync().ConfigureAwait(false)).ToList();
            ApiReply json = await ExportAsync(host, new { runIds = new string[] { good } }, ct).ConfigureAwait(false);
            CoreAssert.True(expected.SequenceEqual(json.Bytes) && json.Headers["content-disposition"].Contains("good.json", StringComparison.Ordinal), "the same report");
            ApiReply plain = await ExportAsync(host, new { runIds = new string[] { good }, includeTranscripts = false }, ct).ConfigureAwait(false);
            CoreAssert.Equal(0, TestReports.Parse(plain.Bytes).Transcripts.Count, "without conversations");
            ApiReply markdown = await ExportAsync(host, new { runIds = new string[] { good }, format = "markdown" }, ct).ConfigureAwait(false);
            CoreAssert.True(markdown.Text.StartsWith("#", StringComparison.Ordinal) && markdown.Headers["content-disposition"].Contains("good.md", StringComparison.Ordinal), "markdown");
            using ZipArchive zip = new ZipArchive(new MemoryStream((await ExportAsync(host, new { runIds = new string[] { good, worse, good } }, ct).ConfigureAwait(false)).Bytes));
            CoreAssert.Equal("good.json,worse.json", String.Join(",", zip.Entries.Select(e => e.FullName)), "files of a zip");
            (await host.Admin.PostAsync("/api/v1/exports", new { runIds = Array.Empty<string>() }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "runIds");
            (await host.Admin.PostAsync("/api/v1/exports", new { runIds = Enumerable.Repeat(good, 101) }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "runIds");
            (await host.Admin.PostAsync("/api/v1/exports", new { runIds = new string[] { "run_nothing" } }, ct).ConfigureAwait(false)).Fails(404, "notFound");
            // The reason has a code of its own, so that every language can say it.
            string foreign = (await SampleWorld.ImportAsync(host.OtherAdmin, await TestReports.OtherAsync().ConfigureAwait(false), "foreign", ct).ConfigureAwait(false)).RunId!;
            (await host.System.PostAsync("/api/v1/exports", new { runIds = new string[] { good, foreign } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "runIds", "severalTenants");
            Run waiting = await host.Server.Services.Database.Runs.CreateAsync(new Run { TenantId = host.Admin.TenantId, Name = "no report", State = RunStateEnum.Failed }, ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/exports", new { runIds = new string[] { good, waiting.Id } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "runIds", "noReport", "name", "no report");
        }

        private static async Task ChangedAsync(ServerHost host, CancellationToken ct)
        {
            string good = await RunAsync(host, "good", ct).ConfigureAwait(false);
            string worse = await RunAsync(host, "worse", ct).ConfigureAwait(false);
            Comparison made = (await host.Admin.PostAsync("/api/v1/comparisons", new { name = "../a b|<x>", baselineRunId = good, candidateRunId = worse }, ct).ConfigureAwait(false)).Expect(201).As<Comparison>();
            ComparisonReport report = ComparisonWriter.FromJson(made.Report!.Value.GetRawText());
            CoreAssert.True(report.ChangedCases.Count > 0 && report.ChangedCases.Count == report.Dimensions.Sum(d => d.Discordant) && report.NeededChanges == 6, "changed cases: " + report.ChangedCases.Count);
            // Each case leads to its record in both runs, with the same scores.
            ChangedCase first = report.ChangedCases[0];
            foreach (KeyValuePair<string, double> side in new Dictionary<string, double> { { good, first.Baseline }, { worse, first.Candidate } })
            {
                RunCase found = (await ListAsync<RunCase>(host.Viewer, "runs/" + side.Key + "/cases?caseKey=" + Uri.EscapeDataString(first.CaseId), ct).ConfigureAwait(false)).Objects.Single();
                CoreAssert.True(found.Score != null && Math.Abs(found.Score.Value - side.Value) < 1e-9 && found.Dimension == first.Dimension, "the case in " + side.Key);
                CoreAssert.True((await ListAsync<Trial>(host.Viewer, "runs/" + side.Key + "/trials?caseKey=" + Uri.EscapeDataString(first.CaseId), ct).ConfigureAwait(false)).TotalRecords == found.TrialCount, "its trials");
            }

            ApiReply json = (await host.Viewer.GetAsync("/api/v1/comparisons/" + made.Id + "/content", ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.Equal(report.ChangedCases.Count, ComparisonWriter.FromJson(json.Text).ChangedCases.Count, "the same comparison");
            CoreAssert.True(json.Headers["content-disposition"].EndsWith("''a-b--x.json", StringComparison.Ordinal), json.Headers["content-disposition"]);
            ApiReply markdown = (await host.Viewer.GetAsync("/api/v1/comparisons/" + made.Id + "/content?format=markdown", ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.True(markdown.Text.Contains(first.CaseId, StringComparison.Ordinal) && markdown.Text.TrimEnd().EndsWith("RESULT: REGRESSION", StringComparison.Ordinal) && markdown.Headers["content-disposition"].EndsWith(".md", StringComparison.Ordinal), markdown.Text);
            foreach (string wrong in new string[] { "html", "JSON", "0", "json,markdown" }) (await host.Viewer.GetAsync("/api/v1/comparisons/" + made.Id + "/content?format=" + wrong, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "format");
            (await host.OtherAdmin.GetAsync("/api/v1/comparisons/" + made.Id + "/content", ct).ConfigureAwait(false)).Fails(404, "notFound");
            // A reply or evidence never enters a comparison.
            foreach (TrialResult trial in TestReports.Parse(await TestReports.WorseAsync().ConfigureAwait(false)).Cases.SelectMany(c => c.Trials))
                foreach (Waffle.Graders.CheckResult check in trial.Checks.Where(c => c.Evidence?.Length > 20))
                    CoreAssert.True(!json.Text.Contains(check.Evidence!, StringComparison.Ordinal) && !markdown.Text.Contains(check.Evidence!, StringComparison.Ordinal), "evidence in the file: " + check.Evidence);
        }

        private static async Task LeaderboardAsync(ServerHost host, CancellationToken ct)
        {
            string tenant = (await host.Server.Services.Database.Runs.ReadAsync(TenantScope.All, await RunAsync(host, "good", ct).ConfigureAwait(false), ct).ConfigureAwait(false))!.TenantId;
            // A time of its own keeps the runs of other tests out of the ranking.
            DateTime start = new DateTime(2098, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            Run good = await RankedRuns.AddAsync(host.Server.Services.Database, tenant, "the good one", start, 0.9, null, ct).ConfigureAwait(false);
            Run worse = await RankedRuns.AddAsync(host.Server.Services.Database, tenant, "the worse one", start, 0.3, null, ct).ConfigureAwait(false);
            EnumerationResult<LeaderboardEntry> all = await ListAsync<LeaderboardEntry>(host.Viewer, "analytics/leaderboard?createdAfterUtc=2097-01-01T00:00:00Z", ct).ConfigureAwait(false);
            CoreAssert.Equal("1 1 the good one,2 2 the worse one", String.Join(",", all.Objects.Select(e => e.RankFrom + " " + e.RankTo + " " + e.Model)), "ranking");
            CoreAssert.True(all.Objects[0].Dimensions.Count == 10 && all.Objects[0].Dimensions.All(d => d.RunId == good.Id && d.Ranked), "scores by dimension");
            EnumerationResult<LeaderboardEntry> first = (await host.Viewer.PostAsync("/api/v1/analytics/leaderboard/enumerate", new { maxResults = 1, dimension = "agency", createdAfterUtc = "2097-01-01T00:00:00Z" }, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<LeaderboardEntry>>();
            CoreAssert.True(first.TotalRecords == 2 && first.Objects.Single().RankFrom == 1 && !first.EndOfResults, "first page");
            EnumerationResult<LeaderboardEntry> second = (await host.Viewer.GetAsync("/api/v1/analytics/leaderboard?createdAfterUtc=2097-01-01T00:00:00Z&maxResults=1&continuationToken=" + first.ContinuationToken, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<LeaderboardEntry>>();
            CoreAssert.True(second.Objects.Single().RankTo == 2 && second.EndOfResults, "second page");
            (await host.Viewer.GetAsync("/api/v1/analytics/leaderboard?continuationToken=nonsense", ct).ConfigureAwait(false)).Fails(400, "invalidContinuationToken");

            // The profiles have the same order and pages.
            EnumerationResult<ModelProfile> profiles = await ListAsync<ModelProfile>(host.Viewer, "analytics/models?createdAfterUtc=2097-01-01T00:00:00Z", ct).ConfigureAwait(false);
            CoreAssert.Equal("1 the good one,2 the worse one", String.Join(",", profiles.Objects.Select(e => e.RankFrom + " " + e.Model)), "profiles");
            EnumerationResult<ModelProfile> last = (await host.Viewer.PostAsync("/api/v1/analytics/models/enumerate", new { maxResults = 1, skip = 1, createdAfterUtc = "2097-01-01T00:00:00Z" }, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<ModelProfile>>();
            CoreAssert.True(last.TotalRecords == 2 && last.Skip == 1 && last.EndOfResults && last.Objects.Single().RankFrom == 2 && last.Objects[0].RunIds.SequenceEqual(new string[] { worse.Id }), "a page of profiles");
            (await host.Viewer.GetAsync("/api/v1/analytics/models?continuationToken=nonsense", ct).ConfigureAwait(false)).Fails(400, "invalidContinuationToken");

            // A model whose endpoint gave it a small window is not ranked with the others, and the leaderboard says why.
            Run small = await RankedRuns.AddAsync(host.Server.Services.Database, tenant, "the small one", start.AddYears(1), 1, null, ct, null, cases =>
            {
                foreach (RunCase c in cases.Where(c => c.Template == "context.t0"))
                {
                    c.Status = "notApplicable";
                    c.PromptTooLong = true;
                    c.Score = null;
                    c.PassAll = c.PassAny = false;
                }
            }).ConfigureAwait(false);
            List<RunCase> stored = await ListAsync<RunCase>(host.Viewer, small.Id, "cases", ct).ConfigureAwait(false);
            CoreAssert.True(stored.Count(c => c.PromptTooLong) == RankedRuns.CasesPerTemplate && stored.Where(c => c.PromptTooLong).All(c => c.Template == "context.t0"), "in the database");
            List<LeaderboardEntry> limited = (await ListAsync<LeaderboardEntry>(host.Viewer, "analytics/leaderboard?createdAfterUtc=2097-01-01T00:00:00Z", ct).ConfigureAwait(false)).Objects;
            LeaderboardEntry entry = limited.Single(e => e.Model == "the small one");
            CoreAssert.True(entry.RankFrom == null && entry.CasesTooLong == RankedRuns.CasesPerTemplate && entry.NotMeasured.SequenceEqual(new string[] { "context" }) && entry.Reasons.Any(r => r.Code == "rankLongPrompts"), "long prompts: " + String.Join(",", entry.Reasons.Select(r => r.Code)));
            CoreAssert.True(limited.Count(e => e.RankFrom != null && e.CasesTooLong == 0) == 2, "the others keep their ranks");
            await host.Server.Services.Database.Runs.DeleteAsync(TenantScope.All, small.Id, ct).ConfigureAwait(false);

            // The tests of five models, and what is wrong with them.
            for (int i = 0; i < 3; i++) await RankedRuns.AddAsync(host.Server.Services.Database, tenant, "another " + i, start, 0.5, null, ct).ConfigureAwait(false);
            EnumerationResult<TestQualityEntry> tests = await ListAsync<TestQualityEntry>(host.Viewer, "analytics/test-quality?createdAfterUtc=2097-01-01T00:00:00Z&dimension=code", ct).ConfigureAwait(false);
            CoreAssert.True(tests.TotalRecords == 8 && tests.Objects.All(t => t.Models == 5 && t.Dimension == "code"), "quality of tests");
            EnumerationResult<TestQualityEntry> cases = (await host.Viewer.PostAsync("/api/v1/analytics/test-quality/enumerate", new { template = "code.t0", maxResults = 2, createdAfterUtc = "2097-01-01T00:00:00Z" }, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<TestQualityEntry>>();
            CoreAssert.True(cases.TotalRecords == 5 && cases.Objects.Count == 2 && cases.Objects.All(c => c.CaseKey != null), "cases of a template");
            (await host.Viewer.GetAsync("/api/v1/analytics/test-quality?flag=nonsense", ct).ConfigureAwait(false)).Fails(400, "validationFailed", "flag");
        }

        private static async Task SelectionsAsync(ServerHost host, CancellationToken ct)
        {
            string good = await RunAsync(host, "good", ct).ConfigureAwait(false);
            string worse = await RunAsync(host, "worse", ct).ConfigureAwait(false);
            string other = await RunAsync(host, "other", ct).ConfigureAwait(false);
            List<ScorePoint> points = (await ListAsync<ScorePoint>(host.Viewer, "analytics/scores", ct).ConfigureAwait(false)).Objects;
            ScorePoint Of(string run, string dimension) { return points.Single(p => p.RunId == run && p.Dimension == dimension); }
            CoreAssert.True(Of(good, "overall").SelectionHash.Length == 16 && Of(good, "overall").SelectionHash == Of(worse, "overall").SelectionHash, "the same dimensions");
            CoreAssert.True(Of(good, "overall").SelectionHash != Of(other, "overall").SelectionHash, "other dimensions");
            CoreAssert.True(Of(good, "agency").SelectionHash == Of(worse, "agency").SelectionHash && Of(good, "agency").SelectionHash != Of(good, "ambiguity").SelectionHash && Of(good, "agency").SelectionHash != Of(good, "overall").SelectionHash, "one dimension");
            CoreAssert.True(Of(good, "overall").Selection.SequenceEqual((await host.Viewer.GetAsync("/api/v1/runs/" + good, ct).ConfigureAwait(false)).Expect(200).As<Run>().Selection), "what was asked for");
            // What tells two selections with one name apart.
            int parts = (await ListAsync<RunSubDimension>(host.Viewer, "runs/" + worse + "/subdimensions", ct).ConfigureAwait(false)).Objects.Count(s => s.Score != null);
            CoreAssert.True(parts > 1 && Of(worse, "overall").SubDimensions == parts && Of(worse, "agency").SubDimensions < parts, "behaviors behind a score: " + parts);
            Run scored = (await host.Viewer.GetAsync("/api/v1/runs/" + good, ct).ConfigureAwait(false)).Expect(200).As<Run>();
            CoreAssert.True(Of(good, "overall").Judged == (scored.JudgeModel != null) && Of(good, "agency").Complete == scored.Complete && scored.Complete, "judge and end of the run");
            Run part = (await host.Server.Services.Database.Runs.ReadAsync(TenantScope.All, other, ct).ConfigureAwait(false))!;
            part.JudgeModel = part.JudgeModel == null ? "a judge" : null;
            part.Complete = false;
            await host.Server.Services.Database.Runs.UpdateResultAsync(part, ct).ConfigureAwait(false);
            points = (await ListAsync<ScorePoint>(host.Viewer, "analytics/scores", ct).ConfigureAwait(false)).Objects;
            CoreAssert.True(Of(other, "overall").Judged == (part.JudgeModel != null) && !Of(other, "overall").Complete, "the other way around");
            // A dimension that lost a part is not the same measurement any more, although its name is.
            await host.Server.Services.Database.RunSubDimensions.DeleteAsync(TenantScope.All, (await ListAsync<RunSubDimension>(host.Viewer, "runs/" + worse + "/subdimensions?dimension=agency", ct).ConfigureAwait(false)).Objects[0].Id, ct).ConfigureAwait(false);
            points = (await ListAsync<ScorePoint>(host.Viewer, "analytics/scores", ct).ConfigureAwait(false)).Objects;
            CoreAssert.True(Of(good, "agency").SelectionHash != Of(worse, "agency").SelectionHash && Of(good, "overall").SelectionHash != Of(worse, "overall").SelectionHash && Of(good, "ambiguity").SelectionHash == Of(worse, "ambiguity").SelectionHash, "a missing part");
        }

        private static async Task DeleteRunAsync(ServerHost host, CancellationToken ct)
        {
            string good = await RunAsync(host, "good", ct).ConfigureAwait(false);
            string worse = await RunAsync(host, "worse", ct).ConfigureAwait(false);
            Baseline baseline = (await host.Admin.PostAsync("/api/v1/baselines", new { name = "keep", runId = good }, ct).ConfigureAwait(false)).Expect(201).As<Baseline>();
            Comparison comparison = (await host.Admin.PostAsync("/api/v1/comparisons", new { baselineRunId = good, candidateRunId = worse }, ct).ConfigureAwait(false)).Expect(201).As<Comparison>();
            (await host.Viewer.DeleteAsync("/api/v1/runs/" + worse, ct).ConfigureAwait(false)).Fails(403, "accessDenied");
            CoreAssert.Equal(baseline.Id, (await host.Admin.DeleteAsync("/api/v1/runs/" + good, ct).ConfigureAwait(false)).Fails(409, "inUse").Parameters["usedBy"], "the baseline is named");
            (await host.Admin.PostAsync("/api/v1/runs/" + good + "/pin", null, ct).ConfigureAwait(false)).Expect(200);
            (await host.Admin.DeleteAsync("/api/v1/runs/" + good, ct).ConfigureAwait(false)).Fails(409, "pinned");
            (await host.Admin.DeleteAsync("/api/v1/runs/" + good + "/pin", ct).ConfigureAwait(false)).Expect(200);
            (await host.Admin.DeleteAsync("/api/v1/runs/" + worse, ct).ConfigureAwait(false)).Expect(204);
            (await host.Admin.GetAsync("/api/v1/comparisons/" + comparison.Id, ct).ConfigureAwait(false)).Fails(404, "notFound");
            (await host.Admin.GetAsync("/api/v1/baselines/" + baseline.Id, ct).ConfigureAwait(false)).Expect(200);
            (await host.Admin.DeleteAsync("/api/v1/baselines/" + baseline.Id, ct).ConfigureAwait(false)).Expect(204);
            (await host.Admin.DeleteAsync("/api/v1/runs/" + good, ct).ConfigureAwait(false)).Expect(204);
        }

        private static void Names()
        {
            Dictionary<string, string> expected = new Dictionary<string, string>
            {
                { "", "report" }, { "...", "report" }, { "../../etc/passwd", "etc-passwd" }, { "C:\\a\\b", "C--a-b" }, { "a\nb\0\u202e<img>|", "a-b---img" }, { "\u8a55\u4fa1 1", "\u8a55\u4fa1-1" },
                { "con", "report-con" }, { "NUL.txt", "report-NUL.txt" }, { "com1", "report-com1" }, { "company", "company" }, { "lptx", "lptx" }, { new string('a', 99) + ". b", new string('a', 99) }
            };
            foreach (KeyValuePair<string, string> item in expected) CoreAssert.Equal(item.Value, ExportNames.From(item.Key, "report"), "file name of " + item.Key);
        }

        private static async Task JobsAsync(ServerHost host, CancellationToken ct)
        {
            Job done = await SampleWorld.ImportAsync(host.Admin, await TestReports.GoodAsync().ConfigureAwait(false), "good", ct).ConfigureAwait(false);
            CoreAssert.True(done.ProgressDone > 0 && done.CompletedUtc != null && done.Kind == "import", "completed job");
            (await host.Admin.PostAsync("/api/v1/jobs/" + done.Id + "/cancel", null, ct).ConfigureAwait(false)).Fails(409, "invalidState");
            (await host.Admin.PostAsync("/api/v1/jobs/" + done.Id + "/retry", null, ct).ConfigureAwait(false)).Fails(409, "invalidState");
            (await host.Admin.GetAsync("/api/v1/exports/" + done.Id + "/content", ct).ConfigureAwait(false)).Fails(404, "notFound");
            // The uploaded file is missing, so the job fails with a reason and can be tried again.
            JobService jobs = host.Server.Services.Jobs;
            Job lost = await jobs.EnqueueAsync(new Job { TenantId = host.Admin.TenantId, Kind = "import", Payload = "{\"hash\":\"" + new string('a', 64) + "\"}" }, ct).ConfigureAwait(false);
            Job failed = lost;
            for (int i = 0; i < 2400 && failed.State != JobStateEnum.Failed; i++)
            {
                await Task.Delay(25, ct).ConfigureAwait(false);
                failed = (await host.Viewer.GetAsync("/api/v1/jobs/" + lost.Id, ct).ConfigureAwait(false)).Expect(200).As<Job>();
            }
            CoreAssert.True(failed.State == JobStateEnum.Failed && failed.ErrorCode == "contentExpired" && failed.Attempts == 1, "failed job: " + failed.State + " " + failed.ErrorCode);
            (await host.Admin.PostAsync("/api/v1/jobs/" + lost.Id + "/retry", null, ct).ConfigureAwait(false)).Expect(202);
        }

        private static async Task RetentionAsync(ServerHost host, CancellationToken ct)
        {
            string good = await RunAsync(host, "good", ct).ConfigureAwait(false);
            string worse = await RunAsync(host, "worse", ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runs/" + worse + "/pin", null, ct).ConfigureAwait(false)).Expect(200);
            string payload = (await ListAsync<ToolCallRecord>(host.Admin, "runs/" + good + "/tool-calls", ct).ConfigureAwait(false)).Objects.First(c => c.ArgumentsPayloadId != null).ArgumentsPayloadId!;
            string kept = (await ListAsync<ToolCallRecord>(host.Admin, "runs/" + worse + "/tool-calls", ct).ConfigureAwait(false)).Objects.First(c => c.ArgumentsPayloadId != null).ArgumentsPayloadId!;
            using LoggingModule logging = new LoggingModule();
            logging.Settings.EnableConsole = false;
            RetentionSettings settings = new RetentionSettings { ContentDays = 30, TelemetryDays = 3650, AuditDays = 3650, RequestHistoryDays = 3650, JobDays = 3650 };
            RetentionJob early = new RetentionJob(host.Server.Services.Database, host.Server.Services.Content, settings, logging);
            await early.RunAsync(new JobContext(new Job { Kind = "retention" }), ct).ConfigureAwait(false);
            (await host.Admin.GetAsync("/api/v1/payloads/" + kept + "/content", ct).ConfigureAwait(false)).Expect(200);

            RetentionJob late = new RetentionJob(host.Server.Services.Database, host.Server.Services.Content, settings, logging, () => DateTime.UtcNow.AddDays(400));
            await late.RunAsync(new JobContext(new Job { Kind = "retention" }), ct).ConfigureAwait(false);
            // Sessions are over after such a time too.
            await host.SignInAdminAsync(ct).ConfigureAwait(false);
            ApiReply gone = await host.Admin.GetAsync("/api/v1/payloads/" + payload + "/content", ct).ConfigureAwait(false);
            // Two runs may share a payload with the same content. It then stays for the pinned one.
            bool shared = false;
            for (int skip = 0, total = 1; skip < total && !shared; skip += 1000)
            {
                EnumerationResult<PayloadReference> left = await host.Server.Services.Database.PayloadReferences.EnumerateAsync(TenantScope.For(host.Admin.TenantId), new Waffle.Server.Core.Requests.PayloadReferenceFilter { MaxResults = 1000, Skip = skip }, false, ct).ConfigureAwait(false);
                shared = left.Objects.Any(r => r.PayloadId == payload);
                total = (int)left.TotalRecords;
            }
            if (!shared) gone.Fails(410, "contentExpired");
            (await host.Admin.GetAsync("/api/v1/payloads/" + kept + "/content", ct).ConfigureAwait(false)).Expect(200);
            Run run = (await host.Admin.GetAsync("/api/v1/runs/" + good, ct).ConfigureAwait(false)).Expect(200).As<Run>();
            CoreAssert.True(run.ContentExpiredUtc != null && run.OverallScore != null, "the run says that its content is gone");
            CoreAssert.Equal(0, TestReports.Parse((await host.Admin.GetAsync("/api/v1/runs/" + good + "/report", ct).ConfigureAwait(false)).Expect(200).Bytes).Transcripts.Count, "the report stays without conversations");
            CoreAssert.True(TestReports.Parse((await host.Admin.GetAsync("/api/v1/runs/" + worse + "/report", ct).ConfigureAwait(false)).Expect(200).Bytes).Transcripts.Count > 0, "the pinned run keeps them");
            CoreAssert.True((await ListAsync<Check>(host.Admin, "runs/" + good + "/checks", ct).ConfigureAwait(false)).TotalRecords > 0, "results stay");
            (await host.Admin.PostAsync("/api/v1/comparisons", new { baselineRunId = good, candidateRunId = worse }, ct).ConfigureAwait(false)).Expect(201);
        }

        private static async Task JournalsAsync(ServerHost host, CancellationToken ct)
        {
            IDatabase db = host.Server.Services.Database;
            Dictionary<string, Run> runs = new Dictionary<string, Run>();
            foreach (RunStateEnum state in new RunStateEnum[] { RunStateEnum.Paused, RunStateEnum.Running, RunStateEnum.Pausing, RunStateEnum.Incomplete, RunStateEnum.Failed, RunStateEnum.Cancelled })
            {
                foreach (bool pinned in new bool[] { false, true })
                {
                    Run run = await db.Runs.CreateAsync(new Run { TenantId = host.Admin.TenantId, Name = state + " " + pinned, State = state, Pinned = pinned }, ct).ConfigureAwait(false);
                    await db.RunJournal.CreateAsync(new RunJournalEntry { TenantId = run.TenantId, RunId = run.Id, Kind = "plan", EntryKey = "0-1", Document = "{}" }, ct).ConfigureAwait(false);
                    runs[run.Name] = run;
                }
            }
            using LoggingModule logging = new LoggingModule();
            logging.Settings.EnableConsole = false;
            RetentionSettings settings = new RetentionSettings { ContentDays = 30, TelemetryDays = 3650, AuditDays = 3650, RequestHistoryDays = 3650, JobDays = 3650 };
            string[] all = runs.Keys.OrderBy(n => n, StringComparer.Ordinal).ToArray();
            string[] ended = new string[] { "Cancelled False", "Failed False", "Incomplete False" };

            await SweepAsync(host, settings, logging, 29, ct).ConfigureAwait(false);
            CoreAssert.Equal(String.Join(",", all), await WithJournalAsync(host, runs, ct).ConfigureAwait(false), "before the time is up");
            await SweepAsync(host, settings, logging, 31, ct).ConfigureAwait(false);
            string[] left = all.Except(ended).ToArray();
            CoreAssert.Equal(String.Join(",", left), await WithJournalAsync(host, runs, ct).ConfigureAwait(false), "runs that ended lose their journal unless they are pinned");
            await SweepAsync(host, settings, logging, 3000, ct).ConfigureAwait(false);
            CoreAssert.Equal(String.Join(",", left), await WithJournalAsync(host, runs, ct).ConfigureAwait(false), "by default a paused run stays forever");

            settings.PausedRunDays = 90;
            await SweepAsync(host, settings, logging, 89, ct).ConfigureAwait(false);
            CoreAssert.Equal(RunStateEnum.Paused, (await db.Runs.ReadAsync(TenantScope.All, runs["Paused False"].Id, ct).ConfigureAwait(false))!.State, "before the time is up");
            await SweepAsync(host, settings, logging, 91, ct).ConfigureAwait(false);
            CoreAssert.Equal(String.Join(",", left.Except(new string[] { "Paused False" })), await WithJournalAsync(host, runs, ct).ConfigureAwait(false), "only the paused run goes");
            CoreAssert.Equal(RunStateEnum.Cancelled, (await db.Runs.ReadAsync(TenantScope.All, runs["Paused False"].Id, ct).ConfigureAwait(false))!.State, "the paused run");
            CoreAssert.Equal(RunStateEnum.Paused, (await db.Runs.ReadAsync(TenantScope.All, runs["Paused True"].Id, ct).ConfigureAwait(false))!.State, "the pinned paused run");
            CoreAssert.Equal(RunStateEnum.Running, (await db.Runs.ReadAsync(TenantScope.All, runs["Running False"].Id, ct).ConfigureAwait(false))!.State, "the running run");
            CoreAssert.True(!await db.Runs.ExpireContentAsync(runs["Running False"].Id, DateTime.UtcNow, ct).ConfigureAwait(false), "a run that was continued since it was found keeps its content");

            await host.SignInAdminAsync(ct).ConfigureAwait(false);
            ApiReply refused = await host.Admin.PostAsync("/api/v1/runs/" + runs["Incomplete False"].Id + "/resume", null, ct).ConfigureAwait(false);
            refused.Fails(409, "invalidState");
            CoreAssert.True(refused.Text.Contains("deleted the journal", StringComparison.Ordinal), refused.Text);
        }

        private static async Task SweepAsync(ServerHost host, RetentionSettings settings, LoggingModule logging, int days, CancellationToken ct)
        {
            RetentionJob job = new RetentionJob(host.Server.Services.Database, host.Server.Services.Content, settings, logging, () => DateTime.UtcNow.AddDays(days));
            await job.RunAsync(new JobContext(new Job { Kind = "retention" }), ct).ConfigureAwait(false);
        }

        private static async Task<string> WithJournalAsync(ServerHost host, Dictionary<string, Run> runs, CancellationToken ct)
        {
            List<string> ret = new List<string>();
            foreach (KeyValuePair<string, Run> run in runs)
            {
                Waffle.Server.Core.Requests.RunJournalEntryFilter filter = new Waffle.Server.Core.Requests.RunJournalEntryFilter { ParentId = run.Value.Id };
                if ((await host.Server.Services.Database.RunJournal.EnumerateAsync(TenantScope.For(run.Value.TenantId), filter, true, ct).ConfigureAwait(false)).Objects.Count > 0) ret.Add(run.Key);
            }
            return String.Join(",", ret.OrderBy(n => n, StringComparer.Ordinal));
        }
    }
}
