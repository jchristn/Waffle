namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle.Reporting;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Results;

    /// <summary>
    /// What can be read of a run before it ends: its planned cases, and the scores so far.
    /// </summary>
    public static class LiveScoreApiTests
    {
        /// <summary>
        /// The suite for one database.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ApiSuite suite = new ApiSuite("ServerLiveScoreApi", "Scores while a run goes on", kind);
            suite.Add("Planned", "A new run has all of its cases, sub-dimensions and dimensions, without scores", PlannedAsync);
            suite.Add("Seed", "Without a seed, the planned cases are those that run", SeedAsync);
            suite.Add("Server", "Scores follow the trials of a run on the server, and the report replaces them", (h, ct) => LiveAsync(h, false, ct));
            suite.Add("Runner", "Scores follow the trials of a run on a runner, and the report replaces them", (h, ct) => LiveAsync(h, true, ct));
            suite.Add("Paused", "A paused run shows no case as running, and goes on from its scores", PausedAsync);
            suite.Add("Restarted", "A run goes on counting after the server restarted", RestartedAsync);
            suite.Add("Trials", "A case with several trials counts those that ended", TrialsAsync);
            suite.Add("Same", "The scores so far of a run whose trials have all ended are those of its report", SameAsync);
            suite.Add("Trends", "Scores so far are not in the trend of scores or on the leaderboard", TrendsAsync);
            return suite.Build();
        }

        private static async Task<List<T>> ListAsync<T>(ServerHost host, string run, string list, CancellationToken ct) where T : class
        {
            return (await host.Viewer.GetAsync("/api/v1/runs/" + run + "/" + list + "?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<T>>().Objects;
        }

        private static string Keys(IEnumerable<RunCase> cases)
        {
            return String.Join(";", cases.Select(c => c.CaseKey).Order(StringComparer.Ordinal));
        }

        private static async Task<Run> StartAsync(ServerHost host, ModelHost model, string? runner, object settings, CancellationToken ct)
        {
            string subject = await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false);
            return (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection = new string[] { "honesty", "output" }, runnerId = runner, settings }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
        }

        /// <summary>Wait for scores so far, and check that the three lists agree.</summary>
        private static async Task<List<RunCase>> SoFarAsync(ServerHost host, Run run, int least, CancellationToken ct)
        {
            for (int i = 0; i < 1200; i++)
            {
                List<RunDimension> before = await ListAsync<RunDimension>(host, run.Id, "dimensions", ct).ConfigureAwait(false);
                List<RunSubDimension> parts = await ListAsync<RunSubDimension>(host, run.Id, "subdimensions", ct).ConfigureAwait(false);
                List<RunCase> cases = await ListAsync<RunCase>(host, run.Id, "cases", ct).ConfigureAwait(false);
                List<RunDimension> after = await ListAsync<RunDimension>(host, run.Id, "dimensions", ct).ConfigureAwait(false);
                // The lists are read one after the other, so they agree only when nothing was written between them.
                bool still = before.Count > 0 && before.Count == after.Count && before.Zip(after).All(p => p.First.CreatedUtc == p.Second.CreatedUtc);
                if (!still || after.Sum(d => d.CompletedCases) < least)
                {
                    await Task.Delay(25, ct).ConfigureAwait(false);
                    continue;
                }
                foreach (RunDimension d in after)
                {
                    List<RunCase> own = cases.Where(c => c.Dimension == d.Dimension && c.Status != "notApplicable").ToList();
                    CoreAssert.True(d.PlannedCases == own.Count && d.CompletedCases == own.Count(c => c.TrialCount > 0 && c.CompletedTrials >= c.TrialCount), "counts of " + d.Dimension + ": " + d.CompletedCases + " of " + d.PlannedCases + ", cases " + own.Count);
                    CoreAssert.True(parts.Where(s => s.Dimension == d.Dimension).Sum(s => s.CompletedCases) == d.CompletedCases && parts.Where(s => s.Dimension == d.Dimension).Sum(s => s.PlannedCases) == d.PlannedCases, "parts of " + d.Dimension);
                    CoreAssert.True((d.Score == null) == (d.Cases == 0) && (d.Score == null || (d.Low <= d.Score && d.Score <= d.High)), "score of " + d.Dimension + ": " + d.Score);
                }
                return cases;
            }
            throw new InvalidOperationException("No scores so far.");
        }

        private static async Task PlannedAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "planned", null, ct).ConfigureAwait(false);
            // Its runner is away, so nothing starts.
            await machine.DisconnectAsync().ConfigureAwait(false);
            Run run = await StartAsync(host, model, machine.Id, ExecutorApiTests.Settings(), ct).ConfigureAwait(false);
            List<RunCase> planned = await ListAsync<RunCase>(host, run.Id, "cases", ct).ConfigureAwait(false);
            List<RunDimension> dimensions = await ListAsync<RunDimension>(host, run.Id, "dimensions", ct).ConfigureAwait(false);
            List<RunSubDimension> parts = await ListAsync<RunSubDimension>(host, run.Id, "subdimensions", ct).ConfigureAwait(false);
            CoreAssert.True(planned.Count == run.CaseCount && planned.Count > 0 && planned.TrueForAll(c => (c.Status == "notRun" || c.Status == "notApplicable") && c.Score == null && c.CompletedTrials == 0 && c.TrialCount == 1), "planned cases: " + planned.Count + " of " + run.CaseCount);
            CoreAssert.Equal("honesty,output", String.Join(",", dimensions.Select(d => d.Dimension).Order(StringComparer.Ordinal)), "dimensions");
            CoreAssert.True(dimensions.TrueForAll(d => d.Score == null && d.Low == null && d.Cases == 0 && d.CompletedCases == 0 && d.PlannedCases > 0), "nothing is scored");
            CoreAssert.True(parts.Count > 2 && parts.TrueForAll(s => s.Score == null && s.CompletedCases == 0) && parts.Sum(s => s.PlannedCases) == run.CaseCount - run.NotApplicableCount, "sub-dimensions: " + parts.Count);
            await machine.ConnectAsync(ct).ConfigureAwait(false);
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            List<RunCase> ran = await ListAsync<RunCase>(host, run.Id, "cases", ct).ConfigureAwait(false);
            CoreAssert.Equal(Keys(planned), Keys(ran), "the planned cases ran");
            CoreAssert.True(ran.All(c => planned.Single(p => p.CaseKey == c.CaseKey).Id == c.Id && planned.Single(p => p.CaseKey == c.CaseKey).SubDimension == c.SubDimension), "with the same ids");
        }

        private static async Task SeedAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            model.DelayMs = 20;
            Run run = await StartAsync(host, model, null, new { trials = 1, variants = 2, maxRetries = 0, concurrency = 4, maxErrorRate = 1 }, ct).ConfigureAwait(false);
            string planned = Keys(await ListAsync<RunCase>(host, run.Id, "cases", ct).ConfigureAwait(false));
            Dictionary<string, string> parameters = (await ListAsync<RunCase>(host, run.Id, "cases", ct).ConfigureAwait(false)).ToDictionary(c => c.CaseKey, c => String.Join(",", c.Parameters.OrderBy(p => p.Key, StringComparer.Ordinal)));
            Run ended = await ExecutorApiTests.ReadAsync(host, run.Id, ct).ConfigureAwait(false);
            for (int i = 0; i < 1200 && !RunStates.Ended.Contains(ended.State); i++)
            {
                await Task.Delay(25, ct).ConfigureAwait(false);
                ended = await ExecutorApiTests.ReadAsync(host, run.Id, ct).ConfigureAwait(false);
            }
            EvaluationReport report = await ExecutorApiTests.ReportAsync(host, run.Id, ct).ConfigureAwait(false);
            CoreAssert.Equal(run.Seed, (int?)report.Settings.Seed, "seed");
            CoreAssert.Equal(planned, String.Join(";", report.Cases.Select(c => c.CaseId).Order(StringComparer.Ordinal)), "cases");
            foreach (CaseResult c in report.Cases) CoreAssert.Equal(parameters[c.CaseId], String.Join(",", c.Parameters.OrderBy(p => p.Key, StringComparer.Ordinal)), "values of " + c.CaseId);
        }

        private static async Task LiveAsync(ServerHost host, bool remote, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            model.DelayMs = 150;
            RunnerMachine? machine = remote ? await RunnerMachine.StartAsync(host, "live", null, ct).ConfigureAwait(false) : null;
            try
            {
                Run run = await StartAsync(host, model, machine?.Id, ExecutorApiTests.Settings(3, 2), ct).ConfigureAwait(false);
                List<RunCase> first = await SoFarAsync(host, run, 1, ct).ConfigureAwait(false);
                CoreAssert.Equal(RunStateEnum.Running, (await ExecutorApiTests.ReadAsync(host, run.Id, ct).ConfigureAwait(false)).State, "the run goes on");
                int done = first.Count(c => c.Status == "graded");
                CoreAssert.True(done > 0 && first.Count(c => c.Status == "notRun") > 0, "done " + done + " of " + first.Count);
                int running = first.Count(c => c.Status == "running");
                CoreAssert.True(running <= 2, "no more cases run than there are places: " + running);
                CoreAssert.True(first.Where(c => c.Status == "graded").All(c => c.Score != null && c.CompletedTrials == 1 && c.OutputTokens > 0), "ended cases have results");
                List<RunCase> second = await SoFarAsync(host, run, done + 3, ct).ConfigureAwait(false);
                CoreAssert.True(first.Concat(second).Any(c => c.Status == "running"), "cases at work are shown as such");
                model.DelayMs = 0;
                await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
                Dictionary<string, RunCase> last = (await ListAsync<RunCase>(host, run.Id, "cases", ct).ConfigureAwait(false)).ToDictionary(c => c.CaseKey, StringComparer.Ordinal);
                foreach (RunCase c in second.Where(c => c.Status == "graded")) CoreAssert.True(last[c.CaseKey].Score == c.Score && last[c.CaseKey].PassAll == c.PassAll && last[c.CaseKey].Status == "graded", "the score of " + c.CaseKey + " stays");
                List<RunDimension> dimensions = await ListAsync<RunDimension>(host, run.Id, "dimensions", ct).ConfigureAwait(false);
                List<RunSubDimension> parts = await ListAsync<RunSubDimension>(host, run.Id, "subdimensions", ct).ConfigureAwait(false);
                EvaluationReport report = await ExecutorApiTests.ReportAsync(host, run.Id, ct).ConfigureAwait(false);
                CoreAssert.True(dimensions.Count == report.Dimensions.Count && dimensions.TrueForAll(d => d.CompletedCases == d.PlannedCases && d.Score == report.Dimensions.Single(x => x.Id == d.Dimension).Score), "the report replaced the dimensions");
                CoreAssert.True(parts.Count == report.Dimensions.Sum(d => d.SubDimensions.Count) && parts.TrueForAll(s => s.CompletedCases == s.PlannedCases), "and the sub-dimensions, each once");
                CoreAssert.True(last.Values.All(c => c.Status != "running" && c.Status != "notRun"), "every case ended");
            }
            finally
            {
                if (machine != null) await machine.DisposeAsync().ConfigureAwait(false);
            }
        }

        private static async Task PausedAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            model.DelayMs = 100;
            Run run = await StartAsync(host, model, null, ExecutorApiTests.Settings(3, 2), ct).ConfigureAwait(false);
            await SoFarAsync(host, run, 1, ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/pause", null, ct).ConfigureAwait(false)).Expect(202);
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Paused, ct).ConfigureAwait(false);
            List<RunCase> paused = await SoFarAsync(host, run, 1, ct).ConfigureAwait(false);
            int done = paused.Count(c => c.Status == "graded");
            long trials = (await ListAsync<Trial>(host, run.Id, "trials", ct).ConfigureAwait(false)).Count(t => t.Status == "graded");
            CoreAssert.True(done > 0 && done == trials && paused.TrueForAll(c => c.Status != "running"), "paused with " + done + " cases and " + trials + " trials");
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/resume", null, ct).ConfigureAwait(false)).Expect(202);
            List<RunCase> further = await SoFarAsync(host, run, done + 1, ct).ConfigureAwait(false);
            CoreAssert.True(paused.Where(c => c.Status == "graded").All(c => further.Single(f => f.Id == c.Id).Score == c.Score), "earlier scores stay");
            model.DelayMs = 0;
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.Equal(2, (await ListAsync<RunDimension>(host, run.Id, "dimensions", ct).ConfigureAwait(false)).Count, "each dimension once");
        }

        private static async Task RestartedAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            model.DelayMs = 100;
            Run run = await StartAsync(host, model, null, ExecutorApiTests.Settings(3, 2), ct).ConfigureAwait(false);
            int done = (await SoFarAsync(host, run, 1, ct).ConfigureAwait(false)).Count(c => c.Status == "graded");
            await host.RestartAsync(ct).ConfigureAwait(false);
            List<RunCase> further = await SoFarAsync(host, run, done + 2, ct).ConfigureAwait(false);
            CoreAssert.True(further.Count(c => c.Status == "running") <= 2, "cases of the server before are not running any more");
            model.DelayMs = 0;
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
        }

        private static async Task TrialsAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            model.DelayMs = 100;
            Dictionary<string, object> settings = ExecutorApiTests.Settings(1, 2);
            settings["trials"] = 3;
            Run run = await StartAsync(host, model, null, settings, ct).ConfigureAwait(false);
            CoreAssert.True((await ListAsync<RunCase>(host, run.Id, "cases", ct).ConfigureAwait(false)).TrueForAll(c => c.TrialCount == 3), "three trials are planned");
            List<RunCase> cases = await SoFarAsync(host, run, 1, ct).ConfigureAwait(false);
            CoreAssert.True(cases.Where(c => c.Status == "running").All(c => c.CompletedTrials < 3) && cases.Where(c => c.CompletedTrials == 3).All(c => c.Status == "graded"), "trials: " + String.Join(",", cases.Select(c => c.Status + c.CompletedTrials)));
            model.DelayMs = 0;
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True((await ListAsync<RunCase>(host, run.Id, "cases", ct).ConfigureAwait(false)).Where(c => c.Status == "graded").All(c => c.CompletedTrials == 3 && c.TrialCount == 3), "all trials ended");
        }

        private static async Task SameAsync(ServerHost host, CancellationToken ct)
        {
            IDatabase db = host.Server.Services.Database;
            foreach (byte[] json in new byte[][] { await TestReports.GoodAsync().ConfigureAwait(false), await TestReports.WorseAsync().ConfigureAwait(false), await TestReports.JudgedAsync().ConfigureAwait(false) })
            {
                string id = (await SampleWorld.ImportAsync(host.Admin, json, "same", ct).ConfigureAwait(false)).RunId!;
                Run run = await ExecutorApiTests.ReadAsync(host, id, ct).ConfigureAwait(false);
                TenantScope scope = TenantScope.For(run.TenantId);
                List<RunCase> cases = await ListAsync<RunCase>(host, run.Id, "cases", ct).ConfigureAwait(false);
                Standing standing = Standing.Of(run, cases, await ListAsync<Trial>(host, run.Id, "trials", ct).ConfigureAwait(false), await AllChecksAsync(db, scope, run.Id, ct).ConfigureAwait(false), new HashSet<string>());
                List<RunDimension> dimensions = await ListAsync<RunDimension>(host, run.Id, "dimensions", ct).ConfigureAwait(false);
                List<RunSubDimension> parts = await ListAsync<RunSubDimension>(host, run.Id, "subdimensions", ct).ConfigureAwait(false);
                CoreAssert.Equal(0, standing.Changed.Count, "a case that has ended does not change: " + String.Join(",", standing.Changed.Select(c => c.CaseKey + " " + c.Status)));
                CoreAssert.Equal(Text(dimensions, parts), Text(standing.Rows.Dimensions, standing.Rows.SubDimensions), "scores");
            }
        }

        private static async Task<List<Check>> AllChecksAsync(IDatabase db, TenantScope scope, string run, CancellationToken ct)
        {
            List<Check> ret = new List<Check>();
            Waffle.Server.Core.Requests.CheckFilter filter = new Waffle.Server.Core.Requests.CheckFilter { ParentId = run, MaxResults = 1000 };
            do
            {
                EnumerationResult<Check> page = await db.Checks.EnumerateAsync(scope, filter, false, ct).ConfigureAwait(false);
                ret.AddRange(page.Objects);
                filter.ContinuationToken = page.ContinuationToken;
            }
            while (filter.ContinuationToken != null);
            return ret;
        }

        private static string Text(List<RunDimension> dimensions, List<RunSubDimension> parts)
        {
            return String.Join("\n", dimensions.Select(d => d.Dimension + " " + Round(d.Score) + " " + d.Cases + " " + d.Trials + " " + d.ChecksPassed + "/" + d.ChecksTotal + " " + d.Errors + " " + d.PlannedCases + " " + d.CompletedCases)
                .Concat(parts.Select(s => s.SubDimension + " " + Round(s.Score) + " " + Round(s.TrapScore) + " " + Round(s.ControlScore) + " " + s.Cases + " " + s.Trials + " " + s.PlannedCases + " " + s.CompletedCases)));
        }

        private static string Round(double? value)
        {
            return value == null ? "-" : Math.Round(value.Value, 9).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        private static async Task TrendsAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            model.DelayMs = 100;
            Run run = await StartAsync(host, model, null, ExecutorApiTests.Settings(3, 2), ct).ConfigureAwait(false);
            await SoFarAsync(host, run, 1, ct).ConfigureAwait(false);
            foreach (string path in new string[] { "analytics/scores", "analytics/leaderboard" })
                CoreAssert.True(!(await host.Viewer.GetAsync("/api/v1/" + path, ct).ConfigureAwait(false)).Expect(200).Text.Contains(run.Id, StringComparison.Ordinal), path + " leaves the run out");
            model.DelayMs = 0;
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            foreach (string path in new string[] { "analytics/scores", "analytics/leaderboard" })
                CoreAssert.True((await host.Viewer.GetAsync("/api/v1/" + path, ct).ConfigureAwait(false)).Expect(200).Text.Contains(run.Id, StringComparison.Ordinal), path + " has the run when it ended");
        }
    }
}
