namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle.Catalog;
    using Waffle.Configuration;
    using Waffle.Server;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Runs;

    /// <summary>
    /// Planning, starting and controlling runs over HTTP, with a scripted executor.
    /// </summary>
    public static class RunApiTests
    {
        /// <summary>
        /// The suite for one database.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ScriptedExecutor executor = new ScriptedExecutor();
            ApiSuite suite = new ApiSuite("ServerRunApi", "Run routes", kind) { Options = () => new ServerOptions { Executors = new List<Func<ServerServices, IRunExecutor>> { services => executor } } };
            suite.Settings["WAFFLE_RUNS_MAX_ACTIVE"] = "3";
            suite.Settings["WAFFLE_RUNS_MAX_ACTIVE_PER_TENANT"] = "2";
            suite.Add("Plan", "A plan counts cases, trials and cost and sends nothing", PlanAsync);
            suite.Add("Validation", "Wrong start requests are refused with the field", ValidationAsync);
            suite.Add("Complete", "A run is queued, executed and stored with its results, settings and events", (h, ct) => CompleteAsync(h, executor, ct));
            suite.Add("Seed", "The seed of the request, the profile or the ranking is the one that the run uses, and only a run without any draws one", (h, ct) => SeedAsync(h, executor, ct));
            suite.Add("Idempotency", "An idempotency key gives the first run again, also under concurrency", IdempotencyAsync);
            suite.Add("Failure", "A crash and a known failure end as failed, without details of the crash", FailureAsync);
            suite.Add("Control", "Runs can be paused, continued and cancelled in every state that allows it", (h, ct) => ControlAsync(h, executor, ct));
            suite.Add("Limits", "Limits for all tenants and for one tenant hold, and waiting runs start later", (h, ct) => LimitsAsync(h, executor, ct));
            suite.Add("Restart", "Runs continue after a restart of the server", (h, ct) => RestartAsync(h, executor, ct));
            suite.Add("Stale", "An attempt that lost its run cannot write any more", (h, ct) => StaleAsync(h, executor, ct));
            suite.Add("Clone", "A run can be started again with the settings it had", (h, ct) => CloneAsync(h, executor, ct));
            suite.Add("Request", "The request of a run starts the same run again, also when its profile was changed or deleted", RequestAsync);
            suite.Add("Replay", "Stored conversations can be judged again", (h, ct) => ReplayAsync(h, executor, ct));
            suite.Add("Records", "Names, labels, pins and deletion", RecordsAsync);
            suite.Add("Hardware", "A run keeps what its model ran on, and lists and rankings can be limited to it", HardwareAsync);
            suite.Add("Deleted", "A run whose subject is gone fails instead of waiting forever", DeletedAsync);
            suite.Add("Runner", "Work that needs a runner is refused with the reason", RunnerAsync);
            suite.Add("Off", "Without the server's executor nothing starts", OffAsync);
            return suite.Build();
        }

        private static async Task<string> SubjectAsync(ApiClient client, CancellationToken ct, bool runnerOnly = false)
        {
            return await SampleWorld.IdAsync(client, "subjects", new { name = "s " + Guid.NewGuid().ToString("N"), access = "api", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "m", inputPricePerMillionTokens = 1, outputPricePerMillionTokens = 2, runnerOnly }, ct).ConfigureAwait(false);
        }

        private static async Task<Run> StartAsync(ApiClient client, string name, CancellationToken ct, string? subject = null)
        {
            subject ??= await SubjectAsync(client, ct).ConfigureAwait(false);
            return (await client.PostAsync("/api/v1/runs", new { name, subjectId = subject, selection = new string[] { "ambiguity" } }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
        }

        private static async Task<Run> ReadAsync(ApiClient client, string id, CancellationToken ct)
        {
            return (await client.GetAsync("/api/v1/runs/" + id, ct).ConfigureAwait(false)).Expect(200).As<Run>();
        }

        private static async Task<Run> WaitAsync(ApiClient client, string id, RunStateEnum state, CancellationToken ct)
        {
            Run run = await ReadAsync(client, id, ct).ConfigureAwait(false);
            for (int i = 0; i < 2400 && run.State != state; i++)
            {
                await Task.Delay(25, ct).ConfigureAwait(false);
                run = await ReadAsync(client, id, ct).ConfigureAwait(false);
            }
            CoreAssert.Equal(state, run.State, "state of " + run.Name + " (" + run.ErrorCode + " " + run.ErrorMessage + ")");
            return run;
        }

        private static async Task<RunExecution> ExecutionAsync(ScriptedExecutor executor, string id, int count, CancellationToken ct)
        {
            for (int i = 0; i < 2400; i++)
            {
                if (executor.Seen.TryGetValue(id, out System.Collections.Concurrent.ConcurrentQueue<RunExecution>? found) && found.Count >= count) return found.Last();
                await Task.Delay(25, ct).ConfigureAwait(false);
            }
            throw new InvalidOperationException("The executor never got the run.");
        }

        private static string Names(RunPlanResponse plan)
        {
            return String.Join(",", plan.Dimensions.Select(d => d.Dimension).OrderBy(n => n, StringComparer.Ordinal));
        }

        private static string Quick()
        {
            return String.Join(",", DimensionCatalog.GetPreset(DimensionCatalog.DefaultSelection)!.OrderBy(n => n, StringComparer.Ordinal));
        }

        private static async Task HardwareAsync(ServerHost host, CancellationToken ct)
        {
            string named = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "hw " + Guid.NewGuid().ToString("N"), access = "api", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "m", hardware = " NVIDIA GB10 " }, ct).ConfigureAwait(false);
            Run run = await StartAsync(host.Admin, "hardware", ct, named).ConfigureAwait(false);
            CoreAssert.Equal("NVIDIA GB10", run.Hardware, "copied from the subject");
            (await host.Admin.PutAsync("/api/v1/subjects/" + named, new { hardware = "" }, ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.Equal<string?>(null, (await StartAsync(host.Admin, "no hardware", ct, named).ConfigureAwait(false)).Hardware, "an unknown address says nothing");
            CoreAssert.Equal("NVIDIA GB10", (await ReadAsync(host.Admin, run.Id, ct).ConfigureAwait(false)).Hardware, "a later change of the subject leaves the run as it was");
            CoreAssert.Equal(run.Id, (await host.Viewer.GetAsync("/api/v1/runs?hardware=NVIDIA%20GB10&subjectId=" + named, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Run>>().Objects.Single().Id, "filter");
            (await host.Viewer.GetAsync("/api/v1/analytics/leaderboard?hardware=NVIDIA%20GB10", ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.Equal("DGX", (await host.Admin.SendAsync("PATCH", "/api/v1/runs/" + run.Id, new { hardware = "DGX" }, ct).ConfigureAwait(false)).Expect(200).As<Run>().Hardware, "changed on the run");
            CoreAssert.Equal("DGX", (await host.Admin.SendAsync("PATCH", "/api/v1/runs/" + run.Id, new { name = "other" }, ct).ConfigureAwait(false)).Expect(200).As<Run>().Hardware, "left out, it stays");
            CoreAssert.Equal<string?>(null, (await host.Admin.SendAsync("PATCH", "/api/v1/runs/" + run.Id, new { hardware = "" }, ct).ConfigureAwait(false)).Expect(200).As<Run>().Hardware, "empty removes it");
            (await host.Admin.SendAsync("PATCH", "/api/v1/runs/" + run.Id, new { hardware = new string('x', 129) }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "hardware");
            // The next test listens to the states of runs.
            await SampleWorld.WaitRunsAsync(host.Admin, ct).ConfigureAwait(false);
            foreach (string[] known in new string[][] { new string[] { "ollama", "https://ollama.com/v1", "Ollama Cloud" }, new string[] { "openai", "https://api.openai.com/v1", "OpenAI" }, new string[] { "openai", "https://notollama.com/v1", "" } })
                CoreAssert.Equal(known[2], Waffle.Server.Core.Endpoints.EndpointHardware.Of("api", known[0], new Uri(known[1]).Host) ?? "", known[1]);
            CoreAssert.Equal("Anthropic", Waffle.Server.Core.Endpoints.EndpointHardware.Of("api", "anthropic", null), "the public endpoint of a provider");
            CoreAssert.Equal<string?>(null, Waffle.Server.Core.Endpoints.EndpointHardware.Of("harness", "openai", null), "an agent can use any model");
        }

        private static async Task PlanAsync(ServerHost host, CancellationToken ct)
        {
            string subject = await SubjectAsync(host.Admin, ct).ConfigureAwait(false);
            RunPlanResponse plan = (await host.Admin.PostAsync("/api/v1/runs/plan", new { subjectId = subject, selection = new string[] { "ambiguity", "agency" }, settings = new { trials = 2, variants = 1 } }, ct).ConfigureAwait(false)).Expect(200).As<RunPlanResponse>();
            CoreAssert.True(plan.Cases > 0 && plan.ApplicableCases <= plan.Cases && plan.Trials == plan.ApplicableCases * 2 && plan.EstimatedRequests >= plan.Trials, "counts: " + plan.Cases + " " + plan.Trials);
            CoreAssert.True(plan.EstimatedCostUsd > 0 && plan.Dimensions.Count == 2 && plan.Dimensions.Sum(d => d.Trials) == plan.Trials, "cost and dimensions");
            CoreAssert.True(plan.Executors.Single().Eligible && plan.Settings.Any(s => s.Name == "trials" && s.Value == "2") && !plan.Messages.Any(m => m.Code == RunMessageCodes.NoJudge), "executors, settings, and no word about a judge that nothing needs");
            // A misspelled name would otherwise start every dimension.
            foreach (string path in new string[] { "/api/v1/runs/plan", "/api/v1/runs" })
            {
                ApiReply refused = await host.Admin.PostAsync(path, new { subjectId = subject, dimensions = new string[] { "ambiguity" } }, ct).ConfigureAwait(false);
                refused.Fails(400, "validationFailed", "dimensions");
                CoreAssert.True(refused.Text.Contains("dimensions", StringComparison.Ordinal), "the unknown field is named: " + refused.Text);
            }
            RunPlanResponse all = (await host.Admin.PostAsync("/api/v1/runs/plan", new { subjectId = subject }, ct).ConfigureAwait(false)).Expect(200).As<RunPlanResponse>();
            CoreAssert.Equal(Quick(), Names(all), "no selection means quick, as in waffle run");
            string trials = RunSettingCatalog.Find("trials")!.DefaultText!;
            CoreAssert.True(all.Settings.Any(s => s.Name == "trials" && s.Value == trials) && all.Trials == all.ApplicableCases * Int32.Parse(trials, System.Globalization.CultureInfo.InvariantCulture), "trials without a setting: " + all.Trials + " of " + all.ApplicableCases + " cases");
            RunPlanResponse every = (await host.Admin.PostAsync("/api/v1/runs/plan", new { subjectId = subject, selection = new string[] { "all" } }, ct).ConfigureAwait(false)).Expect(200).As<RunPlanResponse>();
            CoreAssert.True(every.Dimensions.Count > 15, "all is still there: " + every.Dimensions.Count);
            CoreAssert.True(every.Messages.Any(m => m.Code == RunMessageCodes.NoJudge), "checks that need a judge are not graded without one");
            RunPlanResponse quick = (await host.Admin.PostAsync("/api/v1/runs/plan", new { subjectId = subject, selection = (string[]?)null }, ct).ConfigureAwait(false)).Expect(200).As<RunPlanResponse>();
            CoreAssert.Equal(Quick(), Names(quick), "null is the same as leaving it out");
            foreach (string path in new string[] { "/api/v1/runs/plan", "/api/v1/runs" })
                (await host.Admin.PostAsync(path, new { subjectId = subject, selection = Array.Empty<string>() }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "selection");
            object chosen = new { schemaVersion = "1.0", name = "p", selection = new string[] { "agency" } };
            CoreAssert.Equal("agency", Names((await host.Admin.PostAsync("/api/v1/runs/plan", new { subjectId = subject, profile = chosen }, ct).ConfigureAwait(false)).Expect(200).As<RunPlanResponse>()), "the profile's selection wins over the default");
            CoreAssert.Equal("ambiguity", Names((await host.Admin.PostAsync("/api/v1/runs/plan", new { subjectId = subject, profile = chosen, selection = new string[] { "ambiguity" } }, ct).ConfigureAwait(false)).Expect(200).As<RunPlanResponse>()), "the request's selection wins over the profile");
            CoreAssert.Equal(Quick(), Names((await host.Admin.PostAsync("/api/v1/runs/plan", new { subjectId = subject, profile = new { schemaVersion = "1.0", name = "p" } }, ct).ConfigureAwait(false)).Expect(200).As<RunPlanResponse>()), "a profile without a selection");
            string suite = await SampleWorld.IdAsync(host.Admin, "suites", new { name = "plan", files = new object[] { new { path = "a.json", content = SampleWorld.SuiteDocument } } }, ct).ConfigureAwait(false);
            CoreAssert.Equal(1, (await host.Admin.PostAsync("/api/v1/runs/plan", new { subjectId = subject, suiteIds = new string[] { suite }, selection = new string[] { "ambiguity.mine" }, settings = new { variants = 1 } }, ct).ConfigureAwait(false)).Expect(200).As<RunPlanResponse>().Cases, "a template of a stored suite");
            CoreAssert.Equal(0L, (await host.Admin.GetAsync("/api/v1/runs", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Run>>().TotalRecords, "a plan stores no run");
        }

        private static async Task ValidationAsync(ServerHost host, CancellationToken ct)
        {
            string subject = await SubjectAsync(host.Admin, ct).ConfigureAwait(false);
            Dictionary<string, object> cases = new Dictionary<string, object>
            {
                { "subjectId", "sub_nothing" }, { "judgeId", "jdg_nothing" }, { "executor", "magic" }, { "runnerId", "rnr_nothing" }, { "labels", new Dictionary<string, string> { { "", "x" } } }
            };
            foreach (KeyValuePair<string, object> item in cases)
            {
                Dictionary<string, object> body = new Dictionary<string, object> { { "subjectId", subject } };
                body[item.Key] = item.Value;
                foreach (string path in new string[] { "/api/v1/runs", "/api/v1/runs/plan" }) (await host.Admin.PostAsync(path, body, ct).ConfigureAwait(false)).Fails(400, "validationFailed", item.Key);
            }
            (await host.Admin.PostAsync("/api/v1/runs", new { }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "subjectId");
            (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection = new string[] { "nonsense" } }, ct).ConfigureAwait(false)).Fails(400, "selectionInvalid", "selection");
            (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, settings = new { trials = 0 } }, ct).ConfigureAwait(false)).Fails(400, "profileInvalid", "settings.trials");
            (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, settings = new { sed = 1 } }, ct).ConfigureAwait(false)).Fails(400, "profileInvalid", "settings.sed");
            (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, settings = new { limits = new { maxToken = 1 } } }, ct).ConfigureAwait(false)).Fails(400, "profileInvalid", "settings.limits.maxToken");
            (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, profile = new { schemaVersion = "1.0", name = "p", defaults = new { sed = 1 } } }, ct).ConfigureAwait(false)).Fails(400, "profileInvalid", "profile.defaults.sed");
            (await host.Admin.PostAsync("/api/v1/profiles/resolve", new { settings = new { sed = 1 } }, ct).ConfigureAwait(false)).Fails(400, "profileInvalid", "settings.sed");
            (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, labels = new { team = 5 } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "labels.team");
            (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection = new object[] { "ambiguity", 5 } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "selection[1]");
            (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, profileId = "prf_nothing" }, ct).ConfigureAwait(false)).Fails(404, "notFound");
            (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, idempotencyKey = new string('k', 200) }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "idempotencyKey");
            await host.Admin.PutAsync("/api/v1/subjects/" + subject, new { active = false }, ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "subjectId");
        }

        private static async Task CompleteAsync(ServerHost host, ScriptedExecutor executor, CancellationToken ct)
        {
            string subject = await SubjectAsync(host.Admin, ct).ConfigureAwait(false);
            string profile = await SampleWorld.IdAsync(host.Admin, "profiles", new { name = "run profile", document = new { schemaVersion = "1.0", name = "p", defaults = new { trials = 2, limits = new { maxTokens = 5000 } } } }, ct).ConfigureAwait(false);
            Run created = (await host.Admin.PostAsync("/api/v1/runs", new { name = "complete", subjectId = subject, profileId = profile, selection = new string[] { "ambiguity" }, labels = new Dictionary<string, string> { { "team", "x" } } }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            CoreAssert.True(created.State == RunStateEnum.Queued && created.Source == RunSourceEnum.Server && created.Trials == 2 && created.MaxTokens == 5000 && created.Seed > 0 && created.CreatedByUserId == host.Admin.UserId && created.TrialCount > 0, "created run");
            Run done = await WaitAsync(host.Viewer, created.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(done.OverallScore != null && done.CompletedTrials > 0 && done.StartedUtc != null && done.CompletedUtc >= done.StartedUtc && done.ExecutorName == "Scripted" && done.ProfileId == profile && done.Labels["team"] == "x", "completed run");
            RunExecution seen = await ExecutionAsync(executor, created.Id, 1, ct).ConfigureAwait(false);
            CoreAssert.True(seen.Settings!.Seed == created.Seed && seen.Profile!.Defaults.Trials == 2 && seen.Subject!.Id == subject, "what the executor got");
            List<RunSetting> settings = (await host.Viewer.GetAsync("/api/v1/runs/" + created.Id + "/settings?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunSetting>>().Objects;
            CoreAssert.True(settings.Any(s => s.Name == "trials" && s.Value == "2") && settings.Any(s => s.Name == "seed" && s.Value == created.Seed.ToString() && s.Origin == "drawn"), "stored settings");
            RunEvent first = (await host.Viewer.GetAsync("/api/v1/runs/" + created.Id + "/events", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunEvent>>().Objects.First();
            CoreAssert.Equal("attempt 1", first.Message!, "stored event");
            CoreAssert.True((await host.Viewer.GetAsync("/api/v1/runs/" + created.Id + "/cases", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunCase>>().TotalRecords == done.CaseCount, "cases");
            CoreAssert.Equal(1L, (await host.Viewer.GetAsync("/api/v1/runs?labelName=team&labelValue=x&state=completed", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Run>>().TotalRecords, "filter by label and state");
            // Changing the profile afterwards must not change the run.
            await host.Admin.PutAsync("/api/v1/profiles/" + profile, new { document = new { schemaVersion = "1.0", name = "p", defaults = new { trials = 7 } } }, ct).ConfigureAwait(false);
            CoreAssert.Equal(2, (await ReadAsync(host.Viewer, created.Id, ct).ConfigureAwait(false)).Trials, "trials after the profile changed");
        }

        private static async Task SeedAsync(ServerHost host, ScriptedExecutor executor, CancellationToken ct)
        {
            string subject = await SubjectAsync(host.Admin, ct).ConfigureAwait(false);
            string profile = await SampleWorld.IdAsync(host.Admin, "profiles", new { name = "seeded", document = new { schemaVersion = "1.0", name = "seeded", selection = new string[] { "ambiguity" }, defaults = new { seed = 4711 } } }, ct).ConfigureAwait(false);
            string plain = await SampleWorld.IdAsync(host.Admin, "profiles", new { name = "no seed", document = new { schemaVersion = "1.0", name = "plain", selection = new string[] { "ambiguity" } } }, ct).ConfigureAwait(false);

            // Both runs wait, because a finished run has the cases of its report and no longer the planned ones.
            Run first = await SeededAsync(host, executor, new { name = "wait profile 1", subjectId = subject, profileId = profile }, 4711, "4711", ct).ConfigureAwait(false);
            Run second = await SeededAsync(host, executor, new { name = "wait profile 2", subjectId = subject, profileId = profile }, 4711, "4711", ct).ConfigureAwait(false);
            CoreAssert.Equal(await CasesAsync(host, first, ct).ConfigureAwait(false), await CasesAsync(host, second, ct).ConfigureAwait(false), "two runs of one profile have the same cases");
            foreach (Run waiting in new Run[] { first, second }) (await host.Admin.PostAsync("/api/v1/runs/" + waiting.Id + "/cancel", null, ct).ConfigureAwait(false)).Expect(202);
            await SeededAsync(host, executor, new { name = "request", subjectId = subject, profileId = profile, settings = new { seed = 0 } }, 0, "0", ct).ConfigureAwait(false);
            await SeededAsync(host, executor, new { name = "ranking", subjectId = subject, selection = new string[] { "ranking" } }, DimensionCatalog.RankingSeed, null, ct).ConfigureAwait(false);

            Run drawn = await SeededAsync(host, executor, new { name = "drawn 1", subjectId = subject, profileId = plain }, null, null, ct).ConfigureAwait(false);
            Run other = await SeededAsync(host, executor, new { name = "drawn 2", subjectId = subject, profileId = plain }, null, null, ct).ConfigureAwait(false);
            CoreAssert.True(drawn.Seed > 0 && other.Seed > 0 && drawn.Seed != other.Seed, "drawn seeds");
        }

        // The run, what its executor got and the stored setting have to say the same seed.
        private static async Task<Run> SeededAsync(ServerHost host, ScriptedExecutor executor, object request, int? expected, string? setting, CancellationToken ct)
        {
            Run created = (await host.Admin.PostAsync("/api/v1/runs", request, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            if (expected != null) CoreAssert.True(created.Seed == expected, created.Name + " has the seed " + created.Seed);
            RunExecution seen = await ExecutionAsync(executor, created.Id, 1, ct).ConfigureAwait(false);
            CoreAssert.True(seen.Settings!.Seed == created.Seed, created.Name + ": the executor got " + seen.Settings!.Seed);
            List<RunSetting> settings = (await host.Viewer.GetAsync("/api/v1/runs/" + created.Id + "/settings?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunSetting>>().Objects;
            CoreAssert.True(settings.Any(s => s.Name == "seed" && s.Value == (setting ?? created.Seed.ToString()) && (s.Origin == "drawn") == (setting == null)), created.Name + ": stored setting");
            return created;
        }

        private static async Task<string> CasesAsync(ServerHost host, Run run, CancellationToken ct)
        {
            List<RunCase> cases = (await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + "/cases?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunCase>>().Objects;
            CoreAssert.True(cases.Count > 0, "cases of " + run.Name);
            return String.Join("\n", cases.OrderBy(c => c.CaseKey, StringComparer.Ordinal).Select(c => c.CaseKey + " " + String.Join(",", c.Parameters.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value))));
        }

        private static async Task IdempotencyAsync(ServerHost host, CancellationToken ct)
        {
            string subject = await SubjectAsync(host.Admin, ct).ConfigureAwait(false);
            object body = new { name = "once", subjectId = subject, selection = new string[] { "ambiguity" }, idempotencyKey = "key-1" };
            Run first = (await host.Admin.PostAsync("/api/v1/runs", body, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            CoreAssert.Equal(first.Id, (await host.Admin.PostAsync("/api/v1/runs", body, ct).ConfigureAwait(false)).Expect(200).As<Run>().Id, "same run");
            (await host.Admin.PostAsync("/api/v1/runs", new { name = "twice", subjectId = subject, idempotencyKey = "key-1" }, ct).ConfigureAwait(false)).Fails(409, "idempotencyMismatch");
            string other = await SubjectAsync(host.OtherAdmin, ct).ConfigureAwait(false);
            (await host.OtherAdmin.PostAsync("/api/v1/runs", new { subjectId = other, selection = new string[] { "ambiguity" }, idempotencyKey = "key-1" }, ct).ConfigureAwait(false)).Expect(201);
            ApiClient client = new ApiClient(host.Server.BaseUrl, host.Admin.Token);
            client.Headers["idempotency-key"] = "key-2";
            object plain = new { name = "header", subjectId = subject, selection = new string[] { "ambiguity" } };
            ApiReply[] replies = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => client.PostAsync("/api/v1/runs", plain, ct))).ConfigureAwait(false);
            CoreAssert.True(replies.All(r => r.Status == 200 || r.Status == 201), "statuses: " + String.Join(" ", replies.Select(r => r.Status + (r.Status > 201 ? r.Text : ""))));
            CoreAssert.Equal(1, replies.Select(r => r.As<Run>().Id).Distinct().Count(), "one run for one key");
            CoreAssert.Equal(1, replies.Count(r => r.Status == 201), "created once");
        }

        private static async Task FailureAsync(ServerHost host, CancellationToken ct)
        {
            Run crash = await WaitAsync(host.Admin, (await StartAsync(host.Admin, "crash", ct).ConfigureAwait(false)).Id, RunStateEnum.Failed, ct).ConfigureAwait(false);
            CoreAssert.True(crash.ErrorCode == "internalError" && !crash.ErrorMessage!.Contains("secret detail", StringComparison.Ordinal) && crash.CompletedUtc != null, "crash: " + crash.ErrorMessage);
            Run refused = await WaitAsync(host.Admin, (await StartAsync(host.Admin, "refused", ct).ConfigureAwait(false)).Id, RunStateEnum.Failed, ct).ConfigureAwait(false);
            CoreAssert.True(refused.ErrorCode == "endpointFailed" && refused.ErrorMessage == "The model did not answer.", "known failure");
            (await host.Viewer.GetAsync("/api/v1/runs/" + crash.Id + "/report", ct).ConfigureAwait(false)).Fails(404, "notFound");
            (await host.Admin.PostAsync("/api/v1/runs/" + crash.Id + "/resume", null, ct).ConfigureAwait(false)).Expect(202);
            Run again = await WaitAsync(host.Admin, crash.Id, RunStateEnum.Failed, ct).ConfigureAwait(false);
            for (int i = 0; i < 2400 && again.Epoch < 2; i++)
            {
                await Task.Delay(25, ct).ConfigureAwait(false);
                again = await ReadAsync(host.Admin, crash.Id, ct).ConfigureAwait(false);
            }
            CoreAssert.Equal(2, again.Epoch, "a second attempt");
        }

        private static async Task ControlAsync(ServerHost host, ScriptedExecutor executor, CancellationToken ct)
        {
            Run run = await StartAsync(host.Admin, "wait control", ct).ConfigureAwait(false);
            await WaitAsync(host.Admin, run.Id, RunStateEnum.Running, ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/resume", null, ct).ConfigureAwait(false)).Fails(409, "invalidState");
            (await host.Admin.DeleteAsync("/api/v1/runs/" + run.Id, ct).ConfigureAwait(false)).Fails(409, "invalidState");
            (await host.Admin.DeleteAsync("/api/v1/subjects/" + run.SubjectId, ct).ConfigureAwait(false)).Fails(409, "inUse");
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/pause", null, ct).ConfigureAwait(false)).Expect(202);
            await WaitAsync(host.Admin, run.Id, RunStateEnum.Paused, ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/pause", null, ct).ConfigureAwait(false)).Fails(409, "invalidState");
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/resume", null, ct).ConfigureAwait(false)).Expect(202);
            RunExecution second = await ExecutionAsync(executor, run.Id, 2, ct).ConfigureAwait(false);
            List<RunJournalEntry> journal = await second.ReadJournalAsync(ct).ConfigureAwait(false);
            CoreAssert.True(second.Run.Epoch == 2 && journal.Count == 1 && journal[0].Epoch == 1, "the journal keeps the first record of a key: " + journal.Count);
            await WaitAsync(host.Admin, run.Id, RunStateEnum.Running, ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/cancel", null, ct).ConfigureAwait(false)).Expect(202);
            Run cancelled = await WaitAsync(host.Admin, run.Id, RunStateEnum.Cancelled, ct).ConfigureAwait(false);
            CoreAssert.True(cancelled.CompletedUtc != null, "end of a cancelled run");
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/cancel", null, ct).ConfigureAwait(false)).Fails(409, "invalidState");
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/resume", null, ct).ConfigureAwait(false)).Expect(202);
            await WaitAsync(host.Admin, run.Id, RunStateEnum.Running, ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/cancel", null, ct).ConfigureAwait(false)).Expect(202);
            await WaitAsync(host.Admin, run.Id, RunStateEnum.Cancelled, ct).ConfigureAwait(false);
        }

        private static async Task LimitsAsync(ServerHost host, ScriptedExecutor executor, CancellationToken ct)
        {
            List<Run> mine = new List<Run>();
            for (int i = 0; i < 4; i++) mine.Add(await StartAsync(host.Admin, "wait limit " + i, ct).ConfigureAwait(false));
            Run other = await StartAsync(host.OtherAdmin, "wait other", ct).ConfigureAwait(false);
            await WaitAsync(host.OtherAdmin, other.Id, RunStateEnum.Running, ct).ConfigureAwait(false);
            await WaitAsync(host.Admin, mine[0].Id, RunStateEnum.Running, ct).ConfigureAwait(false);
            await WaitAsync(host.Admin, mine[1].Id, RunStateEnum.Running, ct).ConfigureAwait(false);
            await Task.Delay(300, ct).ConfigureAwait(false);
            CoreAssert.Equal(RunStateEnum.Queued, (await ReadAsync(host.Admin, mine[2].Id, ct).ConfigureAwait(false)).State, "a third run of the tenant waits");
            (await host.Admin.PostAsync("/api/v1/runs/" + mine[3].Id + "/pause", null, ct).ConfigureAwait(false)).Expect(202);
            CoreAssert.Equal(RunStateEnum.Paused, (await ReadAsync(host.Admin, mine[3].Id, ct).ConfigureAwait(false)).State, "a waiting run pauses at once");
            (await host.Admin.PostAsync("/api/v1/runs/" + mine[3].Id + "/cancel", null, ct).ConfigureAwait(false)).Expect(202);
            executor.Release.SetResult();
            foreach (Run run in mine.Take(3)) await WaitAsync(host.Admin, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            await WaitAsync(host.OtherAdmin, other.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            executor.Release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            CoreAssert.True(executor.MostActive <= 3, "most active: " + executor.MostActive);
        }

        private static async Task RestartAsync(ServerHost host, ScriptedExecutor executor, CancellationToken ct)
        {
            Run run = await StartAsync(host.Admin, "wait restart", ct).ConfigureAwait(false);
            // The state changes before the executor gets the run, so the state alone does not say that the first attempt began.
            await ExecutionAsync(executor, run.Id, 1, ct).ConfigureAwait(false);
            await WaitAsync(host.Admin, run.Id, RunStateEnum.Running, ct).ConfigureAwait(false);
            // A run is in the state Running a moment before its executor gets it.
            await ExecutionAsync(executor, run.Id, 1, ct).ConfigureAwait(false);
            await host.RestartAsync(ct).ConfigureAwait(false);
            RunExecution second = await ExecutionAsync(executor, run.Id, 2, ct).ConfigureAwait(false);
            CoreAssert.True(second.Run.Epoch == 2 && second.Settings!.Seed == run.Seed, "the second attempt has the same seed");
            executor.Release.SetResult();
            await WaitAsync(host.Admin, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            executor.Release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            // A server that was killed leaves states behind that nobody works on.
            IDatabase db = host.Server.Services.Database;
            Dictionary<RunStateEnum, RunStateEnum> left = new Dictionary<RunStateEnum, RunStateEnum> { { RunStateEnum.Pausing, RunStateEnum.Paused }, { RunStateEnum.Cancelling, RunStateEnum.Cancelled } };
            Dictionary<string, RunStateEnum> expected = new Dictionary<string, RunStateEnum>();
            foreach (KeyValuePair<RunStateEnum, RunStateEnum> item in left) expected[(await db.Runs.CreateAsync(new Run { TenantId = host.Admin.TenantId, Name = "left " + item.Key, State = item.Key }, ct).ConfigureAwait(false)).Id] = item.Value;
            await host.RestartAsync(ct).ConfigureAwait(false);
            foreach (KeyValuePair<string, RunStateEnum> item in expected) await WaitAsync(host.Admin, item.Key, item.Value, ct).ConfigureAwait(false);
        }

        private static async Task StaleAsync(ServerHost host, ScriptedExecutor executor, CancellationToken ct)
        {
            Run run = await StartAsync(host.Admin, "wait stale", ct).ConfigureAwait(false);
            RunExecution first = await ExecutionAsync(executor, run.Id, 1, ct).ConfigureAwait(false);
            await WaitAsync(host.Admin, run.Id, RunStateEnum.Running, ct).ConfigureAwait(false);
            CoreAssert.True(await first.RecordAsync(new RunEvent { Kind = "warning", Severity = "warning", Message = "in time" }, ct).ConfigureAwait(false), "the owner can write");
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/pause", null, ct).ConfigureAwait(false)).Expect(202);
            await WaitAsync(host.Admin, run.Id, RunStateEnum.Paused, ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/resume", null, ct).ConfigureAwait(false)).Expect(202);
            await ExecutionAsync(executor, run.Id, 2, ct).ConfigureAwait(false);
            CoreAssert.True(!await first.RecordAsync(new RunEvent { Kind = "warning", Severity = "warning", Message = "too late" }, ct).ConfigureAwait(false), "the former attempt cannot write");
            string events = (await host.Admin.GetAsync("/api/v1/runs/" + run.Id + "/events", ct).ConfigureAwait(false)).Expect(200).Text;
            CoreAssert.True(events.Contains("in time", StringComparison.Ordinal) && !events.Contains("too late", StringComparison.Ordinal), "stored events");
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/cancel", null, ct).ConfigureAwait(false)).Expect(202);
            await WaitAsync(host.Admin, run.Id, RunStateEnum.Cancelled, ct).ConfigureAwait(false);
        }

        private static async Task CloneAsync(ServerHost host, ScriptedExecutor executor, CancellationToken ct)
        {
            string subject = await SubjectAsync(host.Admin, ct).ConfigureAwait(false);
            Run first = (await host.Admin.PostAsync("/api/v1/runs", new { name = "first", subjectId = subject, selection = new string[] { "ambiguity" }, settings = new { trials = 3, seed = 77 } }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            Run clone = (await host.Admin.PostAsync("/api/v1/runs/" + first.Id + "/clone", new { name = "second" }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            CoreAssert.True(clone.Id != first.Id && clone.ParentRunId == first.Id && clone.Trials == 3 && clone.Seed == 77 && clone.Name == "second", "clone");
            Run bySystem = (await host.System.PostAsync("/api/v1/runs/" + first.Id + "/clone", new { }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            CoreAssert.Equal(host.Admin.TenantId, bySystem.TenantId, "a clone stays in the tenant of the first run");
            string imported = (await SampleWorld.ImportAsync(host.Admin, await TestReports.OtherAsync().ConfigureAwait(false), "imported", ct).ConfigureAwait(false)).RunId!;
            (await host.Admin.PostAsync("/api/v1/runs/" + imported + "/clone", new { }, ct).ConfigureAwait(false)).Fails(409, "invalidState");
            (await host.Admin.PostAsync("/api/v1/runs/" + imported + "/resume", null, ct).ConfigureAwait(false)).Fails(409, "invalidState");
            await WaitAsync(host.Admin, clone.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            // A server before 0.2.0 stored no selection in the request and `all` in the run. Its clone must not shrink to quick.
            Run old = (await host.Admin.PostAsync("/api/v1/runs", new { name = "old", subjectId = subject, selection = new string[] { "ambiguity", "agency" } }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            old = await WaitAsync(host.Admin, old.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            Run stored = (await host.Server.Services.Database.Runs.ReadAsync(TenantScope.For(host.Admin.TenantId), old.Id, ct).ConfigureAwait(false))!;
            CoreAssert.Equal("ambiguity,agency", String.Join(",", stored.RequestDocument!.Value.GetProperty("selection").EnumerateArray().Select(e => e.GetString())), "the stored request says what runs");
            JsonObject document = JsonNode.Parse(stored.RequestDocument.Value.GetRawText())!.AsObject();
            document.Remove("selection");
            stored.RequestDocument = ServerJson.ToElement(document);
            await host.Server.Services.Database.Runs.UpdateAsync(stored, ct).ConfigureAwait(false);
            Run again = (await host.Admin.PostAsync("/api/v1/runs/" + old.Id + "/clone", new { name = "old again" }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            CoreAssert.Equal("ambiguity,agency", String.Join(",", again.Selection), "the clone of an old run keeps its selection");
            await WaitAsync(host.Admin, again.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            // What was deleted since is named, and not only the first of it.
            string judge = await SampleWorld.IdAsync(host.Admin, "judges", new { name = "short judge", subjectId = subject }, ct).ConfigureAwait(false);
            string lived = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "short lived", access = "api", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "m" }, ct).ConfigureAwait(false);
            Run orphan = (await host.Admin.PostAsync("/api/v1/runs", new { name = "orphan", subjectId = lived, judgeId = judge, selection = new string[] { "ambiguity" } }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            await WaitAsync(host.Admin, orphan.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(orphan.Steps.Single() == "behavior" && orphan.RecordNames.Count == 2 && orphan.RecordNames[lived] == "short lived" && orphan.RecordNames[judge] == "short judge", "names of the records: " + ServerJson.Serialize(orphan.RecordNames));
            (await host.Admin.DeleteAsync("/api/v1/subjects/" + lived, ct).ConfigureAwait(false)).Expect(204);
            (await host.Admin.PostAsync("/api/v1/runs/" + orphan.Id + "/clone", new { }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "subjectId", "deleted", "name", "short lived");
            (await host.Admin.DeleteAsync("/api/v1/judges/" + judge, ct).ConfigureAwait(false)).Expect(204);
            ApiReply both = await host.System.PostAsync("/api/v1/runs/" + orphan.Id + "/clone", new { }, ct).ConfigureAwait(false);
            both.Fails(400, "validationFailed", "subjectId", "deleted", "name", "short lived");
            both.Fails(400, "validationFailed", "judgeId", "deleted", "name", "short judge");
            (await host.Admin.PostAsync("/api/v1/runs/" + orphan.Id + "/clone", new { subjectId = subject }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "judgeId", "deleted", "name", "short judge");
        }

        private static async Task RequestAsync(ServerHost host, CancellationToken ct)
        {
            string subject = await SubjectAsync(host.Admin, ct).ConfigureAwait(false);
            string profile = await SampleWorld.IdAsync(host.Admin, "profiles", new { name = "mine " + Guid.NewGuid().ToString("N"), document = new { schemaVersion = "1.0", name = "mine", defaults = new { trials = 2 }, steps = new { performance = new { repetitions = 2 } } } }, ct).ConfigureAwait(false);
            string[] selection = new string[] { "ambiguity" };
            object settings = new { seed = 5, minCases = 7 };
            async Task<Run> Start(object body)
            {
                Run run = (await host.Admin.PostAsync("/api/v1/runs", body, ct).ConfigureAwait(false)).Expect(201).As<Run>();
                return await WaitAsync(host.Admin, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            }
            async Task<RunRequest> Read(Run run)
            {
                return (await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + "/request", ct).ConfigureAwait(false)).Expect(200).As<RunRequest>();
            }
            async Task Same(Run run, string what)
            {
                Run again = await Start(await Read(run).ConfigureAwait(false)).ConfigureAwait(false);
                CoreAssert.Equal(run.CaseCount + " " + run.TrialCount + " " + run.Trials + " " + run.Seed + " " + String.Join(",", run.Selection) + " " + run.Labels.Count, again.CaseCount + " " + again.TrialCount + " " + again.Trials + " " + again.Seed + " " + String.Join(",", again.Selection) + " " + again.Labels.Count, what);
                CoreAssert.Equal(await StepsAsync(run).ConfigureAwait(false), await StepsAsync(again).ConfigureAwait(false), what + ", every resolved setting");
            }
            async Task<string> StepsAsync(Run run)
            {
                return String.Join("|", (await host.Admin.GetAsync("/api/v1/runs/" + run.Id + "/settings?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunSetting>>().Objects.OrderBy(s => s.Position).Select(s => s.Step + s.Scope + s.Name + "=" + s.Value));
            }

            Run plain = await Start(new { name = "plain", subjectId = subject, selection, settings, labels = new { team = "a" }, executor = "server", idempotencyKey = Guid.NewGuid().ToString("N") }).ConfigureAwait(false);
            RunRequest request = await Read(plain).ConfigureAwait(false);
            CoreAssert.True(request.Name == "plain" && request.SubjectId == subject && request.Executor == "server" && request.Labels!["team"] == "a" && request.IdempotencyKey == null && request.Profile == null && request.ProfileId == null, "what was asked for: " + ServerJson.Serialize(request));
            CoreAssert.Equal("behavior ambiguity", String.Join(",", request.Steps!) + " " + String.Join(",", request.Selection!), "steps and selection");
            await Same(plain, "a run without a profile").ConfigureAwait(false);

            Run only = await Start(new { subjectId = subject, selection, settings, steps = new string[] { "performance" } }).ConfigureAwait(false);
            request = await Read(only).ConfigureAwait(false);
            CoreAssert.True(request.Profile == null && request.ProfileId == null && String.Join(",", request.Steps!) == "performance", "a choice of steps is no profile: " + ServerJson.Serialize(request));
            await Same(only, "a choice of steps").ConfigureAwait(false);

            Run profiled = await Start(new { subjectId = subject, selection, settings, profileId = profile }).ConfigureAwait(false);
            Run cases = await Start(new { subjectId = subject, selection, settings, profileId = profile, steps = new string[] { "behavior" } }).ConfigureAwait(false);
            request = await Read(profiled).ConfigureAwait(false);
            CoreAssert.True(request.ProfileId == profile && request.Profile == null && String.Join(",", request.Steps!) == "behavior,performance", "the profile is still the same");
            request = await Read(cases).ConfigureAwait(false);
            CoreAssert.True(request.ProfileId == profile && request.Profile == null && String.Join(",", request.Steps!) == "behavior", "also when the run left a step out");
            await Same(cases, "a profile and a choice").ConfigureAwait(false);
            (await host.Admin.SendAsync("PUT", "/api/v1/profiles/" + profile, new { document = new { schemaVersion = "1.0", name = "mine", defaults = new { trials = 5 } } }, ct).ConfigureAwait(false)).Expect(200);
            request = await Read(profiled).ConfigureAwait(false);
            CoreAssert.True(request.ProfileId == null && request.Profile!.Value.GetRawText().Contains("\"trials\":2", StringComparison.Ordinal), "a changed profile comes as it was");
            await Same(profiled, "a changed profile").ConfigureAwait(false);
            (await host.Admin.DeleteAsync("/api/v1/profiles/" + profile, ct).ConfigureAwait(false)).Expect(204);
            await Same(profiled, "a deleted profile").ConfigureAwait(false);

            (await host.OtherViewer.GetAsync("/api/v1/runs/" + plain.Id + "/request", ct).ConfigureAwait(false)).Fails(404, "notFound");
            string imported = (await SampleWorld.ImportAsync(host.Admin, await TestReports.OtherAsync().ConfigureAwait(false), "no request", ct).ConfigureAwait(false)).RunId!;
            (await host.Admin.GetAsync("/api/v1/runs/" + imported + "/request", ct).ConfigureAwait(false)).Fails(409, "invalidState");
        }

        private static async Task ReplayAsync(ServerHost host, ScriptedExecutor executor, CancellationToken ct)
        {
            string judge = await SampleWorld.IdAsync(host.Admin, "judges", new { name = "replay judge", subjectId = await SubjectAsync(host.Admin, ct).ConfigureAwait(false) }, ct).ConfigureAwait(false);
            string parent = (await SampleWorld.ImportAsync(host.Admin, await TestReports.JudgedAsync().ConfigureAwait(false), "parent", ct).ConfigureAwait(false)).RunId!;
            (await host.Admin.PostAsync("/api/v1/runs/" + parent + "/replay", new { }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "judgeId");
            Run replay = (await host.Admin.PostAsync("/api/v1/runs/" + parent + "/replay", new { judgeId = judge }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            CoreAssert.True(replay.Source == RunSourceEnum.Replay && replay.ParentRunId == parent && replay.JudgeId == judge, "replay");
            RunExecution seen = await ExecutionAsync(executor, replay.Id, 1, ct).ConfigureAwait(false);
            CoreAssert.True(seen.ReplayOf!.Transcripts.Count > 0 && seen.Request == null && seen.Judge!.Id == judge && seen.JudgeSubject != null, "the executor gets the conversations");
            await WaitAsync(host.Admin, replay.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
        }

        private static async Task RecordsAsync(ServerHost host, CancellationToken ct)
        {
            Run run = await StartAsync(host.Admin, "records", ct).ConfigureAwait(false);
            await WaitAsync(host.Admin, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            Run changed = (await host.Admin.SendAsync("PATCH", "/api/v1/runs/" + run.Id, new { name = "new name", labels = new Dictionary<string, string> { { "a", "1" } } }, ct).ConfigureAwait(false)).Expect(200).As<Run>();
            CoreAssert.True(changed.Name == "new name" && changed.Labels["a"] == "1" && changed.OverallScore != null, "changed run");
            CoreAssert.Equal(run.Id, (await host.Admin.GetAsync("/api/v1/runs?labelName=a", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Run>>().Objects.Single().Id, "filter by the new label");
            (await host.Admin.SendAsync("PATCH", "/api/v1/runs/" + run.Id, new { name = "" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "name");
            CoreAssert.True((await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/pin", null, ct).ConfigureAwait(false)).Expect(200).As<Run>().Pinned, "pinned");
            (await host.Admin.DeleteAsync("/api/v1/runs/" + run.Id, ct).ConfigureAwait(false)).Fails(409, "pinned");
            CoreAssert.True(!(await host.Admin.DeleteAsync("/api/v1/runs/" + run.Id + "/pin", ct).ConfigureAwait(false)).Expect(200).As<Run>().Pinned, "unpinned");
            (await host.Admin.DeleteAsync("/api/v1/runs/" + run.Id, ct).ConfigureAwait(false)).Expect(204);
            foreach (string path in new string[] { "", "/cases", "/report", "/usage" }) (await host.Admin.GetAsync("/api/v1/runs/" + run.Id + path, ct).ConfigureAwait(false)).Fails(404, "notFound");
        }

        private static async Task DeletedAsync(ServerHost host, CancellationToken ct)
        {
            IDatabase db = host.Server.Services.Database;
            Run run = await db.Runs.CreateAsync(new Run { TenantId = host.Admin.TenantId, Name = "orphan", State = RunStateEnum.Queued, RequestDocument = JsonDocument.Parse("{\"subjectId\":\"sub_gone\"}").RootElement.Clone() }, ct).ConfigureAwait(false);
            using EventClient client = await EventClient.ConnectAsync(host, host.Admin.Headers, ct).ConfigureAwait(false);
            await client.NextAsync("welcome", ct).ConfigureAwait(false);
            host.Server.Services.Scheduler.Wake();
            JsonElement change = await client.NextAsync("run.stateChanged", ct).ConfigureAwait(false);
            CoreAssert.True(change.GetRawText().Contains("\"errorCode\":\"subjectInvalid\"", StringComparison.Ordinal), "the event that a run failed names the reason: " + change.GetRawText());
            CoreAssert.Equal("subjectInvalid", (await WaitAsync(host.Admin, run.Id, RunStateEnum.Failed, ct).ConfigureAwait(false)).ErrorCode, "reason");
        }

        private static async Task RunnerAsync(ServerHost host, CancellationToken ct)
        {
            string subject = await SubjectAsync(host.Admin, ct, true).ConfigureAwait(false);
            CoreAssert.Equal("noRunner", (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection = new string[] { "ambiguity" } }, ct).ConfigureAwait(false)).Fails(409, "noExecutor").Parameters["reason"], "no runner");
            string pack = await SampleWorld.IdAsync(host.Admin, "packs", new { name = "run pack", files = new object[] { new { path = "waffle-pack.json", content = SampleWorld.PackDocument }, new { path = "t1/task.md", content = "do" } } }, ct).ConfigureAwait(false);
            string plain = await SubjectAsync(host.Admin, ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = plain, packIds = new string[] { pack } }, ct).ConfigureAwait(false)).Fails(409, "noExecutor");
            RunPlanResponse plan = (await host.Admin.PostAsync("/api/v1/runs/plan", new { subjectId = plain, packIds = new string[] { pack }, selection = new string[] { "ambiguity" } }, ct).ConfigureAwait(false)).Expect(200).As<RunPlanResponse>();
            CoreAssert.True(plan.Executors.Single().Reason == "runnerRequired" && !plan.Executors.Single().Eligible, "the plan says why");
        }

        private static async Task OffAsync(ServerHost host, CancellationToken ct)
        {
            CoreAssert.True((await host.Viewer.GetAsync("/api/v1/server/info", ct).ConfigureAwait(false)).Expect(200).As<ServerInfo>().ServerExecutorAvailable, "available");
            (await host.System.PutAsync("/api/v1/settings", new { values = new Dictionary<string, object> { { "runs.serverExecutor", "false" } } }, ct).ConfigureAwait(false)).Expect(200);
            string subject = await SubjectAsync(host.Admin, ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection = new string[] { "ambiguity" } }, ct).ConfigureAwait(false)).Fails(409, "noExecutor");
            CoreAssert.True(!(await host.Viewer.GetAsync("/api/v1/server/info", ct).ConfigureAwait(false)).Expect(200).As<ServerInfo>().ServerExecutorAvailable, "turned off");
        }
    }
}
