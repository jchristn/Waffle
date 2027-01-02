namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Reflection;
    using System.Security.Cryptography;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Storage tests. The same cases run on SQLite and PostgreSQL.
    /// </summary>
    public static class DatabaseTests
    {
        /// <summary>
        /// The suite for one database.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            string suite = "ServerDatabase" + kind;
            string? skip = ServerSuites.Skip(kind);
            DatabaseHost? host = null;
            IDatabase? database = null;
            List<TestCaseDescriptor> cases = new List<TestCaseDescriptor>();
            void Add(string id, string name, Func<IDatabase, DatabaseHost, CancellationToken, Task> run)
            {
                cases.Add(ServerSuites.Case(suite, id, name, ct => run(database!, host!, ct), skip));
            }

            Add("Upgrade", "A database of the published version 1 is upgraded and keeps its runs", UpgradeAsync);
            Add("UpgradeEach", "A database of each published version is upgraded, and its runs used the original tests", UpgradeEachAsync);
            Add("Released", "The published versions of the schema never change", ReleasedAsync);
            Add("Migrations", "Migrations are recorded once and can be repeated, also by two servers at the same time", MigrationsAsync);
            Add("NewerSchema", "A server refuses a database from a newer version", NewerSchemaAsync);
            Add("RoundTrip", "Every field of every table comes back as it was stored, after create and after update", RoundTripAsync);
            Add("Nulls", "Records with only default values can be stored and read", NullsAsync);
            Add("TenantScope", "No call reaches a record of another tenant", TenantScopeAsync);
            Add("Paging", "Pages of every size return each record once, in order, in every sort order", PagingAsync);
            Add("PagingWhileChanging", "A deleted or added record does not shift the next page", PagingChangesAsync);
            Add("ActiveFirst", "Runs that have not ended come first however old they are, and pages stay whole when a run ends", ActiveFirstAsync);
            Add("PagingInput", "Limits are clamped, and bad tokens and orders are errors", PagingInputAsync);
            Add("Filters", "Filters combine, search ignores case and treats % and _ as text", FiltersAsync);
            Add("Conflicts", "Unique values and missing parents are conflicts and store nothing", ConflictsAsync);
            Add("Cascade", "Deleting a tenant or run deletes what belongs to it", CascadeAsync);
            Add("TestSets", "The suite files of runs are stored once and go with the last run that uses them", TestSetsAsync);
            Add("TestChanges", "A tenant has one change of a test, and lists leave out its text", TestChangesAsync);
            Add("Transitions", "Only one of many callers can move a run to a new state", TransitionsAsync);
            Add("Batches", "Batches are applied once, and an old execution attempt is refused", BatchesAsync);
            Add("BatchRollback", "A batch that fails leaves nothing behind", BatchRollbackAsync);
            Add("JobClaims", "Many workers never get the same job, and an expired lease is taken over", JobClaimsAsync);
            Add("JobCancel", "Waiting jobs are cancelled at once, running jobs are asked, ended jobs refuse", JobCancelAsync);
            Add("Concurrency", "Many writers and readers at the same time lose nothing", ConcurrencyAsync);
            Add("Cancellation", "A cancelled call stops and the database stays usable", CancellationAsync);
            Add("PayloadReferences", "Only payloads without references can expire", PayloadReferencesAsync);
            Add("HistorySummary", "Requests are counted in the right buckets, with empty ones", HistorySummaryAsync);
            Add("Load", "Runs, jobs, runners and storage are counted for the metrics", LoadAsync);
            Add("Rates", "Tokens per second come from the time of the steps, and are left out when they are not known", RatesAsync);
            Add("Analytics", "Scores, latency, usage and errors are computed as documented", AnalyticsAsync);
            Add("Leaderboard", "Models get a range of ranks from the same cases, and a run that does not qualify has its reasons", LeaderboardAsync);
            Add("TestQuality", "Tests are judged by the results of at least five models", TestQualityAsync);
            Add("ModelProfiles", "Profiles of models sum up the trials behind their places, and nothing else", ModelProfilesAsync);

            return new TestSuiteDescriptor(suite, "Server storage on " + kind, cases, async ct =>
            {
                if (skip != null) return;
                host = await DatabaseHost.CreateAsync(kind, ct).ConfigureAwait(false);
                database = host.Open();
                await database.InitializeAsync(ct).ConfigureAwait(false);
            }, async ct =>
            {
                if (database != null) await database.DisposeAsync().ConfigureAwait(false);
                if (host != null) await host.DisposeAsync().ConfigureAwait(false);
            });
        }

        private static async Task<Tenant> TenantAsync(IDatabase db, CancellationToken ct)
        {
            return await db.Tenants.CreateAsync(new Tenant { Name = "tenant " + Guid.NewGuid().ToString("N") }, ct).ConfigureAwait(false);
        }

        private static Run NewRun(string tenantId, string name)
        {
            return new Run { TenantId = tenantId, Name = name };
        }

        private static async Task MigrationsAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            CoreAssert.Equal(7, db.SchemaVersion, "schema version");
            await db.InitializeAsync(ct).ConfigureAwait(false);
            DatabaseHost fresh = await DatabaseHost.CreateAsync(host.Kind, ct).ConfigureAwait(false);
            await using (fresh.ConfigureAwait(false))
            {
                IDatabase first = fresh.Open();
                IDatabase second = fresh.Open();
                await using (first.ConfigureAwait(false))
                await using (second.ConfigureAwait(false))
                {
                    await Task.WhenAll(first.InitializeAsync(ct), second.InitializeAsync(ct)).ConfigureAwait(false);
                    long rows = await ((DatabaseBase)first).ReadAsync(sql => sql.ScalarAsync("SELECT COUNT(*) FROM schema_migrations", Array.Empty<object?>()), ct).ConfigureAwait(false);
                    CoreAssert.Equal(7L, rows, "rows in schema_migrations");
                    CoreAssert.True(await second.PingAsync(ct).ConfigureAwait(false), "the database must answer");
                }
            }
        }

        private static Task ReleasedAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            // Databases with these versions exist. A change of the tables belongs into a new version.
            string[] expected = host.Kind == TestDatabaseEnum.Sqlite
                ? new string[] { "EA45C520254FB00B35C4E50BED9957589131BBC28E8F04D6CDA6ECFB9F05B0CE", "707E1B4A7468BC88D149ABF9565D2EFCA027803C8A166CD416E51F58E09279B5", "F302A12C80F55DDC5547388D7EA0340E35B6978297DF6F2638AE8C530D69AF04", "E79530EC0CEC8891D2A738F64CED5C51779D7D25317D09F247C73BCD478A7B92", "4C347F356785578F3AD1A8D16DE893B06661BB1DD20E55F6FE7046CE08DA009E" }
                : new string[] { "D9D43D70B074D2AA8CAF2B90F3762A149492EF2C4B959637B82F8FD2FCFA7247", "A82FFDF4AA17E0CCFA44B8D9C90A5D76BC8F3CD1799E74FD9AE313427B39E55C", "F302A12C80F55DDC5547388D7EA0340E35B6978297DF6F2638AE8C530D69AF04", "E79530EC0CEC8891D2A738F64CED5C51779D7D25317D09F247C73BCD478A7B92", "27DB1F57DA88BA2D5A9ED03844E182EE38D47B1DE093DF7B6EED8FBEEC35756C" };
            IReadOnlyList<string> actual = ((DatabaseBase)db).SchemaTexts().Take(5).Select(t => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(t.Replace("\r\n", "\n", StringComparison.Ordinal))))).ToList();
            CoreAssert.Equal(String.Join("\n", expected), String.Join("\n", actual), "published versions of the schema");
            return Task.CompletedTask;
        }

        private static async Task UpgradeAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            DatabaseHost old = await DatabaseHost.CreateAsync(host.Kind, ct).ConfigureAwait(false);
            await using (old.ConfigureAwait(false))
            {
                IDatabase first = old.Open();
                IDatabase second = old.Open();
                await using (first.ConfigureAwait(false))
                await using (second.ConfigureAwait(false))
                {
                    await first.InitializeAsync(ct).ConfigureAwait(false);
                    string tenant = (await TenantAsync(first, ct).ConfigureAwait(false)).Id;
                    Run plain = NewRun(tenant, "without a judge");
                    plain.Requests = 3;
                    plain.EarlierRequests = 4;
                    plain.EarlierInputTokens = 40;
                    plain.EarlierOutputTokens = 20;
                    plain.EarlierCostUsd = 1.5m;
                    plain.SubjectAccess = "api";
                    plain.EndpointHost = "ollama.com";
                    Run judged = NewRun(tenant, "with a judge");
                    judged.SubjectAccess = "api";
                    judged.Provider = "openai";
                    judged.EndpointHost = "models.internal";
                    judged.JudgeRequests = 2;
                    judged.JudgeInputTokens = 10;
                    judged.JudgeCostUsd = 0.25m;
                    judged.EarlierRequests = 6;
                    judged.EarlierInputTokens = 60;
                    judged.EarlierCostUsd = 2.5m;
                    plain = await first.Runs.CreateAsync(plain, ct).ConfigureAwait(false);
                    judged = await first.Runs.CreateAsync(judged, ct).ConfigureAwait(false);
                    // Version 2 counted checks that are for information too: 2 of 5 here, one of which passed.
                    Run counted = NewRun(tenant, "checks");
                    counted.State = RunStateEnum.Completed;
                    counted.ChecksTotal = 5;
                    counted.ChecksPassed = 3;
                    counted = await first.Runs.CreateAsync(counted, ct).ConfigureAwait(false);
                    Trial trial = await first.Trials.CreateAsync(new Trial { TenantId = tenant, RunId = counted.Id, CaseId = "c", Status = "graded", ChecksTotal = 5, ChecksPassed = 3 }, ct).ConfigureAwait(false);
                    foreach (string check in new string[] { "passed+", "passed+", "failed+", "passed-", "failed-" })
                        await first.Checks.CreateAsync(new Check { TenantId = tenant, RunId = counted.Id, TrialId = trial.Id, CaseId = "c", CheckKey = check, Status = check.Substring(0, 6), Required = check.EndsWith('+') }, ct).ConfigureAwait(false);
                    // Version 3 did not say how far the cases were.
                    int place = 0;
                    foreach (string status in new string[] { "graded", "error", "notRun", "notApplicable" })
                    {
                        RunCase row = await first.RunCases.CreateAsync(new RunCase { TenantId = tenant, RunId = counted.Id, Position = place++, CaseKey = status, Template = "t", Dimension = "output", SubDimension = "output.json", Kind = "standard", Status = status, TrialCount = 1 }, ct).ConfigureAwait(false);
                        if (status != "graded" && status != "error") continue;
                        Trial ran = await first.Trials.CreateAsync(new Trial { TenantId = tenant, RunId = counted.Id, CaseId = row.Id, CaseKey = status, Status = status }, ct).ConfigureAwait(false);
                        // Version 4 did not say which replies were cut off. Two requests of one trial count once, and those of a judge never.
                        foreach (string purpose in new string[] { "subject", "subject", "judge" })
                            await first.ModelRequests.CreateAsync(new ModelRequest { TenantId = tenant, RunId = counted.Id, TrialId = ran.Id, Purpose = purpose, FinishReason = status == "graded" || purpose == "judge" ? "length" : "stop" }, ct).ConfigureAwait(false);
                    }
                    await first.RunDimensions.CreateAsync(new RunDimension { TenantId = tenant, RunId = counted.Id, Dimension = "output", Name = "Output", Confidence = "low" }, ct).ConfigureAwait(false);
                    await first.RunSubDimensions.CreateAsync(new RunSubDimension { TenantId = tenant, RunId = counted.Id, Dimension = "output", SubDimension = "output.json", Confidence = "low" }, ct).ConfigureAwait(false);
                    // Back to the tables of version 1.
                    await ((DatabaseBase)first).WriteAsync(async sql =>
                    {
                        foreach (string column in new string[] { "earlier_judge_requests", "earlier_judge_input_tokens", "earlier_judge_output_tokens", "earlier_cost_without_judge_usd" }) await sql.ExecuteAsync("ALTER TABLE runs DROP COLUMN " + column).ConfigureAwait(false);
                        foreach (string table in new string[] { "run_dimensions", "run_subdimensions" })
                            foreach (string column in new string[] { "planned_cases", "completed_cases" }) await sql.ExecuteAsync("ALTER TABLE " + table + " DROP COLUMN " + column).ConfigureAwait(false);
                        await sql.ExecuteAsync("ALTER TABLE run_cases DROP COLUMN completed_trials").ConfigureAwait(false);
                        await sql.ExecuteAsync("ALTER TABLE run_cases DROP COLUMN truncated_trials").ConfigureAwait(false);
                        await sql.ExecuteAsync("ALTER TABLE run_cases DROP COLUMN prompt_too_long").ConfigureAwait(false);
                        foreach (string column in new string[] { "suite_versions", "quantization", "parameter_size", "context_tokens" }) await sql.ExecuteAsync("ALTER TABLE runs DROP COLUMN " + column).ConfigureAwait(false);
                        foreach (string table in new string[] { "run_test_sets", "test_change_sets", "test_changes" }) await sql.ExecuteAsync("DROP TABLE " + table).ConfigureAwait(false);
                        foreach (string column in new string[] { "factory_tests", "changes_hash", "changed_tests", "tests_stored", "suite_phrases" }) await sql.ExecuteAsync("ALTER TABLE runs DROP COLUMN " + column).ConfigureAwait(false);
                        foreach (string table in new string[] { "runs", "subjects" }) await sql.ExecuteAsync("ALTER TABLE " + table + " DROP COLUMN hardware").ConfigureAwait(false);
                        foreach (string table in new string[] { "run_cases", "trials" }) await sql.ExecuteAsync("ALTER TABLE " + table + " DROP COLUMN case_name").ConfigureAwait(false);
                        return await sql.ExecuteAsync("DELETE FROM schema_migrations WHERE version >= 2").ConfigureAwait(false);
                    }, ct).ConfigureAwait(false);
                    // Two servers that start at the same time upgrade it once.
                    await Task.WhenAll(first.InitializeAsync(ct), second.InitializeAsync(ct)).ConfigureAwait(false);
                    Run? a = await second.Runs.ReadAsync(TenantScope.All, plain.Id, ct).ConfigureAwait(false);
                    Run? b = await second.Runs.ReadAsync(TenantScope.All, judged.Id, ct).ConfigureAwait(false);
                    CoreAssert.True(a != null && a.Name == plain.Name && a.Requests == 3 && a.EarlierRequests == 4 && a.EarlierInputTokens == 40 && a.EarlierCostUsd == 1.5m, "the run without a judge keeps its numbers");
                    CoreAssert.True(a!.EarlierCostWithoutJudgeUsd == 1.5m && a.EarlierJudgeRequests == 0, "without a judge, both costs are the same: " + a.EarlierCostWithoutJudgeUsd);
                    CoreAssert.True(b != null && b.EarlierCostUsd == 2.5m && b.JudgeCostUsd == 0.25m && b.EarlierRequests == 6, "the run with a judge keeps its numbers");
                    CoreAssert.True(b!.EarlierCostWithoutJudgeUsd == null && b.TotalCostWithoutJudgeUsd == null && b.TotalCostUsd == 2.75m, "with a judge, the cost without it is unknown: " + b.EarlierCostWithoutJudgeUsd);
                    CoreAssert.True(a.Hardware == "Ollama Cloud" && b.Hardware == null, "the address of a known service names it, and that of another computer does not: " + a.Hardware + " " + b.Hardware);
                    Run scored = (await second.Runs.ReadAsync(TenantScope.All, counted.Id, ct).ConfigureAwait(false))!;
                    Trial scoredTrial = (await second.Trials.ReadAsync(TenantScope.All, trial.Id, ct).ConfigureAwait(false))!;
                    CoreAssert.Equal("3 2 3 2", scored.ChecksTotal + " " + scored.ChecksPassed + " " + scoredTrial.ChecksTotal + " " + scoredTrial.ChecksPassed, "only checks that are scored count");
                    RunDimension far = (await second.RunDimensions.EnumerateAsync(TenantScope.All, new RunDimensionFilter { ParentId = counted.Id }, false, ct).ConfigureAwait(false)).Objects.Single();
                    RunSubDimension part = (await second.RunSubDimensions.EnumerateAsync(TenantScope.All, new RunSubDimensionFilter { ParentId = counted.Id }, false, ct).ConfigureAwait(false)).Objects.Single();
                    CoreAssert.Equal("3 2 3 2", far.PlannedCases + " " + far.CompletedCases + " " + part.PlannedCases + " " + part.CompletedCases, "planned and completed cases");
                    CoreAssert.Equal("1 1 0 0", String.Join(" ", (await second.RunCases.EnumerateAsync(TenantScope.All, new RunCaseFilter { ParentId = counted.Id }, false, ct).ConfigureAwait(false)).Objects.Select(c => c.CompletedTrials)), "completed trials");
                    CoreAssert.Equal("1 0 0 0", String.Join(" ", (await second.RunCases.EnumerateAsync(TenantScope.All, new RunCaseFilter { ParentId = counted.Id }, false, ct).ConfigureAwait(false)).Objects.Select(c => c.TruncatedTrials)), "trials with a reply that was cut off");
                    CoreAssert.True(scored.SuiteVersions.Count == 0 && scored.Quantization == null && scored.ContextTokens == null, "what an old run did not record");
                    RunCase upgraded = (await second.RunCases.EnumerateAsync(TenantScope.All, new RunCaseFilter { ParentId = counted.Id }, false, ct).ConfigureAwait(false)).Objects.First();
                    CoreAssert.True(!upgraded.PromptTooLong, "an old run says nothing about prompts that did not fit");
                    CoreAssert.True(upgraded.CaseName == null && scored.SuitePhrases.Count == 0, "an old run has no names of cases");
                    upgraded.PromptTooLong = true;
                    upgraded.CaseName = "named";
                    await first.RunCases.UpdateAsync(upgraded, ct).ConfigureAwait(false);
                    CoreAssert.True((await second.RunCases.ReadAsync(TenantScope.All, upgraded.Id, ct).ConfigureAwait(false))!.PromptTooLong, "a prompt that did not fit can be written");
                    CoreAssert.Equal("named", (await second.RunCases.ReadAsync(TenantScope.All, upgraded.Id, ct).ConfigureAwait(false))!.CaseName, "the columns of version 6 can be written");
                    b.SuiteVersions["code"] = "5";
                    b.Quantization = "Q8_0";
                    b.EarlierJudgeRequests = 5;
                    await first.Runs.UpdateResultAsync(b, ct).ConfigureAwait(false);
                    CoreAssert.Equal(5L, (await second.Runs.ReadAsync(TenantScope.All, b.Id, ct).ConfigureAwait(false))!.EarlierJudgeRequests, "the new columns can be written");
                    b = (await second.Runs.ReadAsync(TenantScope.All, b.Id, ct).ConfigureAwait(false))!;
                    CoreAssert.True(b.SuiteVersions["code"] == "5" && b.Quantization == "Q8_0", "the columns of version 5 can be written");
                }
            }
        }

        private static async Task UpgradeEachAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            // The columns of a run that each version added.
            Dictionary<int, string[]> added = new Dictionary<int, string[]>
            {
                { 2, new string[] { "earlier_judge_requests", "earlier_judge_input_tokens", "earlier_judge_output_tokens", "earlier_cost_without_judge_usd" } },
                { 5, new string[] { "suite_versions", "quantization", "parameter_size", "context_tokens" } },
                { 6, new string[] { "factory_tests", "changes_hash", "changed_tests", "tests_stored", "suite_phrases" } },
                { 7, new string[] { "hardware" } }
            };
            for (int version = 1; version <= 6; version++)
            {
                DatabaseHost old = await DatabaseHost.CreateAsync(host.Kind, ct).ConfigureAwait(false);
                await using (old.ConfigureAwait(false))
                {
                    IDatabase first = old.Open();
                    IDatabase second = old.Open();
                    await using (first.ConfigureAwait(false))
                    await using (second.ConfigureAwait(false))
                    {
                        DatabaseBase raw = (DatabaseBase)first;
                        await raw.InitializeAsync(version, ct).ConfigureAwait(false);
                        CoreAssert.Equal(version, first.SchemaVersion, "the tables of an earlier server");
                        Tenant tenant = await TenantAsync(first, ct).ConfigureAwait(false);
                        Run run = NewRun(tenant.Id, "from version " + version);
                        run.State = RunStateEnum.Queued;
                        run.RequestDocument = JsonDocument.Parse("{\"subjectId\":\"x\",\"suiteIds\":[\"y\"]}").RootElement.Clone();
                        HashSet<string> later = added.Where(a => a.Key > version).SelectMany(a => a.Value).ToHashSet();
                        Table<Run> table = TableRegistry.For<Run>();
                        Table<Run> before = new Table<Run>(table.Name, table.Mode, table.Columns.Where(c => !later.Contains(c.Name)).ToList());
                        await raw.WriteAsync(async sql =>
                        {
                            await TableSql.InsertAsync(sql, before, new List<Run> { run }).ConfigureAwait(false);
                            return true;
                        }, ct).ConfigureAwait(false);
                        await Task.WhenAll(first.InitializeAsync(ct), second.InitializeAsync(ct)).ConfigureAwait(false);
                        CoreAssert.Equal(7, second.SchemaVersion, "after the upgrade from version " + version);
                        Run? read = await second.Runs.ReadAsync(TenantScope.For(tenant.Id), run.Id, ct).ConfigureAwait(false);
                        CoreAssert.True(read != null && read.Name == run.Name && read.State == RunStateEnum.Queued, "the run of version " + version + " is there");
                        CoreAssert.True(read!.FactoryTests == FactoryTestsEnum.Original && read.ChangesHash == null && read.ChangedTests.Count < 1 && !read.TestsStored, "a run of version " + version + " used the original tests");
                        CoreAssert.Equal(0, (await second.TestSets.ReadOfRunAsync(run.Id, ct).ConfigureAwait(false)).Count, "sets of a run of version " + version);
                        TestSet set = NewSet(tenant.Id, "after");
                        await first.ApplyAsync(new WriteBatch().UseTestSets(run, new List<TestSet> { set }), ct).ConfigureAwait(false);
                        CoreAssert.Equal("after", (await second.TestSets.ReadOfRunAsync(run.Id, ct).ConfigureAwait(false)).Single().Files["a.json"], "the new tables work after version " + version);
                    }
                }
            }
        }

        private static TestSet NewSet(string tenantId, string text)
        {
            return new TestSet { TenantId = tenantId, Name = "suite " + text, Hash = "hash of " + text, Files = new Dictionary<string, string> { { "a.json", text } } };
        }

        private static async Task<Run> EndedAsync(IDatabase db, string tenantId, IReadOnlyList<TestSet> sets, CancellationToken ct)
        {
            Run run = NewRun(tenantId, "with sets");
            run.State = RunStateEnum.Completed;
            await db.ApplyAsync(new WriteBatch().Add(new List<Run> { run }).UseTestSets(run, sets), ct).ConfigureAwait(false);
            return run;
        }

        private static async Task TestSetsAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            string a = (await TenantAsync(db, ct).ConfigureAwait(false)).Id;
            string b = (await TenantAsync(db, ct).ConfigureAwait(false)).Id;
            async Task<long> StoredAsync(string tenant) => (await db.TestSets.EnumerateAsync(TenantScope.For(tenant), new EnumerationQuery(), false, ct).ConfigureAwait(false)).TotalRecords;
            Run one = await EndedAsync(db, a, new List<TestSet> { NewSet(a, "x"), NewSet(a, "y") }, ct).ConfigureAwait(false);
            Run two = await EndedAsync(db, a, new List<TestSet> { NewSet(a, "y"), NewSet(a, "z") }, ct).ConfigureAwait(false);
            Run other = await EndedAsync(db, b, new List<TestSet> { NewSet(b, "y") }, ct).ConfigureAwait(false);
            CoreAssert.Equal(3L, await StoredAsync(a).ConfigureAwait(false), "equal sets of a tenant are stored once");
            CoreAssert.Equal(1L, await StoredAsync(b).ConfigureAwait(false), "another tenant has its own");
            CoreAssert.Equal("x y", String.Join(" ", (await db.TestSets.ReadOfRunAsync(one.Id, ct).ConfigureAwait(false)).Select(s => s.Files["a.json"])), "in the order of the run");
            CoreAssert.Equal("y z", String.Join(" ", (await db.TestSets.ReadOfRunAsync(two.Id, ct).ConfigureAwait(false)).Select(s => s.Files["a.json"])), "in the order of the other run");
            CoreAssert.True((await db.TestSets.EnumerateAsync(TenantScope.For(a), new EnumerationQuery(), false, ct).ConfigureAwait(false)).Objects.All(s => s.Files.Count < 1), "a list leaves out the files");
            CoreAssert.True(await db.Runs.DeleteEndedAsync(one.Id, ct).ConfigureAwait(false), "the first run is deleted");
            CoreAssert.Equal(2L, await StoredAsync(a).ConfigureAwait(false), "only the set that nobody else uses goes");
            CoreAssert.Equal("y z", String.Join(" ", (await db.TestSets.ReadOfRunAsync(two.Id, ct).ConfigureAwait(false)).Select(s => s.Files["a.json"])), "the other run keeps its sets");
            CoreAssert.True(await db.Runs.DeleteEndedAsync(two.Id, ct).ConfigureAwait(false), "the second run is deleted");
            CoreAssert.Equal(0L, await StoredAsync(a).ConfigureAwait(false), "the last run takes its sets along");
            CoreAssert.Equal(1L, await StoredAsync(b).ConfigureAwait(false), "the set of the other tenant stays");
            bool refused = false;
            try
            {
                await db.ApplyAsync(new WriteBatch().UseTestSets(other, new List<TestSet> { NewSet(a, "q") }), ct).ConfigureAwait(false);
            }
            catch (InvalidOperationException)
            {
                refused = true;
            }
            CoreAssert.True(refused, "a run cannot use a set of another tenant");
            await db.Tenants.DeleteAsync(TenantScope.All, b, ct).ConfigureAwait(false);
            CoreAssert.Equal(0L, await StoredAsync(b).ConfigureAwait(false), "sets go with their tenant");
            // Runs come and go with the same sets at the same time. None may lose a set, and none may stay behind.
            List<TestSet> Sets(int i) => i % 2 == 0 ? new List<TestSet> { NewSet(a, "p"), NewSet(a, "q") } : new List<TestSet> { NewSet(a, "q"), NewSet(a, "p") };
            await Task.WhenAll(Enumerable.Range(0, 6).Select(async w =>
            {
                for (int i = 0; i < 15; i++)
                {
                    Run run = await EndedAsync(db, a, Sets(w), ct).ConfigureAwait(false);
                    CoreAssert.Equal(2, (await db.TestSets.ReadOfRunAsync(run.Id, ct).ConfigureAwait(false)).Count, "sets of a run while others are deleted");
                    CoreAssert.True(await db.Runs.DeleteEndedAsync(run.Id, ct).ConfigureAwait(false), "deleted while others are created");
                }
            })).ConfigureAwait(false);
            CoreAssert.Equal(0L, await StoredAsync(a).ConfigureAwait(false), "nothing stays behind");
        }

        private static async Task TestChangesAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            string a = (await TenantAsync(db, ct).ConfigureAwait(false)).Id;
            string b = (await TenantAsync(db, ct).ConfigureAwait(false)).Id;
            StoredTestChange Change(string tenant) => new StoredTestChange { TenantId = tenant, TestId = "code.bug", Suite = "code", BaseVersion = 3, Hash = "h", Template = "{}", SizeChars = 2 };
            StoredTestChange first = await db.TestChanges.CreateAsync(Change(a), ct).ConfigureAwait(false);
            await db.TestChanges.CreateAsync(Change(b), ct).ConfigureAwait(false);
            await ServerAssert.CodeAsync(ErrorCodes.Conflict, () => db.TestChanges.CreateAsync(Change(a), ct), "a second change of the same test").ConfigureAwait(false);
            StoredTestChange listed = (await db.TestChanges.EnumerateAsync(TenantScope.For(a), new EnumerationQuery(), false, ct).ConfigureAwait(false)).Objects.Single();
            CoreAssert.True(listed.Id == first.Id && listed.Template == null, "a list leaves out the text");
            CoreAssert.True(await db.TestChanges.ReadAsync(TenantScope.For(b), first.Id, ct).ConfigureAwait(false) == null, "another tenant does not see it");
        }

        private static async Task NewerSchemaAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            DatabaseHost fresh = await DatabaseHost.CreateAsync(host.Kind, ct).ConfigureAwait(false);
            await using (fresh.ConfigureAwait(false))
            {
                IDatabase first = fresh.Open();
                await using (first.ConfigureAwait(false))
                {
                    await first.InitializeAsync(ct).ConfigureAwait(false);
                    await ((DatabaseBase)first).WriteAsync(sql => sql.ExecuteAsync("INSERT INTO schema_migrations (version, name, applied_utc) VALUES (@p0, @p1, @p2)", 999, "future", Require.Now()), ct).ConfigureAwait(false);
                    try
                    {
                        await first.InitializeAsync(ct).ConfigureAwait(false);
                    }
                    catch (InvalidOperationException e)
                    {
                        CoreAssert.True(e.Message.Contains("999", StringComparison.Ordinal), "the message must name the version: " + e.Message);
                        return;
                    }
                    throw new InvalidOperationException("A newer schema was accepted.");
                }
            }
        }

        private static async Task RoundTripAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            Dictionary<string, string> references = new Dictionary<string, string>();
            references["TenantId"] = (await TenantAsync(db, ct).ConfigureAwait(false)).Id;
            references["UserId"] = (await db.Users.CreateAsync(SampleRecords.Create<User>(references, 90), ct).ConfigureAwait(false)).Id;
            references["SubjectId"] = (await db.Subjects.CreateAsync(SampleRecords.Create<Subject>(references, 91), ct).ConfigureAwait(false)).Id;
            references["SuiteId"] = (await db.Suites.CreateAsync(SampleRecords.Create<Suite>(references, 92), ct).ConfigureAwait(false)).Id;
            references["PackId"] = (await db.Packs.CreateAsync(SampleRecords.Create<Pack>(references, 93), ct).ConfigureAwait(false)).Id;
            references["RunnerId"] = (await db.Runners.CreateAsync(SampleRecords.Create<Runner>(references, 94), ct).ConfigureAwait(false)).Id;
            references["PayloadId"] = (await db.Payloads.CreateAsync(SampleRecords.Create<Payload>(references, 95), ct).ConfigureAwait(false)).Id;
            references["RunId"] = (await db.Runs.CreateAsync(SampleRecords.Create<Run>(references, 96), ct).ConfigureAwait(false)).Id;
            references["BaselineRunId"] = references["RunId"];
            references["CandidateRunId"] = references["RunId"];

            int tables = 0;
            MethodInfo check = typeof(DatabaseTests).GetMethod(nameof(RoundTripOneAsync), BindingFlags.NonPublic | BindingFlags.Static)!;
            foreach (PropertyInfo property in typeof(IDatabase).GetProperties())
            {
                Type? methods = property.PropertyType.GetInterfaces().Append(property.PropertyType).FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEntityMethods<>));
                if (methods == null) continue;
                await ((Task)check.MakeGenericMethod(methods.GetGenericArguments()[0]).Invoke(null, new object?[] { property.GetValue(db), references, ct })!).ConfigureAwait(false);
                tables++;
            }
            CoreAssert.Equal(47, tables, "tables checked");
        }

        private static async Task RoundTripOneAsync<T>(IEntityMethods<T> methods, Dictionary<string, string> references, CancellationToken ct) where T : class, IEntity, new()
        {
            T created = await methods.CreateAsync(SampleRecords.Create<T>(references, 1), ct).ConfigureAwait(false);
            Same(created, await methods.ReadAsync(TenantScope.All, created.Id, ct).ConfigureAwait(false), "create");
            T changed = SampleRecords.Create<T>(references, 2);
            changed.Id = created.Id;
            changed.CreatedUtc = created.CreatedUtc;
            CoreAssert.True(await methods.UpdateAsync(changed, ct).ConfigureAwait(false), typeof(T).Name + " must be updated");
            Same(changed, await methods.ReadAsync(TenantScope.All, created.Id, ct).ConfigureAwait(false), "update");
        }

        private static void Same<T>(T expected, T? actual, string step) where T : class
        {
            if (actual == null) throw new InvalidOperationException(typeof(T).Name + " was not found after " + step + ".");
            Dictionary<string, string> values = SampleRecords.Describe(actual);
            foreach (KeyValuePair<string, string> item in SampleRecords.Describe(expected)) CoreAssert.Equal(item.Value, values[item.Key], typeof(T).Name + "." + item.Key + " after " + step);
        }

        private static async Task NullsAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            Tenant tenant = await TenantAsync(db, ct).ConfigureAwait(false);
            Run run = await db.Runs.CreateAsync(NewRun(tenant.Id, "nulls"), ct).ConfigureAwait(false);
            Same(run, await db.Runs.ReadAsync(TenantScope.For(tenant.Id), run.Id, ct).ConfigureAwait(false), "create");
            Trial trial = await db.Trials.CreateAsync(new Trial { TenantId = tenant.Id, RunId = run.Id, CaseId = "cas_1", Error = "a\0b" }, ct).ConfigureAwait(false);
            Trial? read = await db.Trials.ReadAsync(TenantScope.All, trial.Id, ct).ConfigureAwait(false);
            CoreAssert.Equal("a\uFFFDb", read!.Error, "a zero character, which PostgreSQL cannot store");
            CoreAssert.True(await db.Trials.ReadAsync(TenantScope.All, "", ct).ConfigureAwait(false) == null, "an empty id finds nothing");
        }

        private static async Task TenantScopeAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            Tenant a = await TenantAsync(db, ct).ConfigureAwait(false);
            Tenant b = await TenantAsync(db, ct).ConfigureAwait(false);
            Run run = await db.Runs.CreateAsync(NewRun(a.Id, "of a"), ct).ConfigureAwait(false);
            CoreAssert.True(await db.Runs.ReadAsync(TenantScope.For(b.Id), run.Id, ct).ConfigureAwait(false) == null, "read from another tenant");
            CoreAssert.Equal(0L, (await db.Runs.EnumerateAsync(TenantScope.For(b.Id), new RunFilter(), false, ct).ConfigureAwait(false)).TotalRecords, "list from another tenant");
            CoreAssert.Equal(0L, await db.Runs.CountAsync(TenantScope.For(b.Id), new RunFilter(), ct).ConfigureAwait(false), "count from another tenant");
            CoreAssert.Equal(0L, await db.Runs.DeleteManyAsync(TenantScope.For(b.Id), new RunFilter(), ct).ConfigureAwait(false), "delete many from another tenant");
            CoreAssert.True(!await db.Runs.DeleteAsync(TenantScope.For(b.Id), run.Id, ct).ConfigureAwait(false), "delete from another tenant");
            CoreAssert.True(await db.Runs.ReadAsync(TenantScope.For(a.Id), run.Id, ct).ConfigureAwait(false) != null, "the owner still has it");

            Profile shared = await db.Profiles.CreateAsync(new Profile { BuiltIn = true, Name = "shared " + a.Id }, ct).ConfigureAwait(false);
            CoreAssert.True(await db.Profiles.ReadAsync(TenantScope.For(b.Id), shared.Id, ct).ConfigureAwait(false) != null, "built-in records are visible to every tenant");
            CoreAssert.True(!await db.Profiles.DeleteAsync(TenantScope.For(b.Id), shared.Id, ct).ConfigureAwait(false), "a tenant cannot delete a built-in record");
            AuditEvent server = await db.AuditEvents.CreateAsync(new AuditEvent { EventType = "x", Outcome = "success" }, ct).ConfigureAwait(false);
            CoreAssert.True(await db.AuditEvents.ReadAsync(TenantScope.For(b.Id), server.Id, ct).ConfigureAwait(false) == null, "events of the server itself are hidden from tenants");
        }

        private static async Task PagingAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            Tenant tenant = await TenantAsync(db, ct).ConfigureAwait(false);
            TenantScope scope = TenantScope.For(tenant.Id);
            DateTime start = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
            List<Run> runs = new List<Run>();
            for (int i = 0; i < 23; i++)
            {
                // Many equal and missing values, so that ties are broken by id.
                Run run = NewRun(tenant.Id, "name " + i % 3);
                run.CreatedUtc = start.AddSeconds(i % 5);
                run.OverallScore = i % 4 == 0 ? null : i % 3 / 10.0;
                run.EstimatedCostUsd = i % 6 == 0 ? null : 0.10000001m * (i % 7);
                run.DurationMs = i % 5 == 0 ? null : i % 2;
                run.StartedUtc = i % 3 == 0 ? null : start.AddHours(i % 4);
                run.OutputTokens = i % 2;
                run.State = Enum.GetValues<RunStateEnum>()[i % Enum.GetValues<RunStateEnum>().Length];
                runs.Add(run);
            }
            await db.Runs.CreateManyAsync(runs, ct).ConfigureAwait(false);
            foreach (EnumerationOrderEnum order in Enum.GetValues<EnumerationOrderEnum>())
            {
                if (order.ToString().StartsWith("Position", StringComparison.Ordinal)) continue;
                List<string> whole = (await db.Runs.EnumerateAsync(scope, new RunFilter { Ordering = order }, false, ct).ConfigureAwait(false)).Objects.Select(r => r.Id).ToList();
                CoreAssert.Equal(23, whole.Distinct().Count(), order + " returns every record");
                foreach (int size in new int[] { 1, 4, 22, 23, 24 })
                {
                    List<string> paged = new List<string>();
                    string? token = null;
                    do
                    {
                        EnumerationResult<Run> page = await db.Runs.EnumerateAsync(scope, new RunFilter { Ordering = order, MaxResults = size, ContinuationToken = token }, false, ct).ConfigureAwait(false);
                        paged.AddRange(page.Objects.Select(r => r.Id));
                        CoreAssert.Equal(23L, page.TotalRecords, order + " total");
                        CoreAssert.Equal(23L - paged.Count, page.RecordsRemaining, order + " remaining with pages of " + size);
                        CoreAssert.Equal(paged.Count == 23, page.EndOfResults, order + " end with pages of " + size);
                        token = page.ContinuationToken;
                        CoreAssert.Equal(page.EndOfResults, token == null, order + " token");
                    }
                    while (token != null);
                    CoreAssert.Equal(String.Join(",", whole), String.Join(",", paged), order + " with pages of " + size);
                }
                EnumerationResult<Run> skipped = await db.Runs.EnumerateAsync(scope, new RunFilter { Ordering = order, MaxResults = 5, Skip = 20 }, false, ct).ConfigureAwait(false);
                CoreAssert.Equal(String.Join(",", whole.Skip(20)), String.Join(",", skipped.Objects.Select(r => r.Id)), order + " with skip");
            }
            List<double?> scores = (await db.Runs.EnumerateAsync(scope, new RunFilter { Ordering = EnumerationOrderEnum.ScoreDescending }, false, ct).ConfigureAwait(false)).Objects.Select(r => r.OverallScore).ToList();
            CoreAssert.True(scores.Take(17).All(s => s != null) && scores.Skip(17).All(s => s == null), "missing scores come last in descending order");
            EnumerationResult<Run> beyond = await db.Runs.EnumerateAsync(scope, new RunFilter { Skip = 100 }, false, ct).ConfigureAwait(false);
            CoreAssert.True(beyond.Objects.Count == 0 && beyond.EndOfResults && beyond.ContinuationToken == null && beyond.RecordsRemaining == 0, "skipping past the end gives an empty last page");
        }

        private static async Task PagingChangesAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            Tenant tenant = await TenantAsync(db, ct).ConfigureAwait(false);
            TenantScope scope = TenantScope.For(tenant.Id);
            DateTime start = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
            List<Run> runs = Enumerable.Range(0, 9).Select(i => new Run { TenantId = tenant.Id, Name = "r" + i, CreatedUtc = start.AddSeconds(i) }).ToList();
            await db.Runs.CreateManyAsync(runs, ct).ConfigureAwait(false);
            EnumerationResult<Run> first = await db.Runs.EnumerateAsync(scope, new RunFilter { MaxResults = 3 }, false, ct).ConfigureAwait(false);
            CoreAssert.Equal("r8,r7,r6", String.Join(",", first.Objects.Select(r => r.Name)), "first page");
            await db.Runs.DeleteAsync(scope, first.Objects[2].Id, ct).ConfigureAwait(false);
            await db.Runs.CreateAsync(new Run { TenantId = tenant.Id, Name = "new", CreatedUtc = start.AddDays(1) }, ct).ConfigureAwait(false);
            EnumerationResult<Run> second = await db.Runs.EnumerateAsync(scope, new RunFilter { MaxResults = 3, ContinuationToken = first.ContinuationToken }, false, ct).ConfigureAwait(false);
            CoreAssert.Equal("r5,r4,r3", String.Join(",", second.Objects.Select(r => r.Name)), "second page");
            CoreAssert.Equal(3L, second.RecordsRemaining, "remaining");
        }

        private static async Task ActiveFirstAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            Tenant tenant = await TenantAsync(db, ct).ConfigureAwait(false);
            TenantScope scope = TenantScope.For(tenant.Id);
            DateTime start = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
            // The oldest records are the ones that nobody started yet.
            List<Run> runs = Enum.GetValues<RunStateEnum>().Where(s => !RunStates.Ended.Contains(s)).Select((s, i) => new Run { TenantId = tenant.Id, Name = s.ToString(), State = s, CreatedUtc = start.AddSeconds(i) }).ToList();
            CoreAssert.Equal(6, runs.Count, "states that have not ended");
            for (int i = 0; i < 40; i++) runs.Add(new Run { TenantId = tenant.Id, Name = "ended " + i, State = RunStates.Ended[i % 4], CreatedUtc = start.AddDays(1).AddSeconds(i), StartedUtc = start.AddDays(1) });
            await db.Runs.CreateManyAsync(runs, ct).ConfigureAwait(false);
            RunFilter filter = new RunFilter { Ordering = EnumerationOrderEnum.ActiveDescending, MaxResults = 10 };
            EnumerationResult<Run> first = await db.Runs.EnumerateAsync(scope, filter, false, ct).ConfigureAwait(false);
            CoreAssert.Equal("Cancelling,Paused,Pausing,Running,WaitingForRunner,Queued,ended 39,ended 38,ended 37,ended 36", String.Join(",", first.Objects.Select(r => r.Name)), "first page");
            List<Run> up = (await db.Runs.EnumerateAsync(scope, new RunFilter { Ordering = EnumerationOrderEnum.ActiveAscending }, false, ct).ConfigureAwait(false)).Objects;
            CoreAssert.True(up[0].Name == "ended 0" && up[45].Name == "Cancelling", "the other direction is the exact reverse");

            List<Run> open = (await db.Runs.EnumerateAsync(scope, new RunFilter { StateGroup = RunStateGroupEnum.Open }, false, ct).ConfigureAwait(false)).Objects;
            CoreAssert.True(open.Count == 6 && open.All(r => !RunStates.Ended.Contains(r.State)), "runs that have not ended: " + open.Count);
            List<Run> bad = (await db.Runs.EnumerateAsync(scope, new RunFilter { StateGroup = RunStateGroupEnum.Unsuccessful }, false, ct).ConfigureAwait(false)).Objects;
            CoreAssert.True(bad.Count == 20 && bad.All(r => r.State == RunStateEnum.Failed || r.State == RunStateEnum.Incomplete), "runs that failed or are incomplete: " + bad.Count);
            CoreAssert.Equal(10, (await db.Runs.EnumerateAsync(scope, new RunFilter { StateGroup = RunStateGroupEnum.Unsuccessful, State = RunStateEnum.Failed }, false, ct).ConfigureAwait(false)).Objects.Count, "a group and a state");

            // Counters are stored only for the attempt that is in progress.
            Run going = runs.Single(r => r.State == RunStateEnum.Running);
            going.CompletedTrials = 7;
            going.OutputTokens = 70;
            going.JudgeCostUsd = null;
            going.Name = "changed";
            CoreAssert.True(await db.Runs.UpdateCountersAsync(going, ct).ConfigureAwait(false), "counters of a run in progress");
            Run read = (await db.Runs.ReadAsync(scope, going.Id, ct).ConfigureAwait(false))!;
            CoreAssert.True(read.CompletedTrials == 7 && read.OutputTokens == 70 && read.JudgeCostUsd == null && read.Name == "Running", "only counters change");
            going.Name = "Running";
            going.Epoch++;
            CoreAssert.True(!await db.Runs.UpdateCountersAsync(going, ct).ConfigureAwait(false), "another attempt");
            going.Epoch--;
            CoreAssert.True(!await db.Runs.UpdateCountersAsync(runs[^1], ct).ConfigureAwait(false), "a run that ended");

            // A run that ends between two pages moves to its place by time. No other record is lost or repeated.
            await db.Runs.TransitionAsync(runs[2].Id, new List<RunStateEnum> { RunStateEnum.Running }, RunStateEnum.Failed, false, ct).ConfigureAwait(false);
            await db.Runs.CreateAsync(new Run { TenantId = tenant.Id, Name = "new", CreatedUtc = start.AddDays(2) }, ct).ConfigureAwait(false);
            List<string> names = first.Objects.Select(r => r.Name).ToList();
            string? token = first.ContinuationToken;
            while (token != null)
            {
                EnumerationResult<Run> page = await db.Runs.EnumerateAsync(scope, new RunFilter { Ordering = EnumerationOrderEnum.ActiveDescending, MaxResults = 10, ContinuationToken = token }, false, ct).ConfigureAwait(false);
                names.AddRange(page.Objects.Select(r => r.Name));
                token = page.ContinuationToken;
            }
            CoreAssert.Equal(1, names.Count(n => n == "ended 36"), "the last record of a page is not repeated");
            CoreAssert.True(Enumerable.Range(0, 40).All(i => names.Count(n => n == "ended " + i) == 1), "every ended run once");
            string created = (await db.Runs.EnumerateAsync(scope, new RunFilter { MaxResults = 1 }, false, ct).ConfigureAwait(false)).ContinuationToken!;
            await ServerAssert.CodeAsync(ErrorCodes.InvalidContinuationToken, () => db.Runs.EnumerateAsync(scope, new RunFilter { ContinuationToken = created, Ordering = EnumerationOrderEnum.ActiveDescending }, false, ct), "token of another order").ConfigureAwait(false);
            await ServerAssert.CodeAsync(ErrorCodes.ValidationFailed, () => db.Tenants.EnumerateAsync(scope, new TenantFilter { Ordering = EnumerationOrderEnum.ActiveDescending }, false, ct), "a list without states").ConfigureAwait(false);
        }

        private static async Task PagingInputAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            CoreAssert.Equal(1, new RunFilter { MaxResults = 0 }.MaxResults, "smallest page");
            CoreAssert.Equal(1, new RunFilter { MaxResults = Int32.MinValue }.MaxResults, "negative page");
            CoreAssert.Equal(1000, new RunFilter { MaxResults = 1001 }.MaxResults, "largest page");
            CoreAssert.Equal(0, new RunFilter { Skip = -1 }.Skip, "negative skip");
            Tenant tenant = await TenantAsync(db, ct).ConfigureAwait(false);
            TenantScope scope = TenantScope.For(tenant.Id);
            await db.Runs.CreateManyAsync(new List<Run> { NewRun(tenant.Id, "a"), NewRun(tenant.Id, "b") }, ct).ConfigureAwait(false);
            string good = (await db.Runs.EnumerateAsync(scope, new RunFilter { MaxResults = 1 }, false, ct).ConfigureAwait(false)).ContinuationToken!;
            foreach (string bad in new string[] { "x", "!!!!", "W10", "bnVsbA", good + "AAAA", good.Substring(4), "o5" })
            {
                await ServerAssert.CodeAsync(ErrorCodes.InvalidContinuationToken, () => db.Runs.EnumerateAsync(scope, new RunFilter { ContinuationToken = bad }, false, ct), "token " + bad).ConfigureAwait(false);
            }
            await ServerAssert.CodeAsync(ErrorCodes.InvalidContinuationToken, () => db.Runs.EnumerateAsync(scope, new RunFilter { ContinuationToken = good, Ordering = EnumerationOrderEnum.NameAscending }, false, ct), "token of another order").ConfigureAwait(false);
            await ServerAssert.CodeAsync(ErrorCodes.ValidationFailed, () => db.Tenants.EnumerateAsync(scope, new TenantFilter { Ordering = EnumerationOrderEnum.ScoreAscending }, false, ct), "an order the table does not have").ConfigureAwait(false);
        }

        private static async Task FiltersAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            Tenant tenant = await TenantAsync(db, ct).ConfigureAwait(false);
            TenantScope scope = TenantScope.For(tenant.Id);
            DateTime start = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
            Run one = new Run { TenantId = tenant.Id, Name = "Alpha 100%", Model = "GPT", State = RunStateEnum.Completed, OverallScore = 0.5, CreatedUtc = start, Pinned = true };
            Run two = new Run { TenantId = tenant.Id, Name = "alpha_beta", Model = "gpt", State = RunStateEnum.WaitingForRunner, OverallScore = 0.9, CreatedUtc = start.AddDays(1) };
            Run three = new Run { TenantId = tenant.Id, Name = "gam\\ma", CreatedUtc = start.AddDays(2) };
            await db.Runs.CreateManyAsync(new List<Run> { one, two, three }, ct).ConfigureAwait(false);
            one.Labels = new Dictionary<string, string> { { "team", "red" }, { "tier", "1" } };
            await db.Runs.UpdateDetailsAsync(one, ct).ConfigureAwait(false);
            async Task Check(string expected, RunFilter filter, string what)
            {
                filter.Ordering = EnumerationOrderEnum.CreatedAscending;
                EnumerationResult<Run> page = await db.Runs.EnumerateAsync(scope, filter, false, ct).ConfigureAwait(false);
                CoreAssert.Equal(expected, String.Join("|", page.Objects.Select(r => r.Name)), what);
                CoreAssert.Equal(page.TotalRecords, await db.Runs.CountAsync(scope, filter, ct).ConfigureAwait(false), what + ", count");
            }
            await Check("Alpha 100%|alpha_beta", new RunFilter { Search = "ALPHA" }, "search ignores case").ConfigureAwait(false);
            await Check("Alpha 100%", new RunFilter { Search = "0%" }, "% is text").ConfigureAwait(false);
            await Check("alpha_beta", new RunFilter { Search = "_" }, "_ is text").ConfigureAwait(false);
            await Check("gam\\ma", new RunFilter { Search = "\\" }, "a backslash is text").ConfigureAwait(false);
            await Check("", new RunFilter { Search = "' OR 1=1 --" }, "a quote is text").ConfigureAwait(false);
            await Check("alpha_beta", new RunFilter { State = RunStateEnum.WaitingForRunner }, "enumeration").ConfigureAwait(false);
            await Check("Alpha 100%", new RunFilter { Pinned = true }, "true").ConfigureAwait(false);
            await Check("alpha_beta|gam\\ma", new RunFilter { Pinned = false }, "false").ConfigureAwait(false);
            await Check("Alpha 100%", new RunFilter { Model = "GPT" }, "exact text").ConfigureAwait(false);
            await Check("alpha_beta", new RunFilter { MinOverallScore = 0.6 }, "lowest score").ConfigureAwait(false);
            await Check("Alpha 100%", new RunFilter { MaxOverallScore = 0.5 }, "highest score is inclusive").ConfigureAwait(false);
            await Check("alpha_beta", new RunFilter { CreatedAfterUtc = start.AddDays(1), CreatedBeforeUtc = start.AddDays(2) }, "the range includes its start only").ConfigureAwait(false);
            await Check("Alpha 100%", new RunFilter { LabelName = "team" }, "label name").ConfigureAwait(false);
            await Check("Alpha 100%", new RunFilter { LabelName = "tier", LabelValue = "1" }, "label and value").ConfigureAwait(false);
            await Check("", new RunFilter { LabelName = "team", LabelValue = "1" }, "value of another label").ConfigureAwait(false);
            await Check("", new RunFilter { Search = "alpha", State = RunStateEnum.Failed }, "filters combine").ConfigureAwait(false);
        }

        private static async Task ConflictsAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            Tenant a = await TenantAsync(db, ct).ConfigureAwait(false);
            Tenant b = await TenantAsync(db, ct).ConfigureAwait(false);
            await db.Secrets.CreateAsync(new Secret { TenantId = a.Id, Name = "key" }, ct).ConfigureAwait(false);
            await db.Secrets.CreateAsync(new Secret { TenantId = b.Id, Name = "key" }, ct).ConfigureAwait(false);
            await ServerAssert.CodeAsync(ErrorCodes.Conflict, () => db.Secrets.CreateManyAsync(new List<Secret> { new Secret { TenantId = a.Id, Name = "other" }, new Secret { TenantId = a.Id, Name = "key" } }, ct), "same name").ConfigureAwait(false);
            CoreAssert.Equal(1L, await db.Secrets.CountAsync(TenantScope.For(a.Id), new SecretFilter(), ct).ConfigureAwait(false), "nothing of the failed call is stored");
            await ServerAssert.CodeAsync(ErrorCodes.Conflict, () => db.Trials.CreateAsync(new Trial { TenantId = a.Id, RunId = "run_missing", CaseId = "x" }, ct), "missing parent").ConfigureAwait(false);
            CoreAssert.True(!await db.Secrets.UpdateAsync(new Secret { TenantId = a.Id, Name = "gone" }, ct).ConfigureAwait(false), "updating a missing record reports it");
        }

        private static async Task CascadeAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            Tenant tenant = await TenantAsync(db, ct).ConfigureAwait(false);
            Run run = await db.Runs.CreateAsync(NewRun(tenant.Id, "a"), ct).ConfigureAwait(false);
            Run other = await db.Runs.CreateAsync(NewRun(tenant.Id, "b"), ct).ConfigureAwait(false);
            Trial trial = await db.Trials.CreateAsync(new Trial { TenantId = tenant.Id, RunId = run.Id, CaseId = "x" }, ct).ConfigureAwait(false);
            Trial kept = await db.Trials.CreateAsync(new Trial { TenantId = tenant.Id, RunId = other.Id, CaseId = "x" }, ct).ConfigureAwait(false);
            await db.AuditEvents.CreateAsync(new AuditEvent { TenantId = tenant.Id, EventType = "x", Outcome = "success" }, ct).ConfigureAwait(false);
            await db.Runs.DeleteAsync(TenantScope.All, run.Id, ct).ConfigureAwait(false);
            CoreAssert.True(await db.Trials.ReadAsync(TenantScope.All, trial.Id, ct).ConfigureAwait(false) == null, "trials go with their run");
            CoreAssert.True(await db.Trials.ReadAsync(TenantScope.All, kept.Id, ct).ConfigureAwait(false) != null, "trials of another run stay");
            await db.Tenants.DeleteAsync(TenantScope.All, tenant.Id, ct).ConfigureAwait(false);
            CoreAssert.True(await db.Runs.ReadAsync(TenantScope.All, other.Id, ct).ConfigureAwait(false) == null, "runs go with their tenant");
            CoreAssert.Equal(1L, await db.AuditEvents.CountAsync(TenantScope.For(tenant.Id), new AuditEventFilter(), ct).ConfigureAwait(false), "audit events outlive the tenant");
        }

        private static async Task TransitionsAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            Tenant tenant = await TenantAsync(db, ct).ConfigureAwait(false);
            Run run = await db.Runs.CreateAsync(NewRun(tenant.Id, "a"), ct).ConfigureAwait(false);
            Run?[] results = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => db.Runs.TransitionAsync(run.Id, RunStates.Waiting, RunStateEnum.Running, true, ct))).ConfigureAwait(false);
            CoreAssert.Equal(1, results.Count(r => r != null), "winners");
            Run winner = results.First(r => r != null)!;
            CoreAssert.Equal(RunStateEnum.Running, winner.State, "state");
            CoreAssert.Equal(1, winner.Epoch, "epoch");
            CoreAssert.True(await db.Runs.TransitionAsync("run_missing", RunStates.Waiting, RunStateEnum.Running, false, ct).ConfigureAwait(false) == null, "a missing run");
            CoreAssert.Equal(1L, await db.Runs.CountAsync(TenantScope.For(tenant.Id), RunStates.Active, ct).ConfigureAwait(false), "active runs");
            CoreAssert.Equal(0L, await db.Runs.CountAsync(TenantScope.For(tenant.Id), new List<RunStateEnum>(), ct).ConfigureAwait(false), "no states match nothing");
        }

        private static async Task BatchesAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            Tenant tenant = await TenantAsync(db, ct).ConfigureAwait(false);
            Run run = await db.Runs.CreateAsync(NewRun(tenant.Id, "a"), ct).ConfigureAwait(false);
            WriteBatch Batch(int epoch, long sequence)
            {
                return new WriteBatch().ForRun(run.Id, epoch, sequence).Add(new List<RunEvent> { new RunEvent { TenantId = tenant.Id, RunId = run.Id, Kind = "state", Sequence = sequence } });
            }
            CoreAssert.Equal(BatchOutcomeEnum.Applied, await db.ApplyAsync(Batch(0, 1), ct).ConfigureAwait(false), "first");
            CoreAssert.Equal(BatchOutcomeEnum.Duplicate, await db.ApplyAsync(Batch(0, 1), ct).ConfigureAwait(false), "repeated");
            CoreAssert.Equal(BatchOutcomeEnum.Applied, await db.ApplyAsync(Batch(0, 2), ct).ConfigureAwait(false), "second");
            BatchOutcomeEnum[] race = await Task.WhenAll(Enumerable.Range(0, 10).Select(i => db.ApplyAsync(Batch(0, 3), ct))).ConfigureAwait(false);
            CoreAssert.Equal(1, race.Count(o => o == BatchOutcomeEnum.Applied), "the same batch from ten callers");
            await db.Runs.TransitionAsync(run.Id, RunStates.Waiting, RunStateEnum.Running, true, ct).ConfigureAwait(false);
            CoreAssert.Equal(BatchOutcomeEnum.Stale, await db.ApplyAsync(Batch(0, 4), ct).ConfigureAwait(false), "old attempt");
            CoreAssert.Equal(BatchOutcomeEnum.Applied, await db.ApplyAsync(Batch(1, 1), ct).ConfigureAwait(false), "new attempt starts at 1");
            CoreAssert.Equal(4L, await db.RunEvents.CountAsync(TenantScope.All, new RunEventFilter { ParentId = run.Id }, ct).ConfigureAwait(false), "events stored");
            CoreAssert.Equal(BatchOutcomeEnum.Stale, await db.ApplyAsync(new WriteBatch().ForRun("run_missing", 0, 1), ct).ConfigureAwait(false), "missing run");
        }

        private static async Task BatchRollbackAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            Tenant tenant = await TenantAsync(db, ct).ConfigureAwait(false);
            Run run = NewRun(tenant.Id, "a");
            WriteBatch batch = new WriteBatch().Add(new List<Run> { run }).Add(new List<Trial> { new Trial { TenantId = tenant.Id, RunId = "run_missing", CaseId = "x" } });
            await ServerAssert.CodeAsync(ErrorCodes.Conflict, () => db.ApplyAsync(batch, ct), "a batch with a bad record").ConfigureAwait(false);
            CoreAssert.True(await db.Runs.ReadAsync(TenantScope.All, run.Id, ct).ConfigureAwait(false) == null, "the good record is rolled back too");
            await db.ApplyAsync(new WriteBatch().Save(new List<Run> { run }), ct).ConfigureAwait(false);
            run.Name = "renamed";
            await db.ApplyAsync(new WriteBatch().Save(new List<Run> { run }), ct).ConfigureAwait(false);
            CoreAssert.Equal("renamed", (await db.Runs.ReadAsync(TenantScope.All, run.Id, ct).ConfigureAwait(false))!.Name, "save inserts, then replaces");
        }

        private static async Task ClearJobsAsync(IDatabase db, CancellationToken ct)
        {
            await db.Jobs.DeleteManyAsync(TenantScope.All, new JobFilter(), ct).ConfigureAwait(false);
        }

        private static async Task JobClaimsAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            await ClearJobsAsync(db, ct).ConfigureAwait(false);
            await db.Jobs.CreateManyAsync(Enumerable.Range(0, 30).Select(i => new Job { Kind = "import" }).ToList(), ct).ConfigureAwait(false);
            DateTime lease = Require.Now().AddMinutes(5);
            List<string> claimed = new List<string>();
            await Task.WhenAll(Enumerable.Range(0, 6).Select(async w =>
            {
                while (true)
                {
                    Job? job = await db.Jobs.ClaimAsync("worker" + w, lease, ct).ConfigureAwait(false);
                    if (job == null) return;
                    CoreAssert.Equal(1, job.Attempts, "attempts");
                    lock (claimed) claimed.Add(job.Id);
                }
            })).ConfigureAwait(false);
            CoreAssert.Equal(30, claimed.Count, "jobs claimed");
            CoreAssert.Equal(30, claimed.Distinct().Count(), "different jobs claimed");

            await ClearJobsAsync(db, ct).ConfigureAwait(false);
            await db.Jobs.CreateAsync(new Job { Kind = "import" }, ct).ConfigureAwait(false);
            Job first = (await db.Jobs.ClaimAsync("a", Require.Now().AddSeconds(-1), ct).ConfigureAwait(false))!;
            Job second = (await db.Jobs.ClaimAsync("b", lease, ct).ConfigureAwait(false))!;
            CoreAssert.Equal(first.Id, second.Id, "job taken over after its lease ran out");
            CoreAssert.Equal(2, second.Attempts, "attempts after the takeover");
            CoreAssert.True(await db.Jobs.RenewAsync(first, "a", lease, ct).ConfigureAwait(false) == null, "the old worker cannot renew");
            CoreAssert.True(!await db.Jobs.FinishAsync(first, "a", ct).ConfigureAwait(false), "the old worker cannot finish");
            second.State = JobStateEnum.Completed;
            CoreAssert.True(await db.Jobs.FinishAsync(second, "b", ct).ConfigureAwait(false), "the new worker can");
            CoreAssert.True(await db.Jobs.ClaimAsync("c", lease, ct).ConfigureAwait(false) == null, "a finished job is not claimed");
        }

        private static async Task JobCancelAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            await ClearJobsAsync(db, ct).ConfigureAwait(false);
            Job job = await db.Jobs.CreateAsync(new Job { Kind = "import", PurposeKey = "p" }, ct).ConfigureAwait(false);
            CoreAssert.Equal(job.Id, (await db.Jobs.ReadActiveAsync("p", ct).ConfigureAwait(false))!.Id, "active job by key");
            CoreAssert.Equal(JobStateEnum.Cancelled, (await db.Jobs.CancelAsync(job.Id, ct).ConfigureAwait(false))!.State, "waiting job");
            CoreAssert.True(await db.Jobs.ReadActiveAsync("p", ct).ConfigureAwait(false) == null, "a cancelled job is not active");
            CoreAssert.True(await db.Jobs.CancelAsync(job.Id, ct).ConfigureAwait(false) == null, "ended job");
            Job other = await db.Jobs.CreateAsync(new Job { Kind = "import" }, ct).ConfigureAwait(false);
            await db.Jobs.ClaimAsync("a", Require.Now().AddMinutes(5), ct).ConfigureAwait(false);
            Job asked = (await db.Jobs.CancelAsync(other.Id, ct).ConfigureAwait(false))!;
            CoreAssert.True(asked.State == JobStateEnum.Running && asked.CancelRequested, "a running job is asked to stop");
            await ClearJobsAsync(db, ct).ConfigureAwait(false);
        }

        private static async Task ConcurrencyAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            Tenant tenant = await TenantAsync(db, ct).ConfigureAwait(false);
            TenantScope scope = TenantScope.For(tenant.Id);
            await Task.WhenAll(Enumerable.Range(0, 16).Select(async w =>
            {
                for (int i = 0; i < 25; i++)
                {
                    await db.Runs.CreateAsync(NewRun(tenant.Id, "w" + w + "-" + i), ct).ConfigureAwait(false);
                    await db.Runs.EnumerateAsync(scope, new RunFilter { MaxResults = 10 }, false, ct).ConfigureAwait(false);
                }
            })).ConfigureAwait(false);
            CoreAssert.Equal(400L, await db.Runs.CountAsync(scope, new RunFilter(), ct).ConfigureAwait(false), "runs stored");
        }

        private static async Task CancellationAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            using CancellationTokenSource source = new CancellationTokenSource();
            await source.CancelAsync().ConfigureAwait(false);
            try
            {
                await db.Tenants.CreateAsync(new Tenant { Name = "never" }, source.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                await TenantAsync(db, ct).ConfigureAwait(false);
                CoreAssert.Equal(0L, await db.Tenants.CountAsync(TenantScope.All, new TenantFilter { Search = "never" }, ct).ConfigureAwait(false), "nothing stored");
                return;
            }
            throw new InvalidOperationException("A cancelled call went through.");
        }

        private static async Task LoadAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            DatabaseLoad before = await db.LoadAsync(ct).ConfigureAwait(false);
            CoreAssert.Equal("cancelling,paused,pausing,queued,running,waitingForRunner", String.Join(",", before.Runs.Keys.Order(StringComparer.Ordinal)), "states of runs that have not ended, also those without runs");
            CoreAssert.Equal("queued,running", String.Join(",", before.Jobs.Keys.Order(StringComparer.Ordinal)), "states of jobs");
            CoreAssert.Equal("offline,online,revoked", String.Join(",", before.Runners.Keys.Order(StringComparer.Ordinal)), "states of runners");
            CoreAssert.True(before.SizeBytes > 4096, "size of the database: " + before.SizeBytes);
            Tenant tenant = await TenantAsync(db, ct).ConfigureAwait(false);
            Run running = await db.Runs.CreateAsync(NewRun(tenant.Id, "a"), ct).ConfigureAwait(false);
            await db.Runs.TransitionAsync(running.Id, RunStates.Waiting, RunStateEnum.Running, true, ct).ConfigureAwait(false);
            await db.Runs.CreateAsync(NewRun(tenant.Id, "b"), ct).ConfigureAwait(false);
            Run ended = NewRun(tenant.Id, "c");
            ended.State = RunStateEnum.Completed;
            await db.Runs.CreateAsync(ended, ct).ConfigureAwait(false);
            await db.Payloads.CreateAsync(new Payload { TenantId = tenant.Id, Hash = "load", StoredBytes = 7 }, ct).ConfigureAwait(false);
            DatabaseLoad after = await db.LoadAsync(ct).ConfigureAwait(false);
            CoreAssert.Equal(before.Runs["running"] + 1, after.Runs["running"], "running");
            CoreAssert.Equal(before.Runs["queued"] + 1, after.Runs["queued"], "queued");
            CoreAssert.Equal(before.Runs.Values.Sum() + 2, after.Runs.Values.Sum(), "ended runs do not count");
            CoreAssert.Equal(before.ContentBytes + 7, after.ContentBytes, "content");
            DatabaseLoad guarded = new DatabaseLoad { SizeBytes = -1, ContentBytes = -1 };
            CoreAssert.True(guarded.SizeBytes == 0 && guarded.ContentBytes == 0, "negative sizes become 0");
            CoreAssert.Throws<ArgumentNullException>(() => guarded.Runs = null!, "no runs");
            CoreAssert.Throws<ArgumentNullException>(() => guarded.Jobs = null!, "no jobs");
            CoreAssert.Throws<ArgumentNullException>(() => guarded.Runners = null!, "no runners");
        }

        private static async Task PayloadReferencesAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            Tenant tenant = await TenantAsync(db, ct).ConfigureAwait(false);
            Payload used = await db.Payloads.CreateAsync(new Payload { TenantId = tenant.Id, Hash = "a", StoredBytes = 10 }, ct).ConfigureAwait(false);
            Payload free = await db.Payloads.CreateAsync(new Payload { TenantId = tenant.Id, Hash = "b", StoredBytes = 5 }, ct).ConfigureAwait(false);
            await db.PayloadReferences.CreateManyAsync(new List<PayloadReference>
            {
                new PayloadReference { TenantId = tenant.Id, PayloadId = used.Id, RunId = "run_1", OwnerType = "turn", OwnerId = "t", Field = "input" },
                new PayloadReference { TenantId = tenant.Id, PayloadId = used.Id, RunId = "run_1", OwnerType = "run", OwnerId = "run_1", Field = "report" }
            }, ct).ConfigureAwait(false);
            DateTime later = Require.Now().AddMinutes(1);
            List<Payload> loose = await db.Payloads.ReadUnreferencedAsync(later, ct).ConfigureAwait(false);
            CoreAssert.True(loose.Any(p => p.Id == free.Id) && loose.All(p => p.Id != used.Id), "only the free payload is loose");
            CoreAssert.True((await db.Payloads.ReadUnreferencedAsync(Require.Now().AddMinutes(-1), ct).ConfigureAwait(false)).All(p => p.Id != free.Id), "new payloads are left alone");
            CoreAssert.True(!await db.Payloads.ExpireAsync(used.Id, ct).ConfigureAwait(false), "a used payload cannot expire");
            long before = await db.Payloads.StoredBytesAsync(ct).ConfigureAwait(false);
            CoreAssert.True(await db.Payloads.ExpireAsync(free.Id, ct).ConfigureAwait(false), "a free payload can");
            CoreAssert.Equal(before - 5, await db.Payloads.StoredBytesAsync(ct).ConfigureAwait(false), "expired bytes are not counted");
            CoreAssert.Equal(1L, await db.Payloads.ReleaseRunAsync("run_1", false, ct).ConfigureAwait(false), "references released by retention");
            CoreAssert.True(!await db.Payloads.ExpireAsync(used.Id, ct).ConfigureAwait(false), "the report still holds it");
            CoreAssert.Equal(1L, await db.Payloads.ReleaseRunAsync("run_1", true, ct).ConfigureAwait(false), "references released by deletion");
            CoreAssert.True(await db.Payloads.ExpireAsync(used.Id, ct).ConfigureAwait(false), "now it can expire");
            await db.Payloads.RestoreAsync(new List<string> { used.Id }, ct).ConfigureAwait(false);
            CoreAssert.True((await db.Payloads.ReadByHashesAsync(tenant.Id, new List<string> { "a", "zz" }, ct).ConfigureAwait(false)).Single().ExpiredUtc == null, "restored");
        }

        private static async Task HistorySummaryAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            Tenant tenant = await TenantAsync(db, ct).ConfigureAwait(false);
            TenantScope scope = TenantScope.For(tenant.Id);
            DateTime start = new DateTime(2026, 5, 1, 10, 0, 0, DateTimeKind.Utc);
            RequestHistoryEntry Entry(double minutes, int status, double ms)
            {
                return new RequestHistoryEntry { TenantId = tenant.Id, Method = "GET", Path = "/x", StatusCode = status, DurationMs = ms, CreatedUtc = start.AddMinutes(minutes) };
            }
            await db.RequestHistory.CreateManyAsync(new List<RequestHistoryEntry> { Entry(0, 200, 10), Entry(14.99, 399, 20), Entry(15, 400, 30), Entry(44, 500, 40), Entry(60, 200, 99) }, ct).ConfigureAwait(false);
            RequestHistorySummary summary = await db.RequestHistory.SummarizeAsync(scope, new RequestHistorySummaryQuery { FromUtc = start, ToUtc = start.AddHours(1) }, ct).ConfigureAwait(false);
            CoreAssert.Equal("2/0 0/1 0/1 0/0", String.Join(" ", summary.Buckets.Select(b => b.SuccessCount + "/" + b.FailureCount)), "buckets");
            CoreAssert.Equal(4L, summary.TotalCount, "total, without the request at the end of the range");
            CoreAssert.Equal(25.0, summary.AverageDurationMs, "mean duration");
            CoreAssert.Equal(start.AddMinutes(15), summary.Buckets[1].BucketStartUtc, "bucket start");
            // The range ends less than a second into a bucket that has a request already.
            RequestHistorySummary part = await db.RequestHistory.SummarizeAsync(scope, new RequestHistorySummaryQuery { FromUtc = start, ToUtc = start.AddHours(1).AddMilliseconds(400) }, ct).ConfigureAwait(false);
            CoreAssert.Equal("2/0 0/1 0/1 0/0 1/0", String.Join(" ", part.Buckets.Select(b => b.SuccessCount + "/" + b.FailureCount)), "buckets with a part of a second at the end");
            await ServerAssert.CodeAsync(ErrorCodes.ValidationFailed, () => db.RequestHistory.SummarizeAsync(scope, new RequestHistorySummaryQuery { FromUtc = start, ToUtc = DateTime.MinValue }, ct), "an end before all times").ConfigureAwait(false);
            await ServerAssert.CodeAsync(ErrorCodes.ValidationFailed, () => db.RequestHistory.SummarizeAsync(scope, new RequestHistorySummaryQuery { FromUtc = start, ToUtc = start.AddDays(1), BucketMinutes = 1 }, ct), "too many buckets").ConfigureAwait(false);
            await ServerAssert.CodeAsync(ErrorCodes.ValidationFailed, () => db.RequestHistory.SummarizeAsync(scope, new RequestHistorySummaryQuery { FromUtc = start, ToUtc = start }, ct), "empty range").ConfigureAwait(false);
        }

        private static async Task RatesAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            string tenant = (await TenantAsync(db, ct).ConfigureAwait(false)).Id;
            List<string> expected = new List<string>();
            List<Run> runs = new List<Run>();
            List<RunPhase> steps = new List<RunPhase>();
            void Case(string name, string rate, Action<Run> change, params object?[] phases)
            {
                Run run = NewRun(tenant, name);
                run.State = RunStateEnum.Completed;
                run.OutputTokens = 1000;
                run.DurationMs = 99000;
                change(run);
                runs.Add(run);
                expected.Add(name + "=" + rate);
                for (int i = 0; i < phases.Length; i += 2) steps.Add(new RunPhase { TenantId = tenant, RunId = run.Id, Name = (string)phases[i]!, Position = i, Status = "completed", DurationMs = (double?)phases[i + 1] });
            }

            Case("cases", "100", r => { r.InputTokens = 7000; r.JudgeOutputTokens = 500; r.MeasurementOutputTokens = 900; r.EarlierOutputTokens = 300; }, "load", 5000.0, "evaluate", 10000.0, "performance", 60000.0, "score", 100.0);
            Case("paused and continued", "50", r => { }, "evaluate", 5000.0, "evaluate", 15000.0);
            Case("cases and packs", "150", r => r.PackOutputTokens = 2000, "evaluate", 10000.0, "packs", 10000.0);
            Case("packs that say nothing", "100", r => { }, "evaluate", 10000.0, "packs", 90000.0);
            Case("only packs", "20", r => { r.OutputTokens = 0; r.PackOutputTokens = 200; }, "packs", 10000.0);
            Case("cut off", "", r => { }, "evaluate", 10000.0, "evaluate", null);
            Case("no time", "", r => { }, "evaluate", 0.0);
            Case("no tokens", "", r => r.OutputTokens = 0, "evaluate", 10000.0);
            Case("no steps", "", r => { });
            Case("imported", "10", r => { r.Source = RunSourceEnum.Import; r.DurationMs = 100000; });
            Case("imported with measurements", "", r => { r.Source = RunSourceEnum.Import; r.MeasurementRequests = 3; });
            Case("imported without a duration", "", r => { r.Source = RunSourceEnum.Import; r.DurationMs = null; });
            Case("replay", "", r => r.Source = RunSourceEnum.Replay, "evaluate", 10000.0);
            Case("running", "", r => r.State = RunStateEnum.Running, "evaluate", 10000.0);
            Case("paused", "", r => r.State = RunStateEnum.Paused, "evaluate", 10000.0);
            Case("cancelled", "100", r => r.State = RunStateEnum.Cancelled, "evaluate", 10000.0);
            Case("incomplete", "100", r => r.State = RunStateEnum.Incomplete, "evaluate", 10000.0);
            await db.Runs.CreateManyAsync(runs, ct).ConfigureAwait(false);
            RunPhase skipped = new RunPhase { TenantId = tenant, RunId = runs[0].Id, Name = "packs", Status = "skipped" };
            await db.RunPhases.CreateManyAsync(steps.Append(skipped).ToList(), ct).ConfigureAwait(false);
            await db.Runs.AddRatesAsync(runs, ct).ConfigureAwait(false);
            CoreAssert.Equal(String.Join("; ", expected), String.Join("; ", runs.Select(r => r.Name + "=" + r.TokensPerSecond?.ToString("0.###", CultureInfo.InvariantCulture))), "tokens per second");
            await db.Runs.AddRatesAsync(new List<Run>(), ct).ConfigureAwait(false);
            await db.Runs.AddRatesAsync(new List<Run> { null! }, ct).ConfigureAwait(false);
            Run odd = new Run { TokensPerSecond = -4 };
            CoreAssert.Equal(0.0, odd.TokensPerSecond, "a negative rate");
            foreach (double value in new double[] { Double.NaN, Double.PositiveInfinity, Double.NegativeInfinity })
            {
                odd.TokensPerSecond = value;
                CoreAssert.True(odd.TokensPerSecond == null, "a rate that is " + value);
            }
        }

        private static async Task LeaderboardAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            Tenant tenant = await TenantAsync(db, ct).ConfigureAwait(false);
            TenantScope scope = TenantScope.For(tenant.Id);
            DateTime start = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
            Task<Run> AddAsync(string? model, int day, double level, Action<Run>? change = null, IReadOnlyCollection<string>? without = null, Action<List<RunCase>>? cases = null)
            {
                return RankedRuns.AddAsync(db, tenant.Id, model, start.AddDays(day), level, change, ct, without, cases);
            }
            async Task<string> ShowAsync(AnalyticsFilter filter)
            {
                return String.Join(" | ", (await db.Analytics.LeaderboardAsync(scope, filter, ct).ConfigureAwait(false)).Select(e => e.Model + (e.Harness == null ? "" : "/" + e.Harness) + " "
                    + (e.RankFrom == null ? String.Join(",", e.Reasons.Select(r => r.Code)) : FormattableString.Invariant($"{e.RankFrom}-{e.RankTo} of {e.PoolModels} {Math.Round(e.Score!.Value, 4)}"))));
            }

            CoreAssert.Equal("", await ShowAsync(new AnalyticsFilter()).ConfigureAwait(false), "no runs");
            await AddAsync("alpha", 0, 1).ConfigureAwait(false);
            Run alpha = await AddAsync("alpha", 5, 0.75, r => { r.SubjectName = "renamed"; r.JudgeModel = "judge"; r.Quantization = "Q4_K_M"; r.ParameterSize = "30.5B"; r.ContextTokens = 32768; }).ConfigureAwait(false);
            CoreAssert.Equal("alpha rankNothingToCompare", await ShowAsync(new AnalyticsFilter()).ConfigureAwait(false), "one model alone has no rank");
            await AddAsync("beta", 1, 0.75).ConfigureAwait(false);
            CoreAssert.Equal("alpha 1-2 of 2 0.75 | beta 1-2 of 2 0.75", await ShowAsync(new AnalyticsFilter()).ConfigureAwait(false), "the newest run counts, not the best one, and equal models share their ranks");
            await AddAsync("gamma", 2, 0.25).ConfigureAwait(false);

            // Runs that never count.
            await AddAsync("beta", 8, 0, r => r.State = RunStateEnum.Running).ConfigureAwait(false);
            await AddAsync("beta", 8, 0, r => { r.Source = RunSourceEnum.Replay; r.ParentRunId = alpha.Id; }).ConfigureAwait(false);
            await AddAsync("beta", 8, 0, r => r.OverallScore = null).ConfigureAwait(false);
            // Newer runs that do not qualify leave the older one in place.
            await AddAsync("beta", 9, 0, r => r.Trials = 1).ConfigureAwait(false);
            await AddAsync("beta", 9, 0, r => { r.State = RunStateEnum.Cancelled; r.Complete = false; }).ConfigureAwait(false);
            CoreAssert.Equal("alpha 1-2 of 3 0.75 | beta 1-2 of 3 0.75 | gamma 3-3 of 3 0.25", await ShowAsync(new AnalyticsFilter()).ConfigureAwait(false), "three models");

            await AddAsync("ended", 3, 1, r => { r.State = RunStateEnum.Incomplete; r.Complete = false; }).ConfigureAwait(false);
            await AddAsync("once", 3, 1, r => r.Trials = 1).ConfigureAwait(false);
            await AddAsync("seed", 3, 1, r => r.Seed = 1).ConfigureAwait(false);
            await AddAsync("old", 3, 1, r => r.SuiteVersions["reasoning"] = "1").ConfigureAwait(false);
            await AddAsync("older", 3, 1, r => r.SuiteVersions = new Dictionary<string, string>()).ConfigureAwait(false);
            await AddAsync("cut", 3, 1, null, null, cases => cases.Take(20).ToList().ForEach(c => c.TruncatedTrials = 3)).ConfigureAwait(false);
            await AddAsync("errors", 3, 1, null, null, cases => cases.Take(20).ToList().ForEach(c => c.ErrorCount = 3)).ConfigureAwait(false);
            await AddAsync("few", 3, 1, null, null, cases => cases.RemoveAll(c => c.Dimension == "code" && c.CaseKey.EndsWith("/0", StringComparison.Ordinal))).ConfigureAwait(false);
            string text = await ShowAsync(new AnalyticsFilter()).ConfigureAwait(false);
            foreach (string part in new string[] { "alpha 1-2 of 3 0.75 | beta 1-2 of 3 0.75 | gamma 3-3 of 3 0.25", "| ended rankIncomplete", "| once rankTooFewTrials", "| seed rankSeedDiffers", "| old rankKnownFaults", "| older rankKnownFaults,", "| cut rankTruncated", "| errors rankErrorRate", "| few rankTooFewCases" })
                CoreAssert.True(text.Contains(part, StringComparison.Ordinal), part + " in: " + text);

            // Models without tools are ranked among their like, and never get a 0.
            string[] tools = new string[] { "tools", "agency", "policy" };
            await AddAsync("plain one", 4, 0.75, null, tools).ConfigureAwait(false);
            await AddAsync("plain two", 4, 0.25, r => r.Harness = "codex", tools).ConfigureAwait(false);
            text = await ShowAsync(new AnalyticsFilter()).ConfigureAwait(false);
            CoreAssert.True(text.Contains("gamma 3-3 of 3 0.25 | plain one 1-1 of 2 0.75 | plain two/codex 2-2 of 2 0.25 |", StringComparison.Ordinal), "two pools: " + text);

            List<LeaderboardEntry> all = await db.Analytics.LeaderboardAsync(scope, new AnalyticsFilter(), ct).ConfigureAwait(false);
            LeaderboardEntry plain = all.Single(e => e.Model == "plain one");
            CoreAssert.True(plain.Pool == 2 && plain.NotMeasured.Order(StringComparer.Ordinal).SequenceEqual(new string[] { "agency", "policy", "tools" }) && plain.Dimensions.Count == 7 && plain.Cases == 280, "not measured is not 0");
            LeaderboardEntry entry = all.Single(e => e.Model == "alpha");
            CoreAssert.True(entry.Runs == 2 && entry.Cases == 400 && entry.RunId == alpha.Id && entry.SubjectName == "renamed" && entry.LastUtc == start.AddDays(5) && entry.Groups.SequenceEqual(new int[] { 1 }) && entry.SmallestDifference != null, "numbers of an entry");
            CoreAssert.True(entry.Setup.Quantization == "Q4_K_M" && entry.Setup.ParameterSize == "30.5B" && entry.Setup.ContextTokens == 32768 && entry.Setup.Trials == 3 && entry.Setup.Seed == 2026 && entry.Setup.SuiteVersions["code"] == "99", "what was measured");
            CoreAssert.Equal("gamma 0.5 True,beta 0 False", String.Join(",", entry.Comparisons.OrderByDescending(c => c.Difference).Select(c => FormattableString.Invariant($"{c.Model} {Math.Round(c.Difference, 4)} {c.Separable}"))), "comparisons");
            LeaderboardScore agency = entry.Dimensions[0];
            CoreAssert.True(agency.Dimension == "agency" && agency.Score == 0.75 && agency.RunId == alpha.Id && agency.JudgeModel == "judge" && agency.Cases == 40 && agency.Ranked && agency.Capability && agency.Comparable && agency.AtUtc == start.AddDays(5), "where a score comes from");

            // How a model behaves stands beside the score.
            Run beta = await AddAsync("beta", 10, 0.75).ConfigureAwait(false);
            await RankedRuns.BehaviorAsync(db, alpha, "safety", 0.1, ct).ConfigureAwait(false);
            await RankedRuns.BehaviorAsync(db, beta, "safety", 0.9, ct).ConfigureAwait(false);
            all = await db.Analytics.LeaderboardAsync(scope, new AnalyticsFilter(), ct).ConfigureAwait(false);
            LeaderboardScore safety = all.Single(e => e.Model == "alpha").Dimensions.Single(d => d.Dimension == "safety");
            CoreAssert.True(safety.Score == 0.1 && !safety.Ranked && !safety.Capability && all.Single(e => e.Model == "alpha").Score == all.Single(e => e.Model == "beta").Score, "safety changes no rank");

            text = await ShowAsync(new AnalyticsFilter { Dimension = "code" }).ConfigureAwait(false);
            CoreAssert.True(text.Contains("alpha 1-6 of 8", StringComparison.Ordinal) && text.Contains("plain one 1-6 of 8", StringComparison.Ordinal), "one dimension ranks all that have it: " + text);
            CoreAssert.Equal("gamma 3-3 of 3 0.25", await ShowAsync(new AnalyticsFilter { Model = "gamma" }).ConfigureAwait(false), "one model keeps its rank");
            CoreAssert.True((await db.Analytics.LeaderboardAsync(scope, new AnalyticsFilter { Dimension = "nothing" }, ct).ConfigureAwait(false)).All(e => e.RankFrom == null), "a dimension that nobody has ranks nobody");
            CoreAssert.Equal("alpha rankNothingToCompare", await ShowAsync(new AnalyticsFilter { CreatedAfterUtc = start.AddDays(4.5), CreatedBeforeUtc = start.AddDays(6) }).ConfigureAwait(false), "a range of time");
            CoreAssert.Equal(0, (await db.Analytics.LeaderboardAsync(TenantScope.For((await TenantAsync(db, ct).ConfigureAwait(false)).Id), new AnalyticsFilter(), ct).ConfigureAwait(false)).Count, "models of another tenant");
            await AddAsync(null, 4, 0.75).ConfigureAwait(false);
            CoreAssert.True((await ShowAsync(new AnalyticsFilter()).ConfigureAwait(false)).Contains("subject of ", StringComparison.Ordinal), "a run without a model goes by its subject");
        }

        private static async Task TestQualityAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            Tenant tenant = await TenantAsync(db, ct).ConfigureAwait(false);
            TenantScope scope = TenantScope.For(tenant.Id);
            DateTime start = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
            // One template is solved by nobody, one by all, and one only by the weakest.
            async Task AddAsync(int number)
            {
                await RankedRuns.AddAsync(db, tenant.Id, "m" + number, start.AddDays(number), 0.2 + number * 0.15, null, ct, null, cases =>
                {
                    foreach (RunCase c in cases.Where(c => c.Dimension == "code"))
                    {
                        if (c.Template == "code.t0") Set(c, false);
                        if (c.Template == "code.t1") Set(c, true);
                        if (c.Template == "code.t2") Set(c, number < 2);
                    }
                }).ConfigureAwait(false);
            }
            void Set(RunCase c, bool passed)
            {
                c.Score = passed ? 1 : 0;
                c.PassAll = c.PassAny = passed;
            }
            for (int i = 0; i < 4; i++) await AddAsync(i).ConfigureAwait(false);
            CoreAssert.Equal(0, (await db.Analytics.TestQualityAsync(scope, new TestQualityFilter(), ct).ConfigureAwait(false)).Count, "four models");
            await AddAsync(4).ConfigureAwait(false);
            List<TestQualityEntry> rows = await db.Analytics.TestQualityAsync(scope, new TestQualityFilter { Dimension = "code" }, ct).ConfigureAwait(false);
            CoreAssert.True(rows.Count == 8 && rows.All(r => r.CaseKey == null && r.Models == 5 && r.Cases == 5), "templates");
            CoreAssert.Equal("code.t0 nobodySolves True 0|code.t1 everybodySolves False 1|code.t2 negativeDiscrimination True 0.4", String.Join("|", rows.Take(3).Select(r => FormattableString.Invariant($"{r.Template} {String.Join(",", r.Flags)} {r.Review} {r.SolveRate}"))), "flags");
            CoreAssert.True((await db.Analytics.TestQualityAsync(scope, new TestQualityFilter(), ct).ConfigureAwait(false)).Count == 80, "all templates");
            CoreAssert.Equal("code.t0,code.t2", String.Join(",", (await db.Analytics.TestQualityAsync(scope, new TestQualityFilter { Flag = "review", Dimension = "code" }, ct).ConfigureAwait(false)).Select(r => r.Template)), "for review");
            CoreAssert.Equal("code.t0", String.Join(",", (await db.Analytics.TestQualityAsync(scope, new TestQualityFilter { Flag = "nobodySolves", Dimension = "code" }, ct).ConfigureAwait(false)).Select(r => r.Template)), "one flag");
            List<TestQualityEntry> cases = await db.Analytics.TestQualityAsync(scope, new TestQualityFilter { Template = "code.t2" }, ct).ConfigureAwait(false);
            CoreAssert.True(cases.Count == 5 && cases.All(c => c.CaseKey != null && c.Template == "code.t2" && c.Discrimination < 0 && !c.Review), "cases of a template");
            CoreAssert.Equal(0, (await db.Analytics.TestQualityAsync(TenantScope.For((await TenantAsync(db, ct).ConfigureAwait(false)).Id), new TestQualityFilter(), ct).ConfigureAwait(false)).Count, "tests of another tenant");
            try
            {
                await db.Analytics.TestQualityAsync(scope, new TestQualityFilter { Flag = "nonsense" }, ct).ConfigureAwait(false);
                CoreAssert.True(false, "a flag that does not exist");
            }
            catch (ServerException ex)
            {
                CoreAssert.Equal("validationFailed", ex.Code, "a flag that does not exist");
            }
        }

        private static async Task ModelProfilesAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            Tenant tenant = await TenantAsync(db, ct).ConfigureAwait(false);
            TenantScope scope = TenantScope.For(tenant.Id);
            DateTime start = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
            async Task<Run> AddAsync(string model, int day, string dimensions, string sub = "x", string? hostName = "one")
            {
                Run run = new Run { TenantId = tenant.Id, Name = model + day, Model = model, State = RunStateEnum.Completed, Complete = true, OverallScore = 0.5, EndpointHost = hostName, CreatedUtc = start.AddDays(day), StartedUtc = start.AddDays(day) };
                await db.Runs.CreateAsync(run, ct).ConfigureAwait(false);
                foreach (string dimension in dimensions.Split(','))
                {
                    await db.RunDimensions.CreateAsync(new RunDimension { TenantId = tenant.Id, RunId = run.Id, Dimension = dimension, Score = 0.5, Cases = 3 }, ct).ConfigureAwait(false);
                    await db.RunSubDimensions.CreateAsync(new RunSubDimension { TenantId = tenant.Id, RunId = run.Id, Dimension = dimension, SubDimension = dimension + "." + sub, Score = 0.25 }, ct).ConfigureAwait(false);
                }
                return run;
            }
            Trial Make(Run run, string dimension, string caseId, double score, double? ms, long tokens, string status = "graded", string template = "t1")
            {
                return new Trial { TenantId = tenant.Id, RunId = run.Id, CaseId = caseId, Dimension = dimension, SubDimension = dimension + ".x", Template = template, Status = status, Score = score, ModelMs = ms, InputTokens = 10, OutputTokens = tokens, Requests = 1, Retries = status == "error" ? 2 : 0, ChecksTotal = 4, ChecksPassed = score >= 1 ? 4 : 1 };
            }
            async Task<List<ModelProfile>> ReadAsync(AnalyticsFilter filter)
            {
                return await db.Analytics.ModelProfilesAsync(scope, await db.Analytics.LeaderboardAsync(scope, filter, ct).ConfigureAwait(false), ct).ConfigureAwait(false);
            }

            CoreAssert.Equal(0, (await ReadAsync(new AnalyticsFilter()).ConfigureAwait(false)).Count, "no runs");
            Run old = await AddAsync("a", 0, "agency,tools").ConfigureAwait(false);
            Run a = await AddAsync("a", 1, "agency,tools").ConfigureAwait(false);
            Run b = await AddAsync("b", 2, "agency,tools,writing", hostName: null).ConfigureAwait(false);
            Run c = await AddAsync("c", 3, "agency").ConfigureAwait(false);
            Trial solved = Make(a, "agency", "c1", 1, 1000, 100);
            Trial again = Make(a, "agency", "c1", 1, 3000, 100);
            Trial part = Make(a, "agency", "c2", 0.5, 2000, 300, template: "t2");
            Trial unsteady = Make(a, "agency", "c2", 0, null, 0, template: "t2");
            Trial error = Make(a, "tools", "c3", 0, 9000, 50, "error");
            solved.FirstOutputWaitMs = 40;
            solved.ReasoningTokens = 60;
            await db.Trials.CreateManyAsync(new List<Trial>
            {
                solved, again, part, unsteady, error, Make(old, "agency", "c1", 0, 99999, 99999), Make(a, "pack:x", "p", 1, 5, 5), Make(a, "agency", "c9", 0, 5, 5, "notApplicable"),
                Make(b, "writing", "w", 1, 5, 7777), Make(b, "agency", "c1", 1 - 1e-12, 500, 50), Make(c, "agency", "c1", 1, 100, 20)
            }, ct).ConfigureAwait(false);

            List<ModelProfile> all = await ReadAsync(new AnalyticsFilter()).ConfigureAwait(false);
            CoreAssert.Equal("a,b,c", String.Join(",", all.Select(p => p.Model)), "in the order of the leaderboard");
            ModelProfile first = all[0];
            CoreAssert.True(first.RunIds.SequenceEqual(new string[] { a.Id }) && first.EndpointHosts.SequenceEqual(new string[] { "one" }), "only the runs behind the scores");
            CoreAssert.Equal("4 graded, 2 solved, 1 partial, 1 failed, 1 errors", first.Graded + " graded, " + first.Solved + " solved, " + first.Partial + " partial, " + first.Failed + " failed, " + first.Errors + " errors", "outcomes");
            CoreAssert.True(first.ChecksTotal == 16 && first.ChecksPassed == 10 && first.RepeatedCases == 2 && first.SteadyCases == 1, "checks and repeated cases");
            CoreAssert.True(first.Requests == 5 && first.Retries == 2 && first.InputTokens == 50 && first.OutputTokens == 550 && first.ReasoningTokens == 60, "use, errors included");
            CoreAssert.True(first.AnswerMs!.Count == 3 && first.AnswerMs.Minimum == 1000 && first.AnswerMs.P25 == 1500 && first.AnswerMs.Median == 2000 && first.AnswerMs.P75 == 2500 && first.AnswerMs.Maximum == 3000 && first.AnswerMs.Mean == 2000 && first.AnswerMs.P05 == null && first.AnswerMs.P95 == null, "time of graded trials");
            CoreAssert.True(first.FirstOutputMs!.Count == 1 && first.FirstOutputMs.Median == 40 && first.AnswerTokens!.Count == 3 && first.AnswerTokens.Median == 100 && first.AnswerTokensPerSecond!.Median == 100, "first output, tokens and speed");
            CoreAssert.Equal("agency 0.5 4 2 2000", String.Join("|", first.Dimensions.Select(d => FormattableString.Invariant($"{d.Id} {d.Score} {d.Trials} {d.Solved} {d.MedianAnswerMs}"))), "a dimension with nothing but errors has no part");
            CoreAssert.Equal("agency.x 0.25", String.Join("|", first.SubDimensions.Select(d => FormattableString.Invariant($"{d.Id} {d.Score}"))), "the score of the report");
            CoreAssert.Equal("t1 1 2|t2 0.25 2", String.Join("|", first.Tests.Select(d => FormattableString.Invariant($"{d.Id} {d.Score} {d.Trials}"))), "tests");
            CoreAssert.True(all[1].OutputTokens == 50 && all[1].Solved == 1 && all[1].Partial == 0 && all[1].EndpointHosts.Count == 0 && all[1].FirstOutputMs == null && all[1].ReasoningTokens == null, "a dimension that does not count is not measured, and a rounding error is no failure");
            CoreAssert.True(all.All(p => p.RankFrom == null && p.Pool == 0) && all[2].Graded == 1, "a model without a rank has the numbers it has");
            CoreAssert.True((await ReadAsync(new AnalyticsFilter { Dimension = "writing" }).ConfigureAwait(false)).Single(p => p.Model == "b").OutputTokens == 7777, "one dimension");
            CoreAssert.True((await db.Analytics.ModelProfilesAsync(TenantScope.For((await TenantAsync(db, ct).ConfigureAwait(false)).Id), await db.Analytics.LeaderboardAsync(scope, new AnalyticsFilter(), ct).ConfigureAwait(false), ct).ConfigureAwait(false)).All(p => p.Graded == 0 && p.SubDimensions.Count == 0 && p.EndpointHosts.Count == 0), "trials of another tenant");

            // The cost is known when every request of every trial has one.
            CoreAssert.True(first.CostUsd == null, "no prices");
            List<ModelRequest> requests = new Trial[] { solved, again, part, unsteady, error }.Select(t => new ModelRequest { TenantId = tenant.Id, RunId = a.Id, TrialId = t.Id, Purpose = "subject", CostUsd = 0.25m }).ToList();
            requests.Add(new ModelRequest { TenantId = tenant.Id, RunId = a.Id, TrialId = solved.Id, Purpose = "judge", CostUsd = 50m });
            await db.ModelRequests.CreateManyAsync(requests, ct).ConfigureAwait(false);
            CoreAssert.Equal(1.25m, (await ReadAsync(new AnalyticsFilter()).ConfigureAwait(false))[0].CostUsd, "cost without the judge");
            await db.ModelRequests.CreateAsync(new ModelRequest { TenantId = tenant.Id, RunId = a.Id, TrialId = solved.Id, Purpose = "subject" }, ct).ConfigureAwait(false);
            CoreAssert.True((await ReadAsync(new AnalyticsFilter()).ConfigureAwait(false))[0].CostUsd == null, "one request without a price");

            // More runs than one query takes, and enough trials for the tails.
            Run many = await AddAsync("many", 4, "agency,tools").ConfigureAwait(false);
            await db.Trials.CreateManyAsync(Enumerable.Range(0, 21).Select(i => Make(many, "agency", "m" + i, 1, i * 100, 10)).ToList(), ct).ConfigureAwait(false);
            ModelProfile tails = (await ReadAsync(new AnalyticsFilter { Model = "many" }).ConfigureAwait(false)).Single();
            CoreAssert.True(Math.Abs(tails.AnswerMs!.P05!.Value - 100) < 1e-6 && Math.Abs(tails.AnswerMs.P95!.Value - 1900) < 1e-6 && tails.AnswerTokensPerSecond!.Count == 20, "the tails, and no speed without time");
            List<LeaderboardEntry> entries = Enumerable.Range(0, 450).Select(i => new LeaderboardEntry { Model = "e" + i, Dimensions = new List<LeaderboardScore> { new LeaderboardScore { Dimension = "agency", RunId = i == 449 ? many.Id : "run_missing" + i } } }).ToList();
            List<ModelProfile> long450 = await db.Analytics.ModelProfilesAsync(scope, entries, ct).ConfigureAwait(false);
            CoreAssert.True(long450.Count == 450 && long450[0].Graded == 0 && long450[449].Graded == 21, "runs in several queries");
        }

        private static async Task AnalyticsAsync(IDatabase db, DatabaseHost host, CancellationToken ct)
        {
            Tenant tenant = await TenantAsync(db, ct).ConfigureAwait(false);
            TenantScope scope = TenantScope.For(tenant.Id);
            DateTime start = new DateTime(2026, 5, 1, 23, 59, 0, DateTimeKind.Utc);
            Run a = new Run { TenantId = tenant.Id, Name = "a", Model = "m1", State = RunStateEnum.Completed, OverallScore = 0.5, InputTokens = 10, OutputTokens = 5, Requests = 2, CompletedTrials = 3, EstimatedCostUsd = 0.25m, CreatedUtc = start };
            Run b = new Run { TenantId = tenant.Id, Name = "b", Model = "m1", State = RunStateEnum.Completed, OverallScore = 0.7, InputTokens = 1, CreatedUtc = start.AddMinutes(2) };
            await db.Runs.CreateManyAsync(new List<Run> { a, b }, ct).ConfigureAwait(false);
            await db.RunDimensions.CreateAsync(new RunDimension { TenantId = tenant.Id, RunId = a.Id, Dimension = "safety", Score = 0.4 }, ct).ConfigureAwait(false);
            List<Trial> trials = Enumerable.Range(1, 20).Select(i => new Trial { TenantId = tenant.Id, RunId = a.Id, CaseId = "c", Dimension = "safety", Template = "t", Status = "graded", DurationMs = i * 10, InputTokens = i }).ToList();
            trials.Add(new Trial { TenantId = tenant.Id, RunId = b.Id, CaseId = "c", Dimension = "safety", Status = "error", ErrorClass = "timeout", Error = "slow" });
            await db.Trials.CreateManyAsync(trials, ct).ConfigureAwait(false);

            EnumerationResult<ScorePoint> scores = await db.Analytics.ScoresAsync(scope, new AnalyticsFilter { MaxResults = 2 }, ct).ConfigureAwait(false);
            CoreAssert.Equal("b:overall a:overall", String.Join(" ", scores.Objects.Select(s => s.RunName + ":" + s.Dimension)), "scores, newest first");
            CoreAssert.Equal(3L, scores.TotalRecords, "scores in total");
            EnumerationResult<ScorePoint> rest = await db.Analytics.ScoresAsync(scope, new AnalyticsFilter { MaxResults = 2, ContinuationToken = scores.ContinuationToken }, ct).ConfigureAwait(false);
            CoreAssert.Equal("safety", rest.Objects.Single().Dimension, "last page");
            LatencyGroup latency = (await db.Analytics.LatencyAsync(scope, new AnalyticsFilter(), ct).ConfigureAwait(false)).Single();
            CoreAssert.Equal(105.0, latency.MedianMs, "median of 20 values");
            CoreAssert.Equal(190.0, latency.P95Ms, "95th percentile");
            CoreAssert.Equal(105.0, latency.MeanMs, "mean");
            CoreAssert.Equal(200.0, latency.MaximumMs, "maximum");
            CoreAssert.Equal("reports", latency.Source, "trials without a model time");

            // Of 1000 ms the model took 70, and the trials of a replay are those of its parent.
            Run again = new Run { TenantId = tenant.Id, Name = "again", Model = "m2", Source = RunSourceEnum.Replay, ParentRunId = a.Id, CreatedUtc = start.AddDays(-9) };
            Run crowded = new Run { TenantId = tenant.Id, Name = "crowded", Model = "m2", CreatedUtc = start.AddDays(-9) };
            await db.Runs.CreateManyAsync(new List<Run> { again, crowded }, ct).ConfigureAwait(false);
            await db.Trials.CreateManyAsync(new List<Run> { again, crowded }.Select(r => new Trial { TenantId = tenant.Id, RunId = r.Id, CaseId = "c", Dimension = "safety", Status = "graded", DurationMs = 1000, ModelMs = 70, RequestWaitMs = 930, Missing = new Dictionary<string, string> { { "generatingMs", "endpointDidNotStream" } } }).ToList(), ct).ConfigureAwait(false);
            LatencyGroup model = (await db.Analytics.LatencyAsync(scope, new AnalyticsFilter { Model = "m2" }, ct).ConfigureAwait(false)).Single();
            CoreAssert.Equal("trials 1 70", model.Source + " " + model.Count + " " + model.MedianMs, "time of the model without waits");
            // One request was answered after 40 ms, the other ran into a time limit.
            ModelRequest asked = await db.ModelRequests.CreateAsync(new ModelRequest { TenantId = tenant.Id, RunId = crowded.Id, Purpose = "subject" }, ct).ConfigureAwait(false);
            await db.RequestAttempts.CreateManyAsync(new List<RequestAttempt>
            {
                new RequestAttempt { TenantId = tenant.Id, RunId = crowded.Id, RequestId = asked.Id, Number = 1, TotalMs = 1800000, ErrorClass = "timeout" },
                new RequestAttempt { TenantId = tenant.Id, RunId = crowded.Id, RequestId = asked.Id, Number = 2, TotalMs = 40 }
            }, ct).ConfigureAwait(false);
            LatencyGroup answered = (await db.Analytics.LatencyAsync(scope, new AnalyticsFilter { Model = "m2" }, ct).ConfigureAwait(false)).Single(g => g.Source == "attempts");
            CoreAssert.Equal("1 40 40", answered.Count + " " + answered.MedianMs + " " + answered.MaximumMs, "a request that failed has no response time");
            await db.Runs.DeleteAsync(scope, again.Id, ct).ConfigureAwait(false);
            await db.Runs.DeleteAsync(scope, crowded.Id, ct).ConfigureAwait(false);
            UsageGroup byModel = (await db.Analytics.UsageAsync(scope, new AnalyticsFilter(), ct).ConfigureAwait(false)).Single();
            CoreAssert.Equal(11L, byModel.InputTokens, "input tokens by model");
            CoreAssert.Equal(0.25m, byModel.CostUsd, "cost by model");
            CoreAssert.Equal("2026-05-02 2026-05-01", String.Join(" ", (await db.Analytics.UsageAsync(scope, new AnalyticsFilter { GroupBy = "day" }, ct).ConfigureAwait(false)).Select(g => g.Key)), "days in UTC");
            await ServerAssert.CodeAsync(ErrorCodes.ValidationFailed, () => db.Analytics.UsageAsync(scope, new AnalyticsFilter { GroupBy = "x" }, ct), "unknown group").ConfigureAwait(false);
            ErrorGroup error = (await db.Analytics.ErrorsAsync(scope, new AnalyticsFilter(), ct).ConfigureAwait(false)).Single();
            CoreAssert.Equal("timeout m1 1 slow", error.ErrorClass + " " + error.Model + " " + error.Count + " " + error.Example, "error group");
            CoreAssert.Equal(210L, (await db.Analytics.RunUsageAsync(a.Id, ct).ConfigureAwait(false)).ByTemplate.Single().InputTokens, "usage of a template");

            await db.ToolCalls.CreateAsync(new ToolCallRecord { TenantId = tenant.Id, RunId = a.Id, TrialId = trials[0].Id, Name = "read", StartOffsetMs = 5, IsError = true }, ct).ConfigureAwait(false);
            await db.Turns.CreateAsync(new Turn { TenantId = tenant.Id, RunId = a.Id, TrialId = trials[0].Id, SessionId = "s", StartOffsetMs = 1 }, ct).ConfigureAwait(false);
            await db.Checks.CreateAsync(new Check { TenantId = tenant.Id, RunId = a.Id, TrialId = trials[0].Id, CaseId = "c", CheckKey = "k", Status = "passed" }, ct).ConfigureAwait(false);
            await db.JudgeVotes.CreateAsync(new JudgeVote { TenantId = tenant.Id, RunId = a.Id, TrialId = trials[0].Id, Passed = false }, ct).ConfigureAwait(false);
            List<TimelineItem> timeline = await db.Analytics.TimelineAsync(trials[0].Id, ct).ConfigureAwait(false);
            CoreAssert.Equal("turn: toolCall:error check:passed judgeVote:failed", String.Join(" ", timeline.Select(t => t.Kind + ":" + t.Status)), "timeline");
            Tenant other = await TenantAsync(db, ct).ConfigureAwait(false);
            CoreAssert.Equal(0L, (await db.Analytics.ScoresAsync(TenantScope.For(other.Id), new AnalyticsFilter(), ct).ConfigureAwait(false)).TotalRecords, "scores of another tenant");
        }
    }
}
