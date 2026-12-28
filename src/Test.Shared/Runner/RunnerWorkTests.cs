namespace Test.Shared.Runner
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Packs;
    using Test.Shared.Stub;
    using Test.Shared.Subjects;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Packs;
    using Waffle.Reporting;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Policy;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;
    using Waffle.Subjects;
    using Waffle.Telemetry;

    /// <summary>
    /// Run profiles, continued runs and task packs on the runner, with the real executor.
    /// </summary>
    public static class RunnerWorkTests
    {
        private const string _Suite = "RunnerWork";
        private const string _Profile = """
            {"schemaVersion":"1.0","name":"p","defaults":{"trials":2,"variants":1,"maxRetries":0,"concurrency":3,"telemetryLevel":"full"},
             "steps":{"behavior":{"concurrency":60,"captureContent":true,
               "dimensions":{"output":{"trials":3,"concurrency":50}},"subDimensions":{"reasoning.arithmetic":{"trials":1}}},
               "packs":{"concurrency":40,"tasks":{"small/a":{"concurrency":30}}}}}
            """;

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Runner profiles, resume and packs", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Explicit", "Only settings that the offer carries are explicit", ExplicitAsync),
                new TestCaseDescriptor(_Suite, "Lowered", "The owner's limits win over the profile and the offer at every scope", LoweredAsync),
                new TestCaseDescriptor(_Suite, "BadProfiles", "Profiles that are invalid, name a judge or smuggle an argument are refused at the offer", BadProfilesAsync),
                new TestCaseDescriptor(_Suite, "Profile", "A profile applies at every scope and gives the scores and hash of a direct run", ProfileAsync),
                new TestCaseDescriptor(_Suite, "ProfileSeed", "The seed of a profile is used unless the offer has one", ProfileSeedAsync),
                new TestCaseDescriptor(_Suite, "Limits", "Requests in flight stay within the owner's limits, whatever profile and offer ask", LimitsAsync),
                new TestCaseDescriptor(_Suite, "OnePlace", "A request takes one place, so a limit of one does not block a judged run", OnePlaceAsync),
                new TestCaseDescriptor(_Suite, "Resume", "A run continues after a crash without repeating trials or records", ResumeAsync),
                new TestCaseDescriptor(_Suite, "DamagedJournal", "A damaged journal starts the run over and says so", DamagedJournalAsync),
                new TestCaseDescriptor(_Suite, "PackCommand", "A command works on an approved pack in its workspace", ct => PackAsync(false, ct), null, PackBuilder.NeedsShell),
                new TestCaseDescriptor(_Suite, "PackHarness", "A harness works on an approved pack in its workspace", ct => PackAsync(true, ct), null, PackBuilder.NeedsShell),
                new TestCaseDescriptor(_Suite, "PackRefused", "Packs that are not approved, changed, named twice or offered to an endpoint do not run", PackRefusedAsync, null, PackBuilder.NeedsShell),
                new TestCaseDescriptor(_Suite, "PackResume", "Pack trials are not repeated after a crash, and folders left behind are removed", PackResumeAsync, null, PackBuilder.NeedsShell),
                new TestCaseDescriptor(_Suite, "PackJournalDamaged", "A damaged pack journal repeats the packs and not the evaluation", PackJournalDamagedAsync, null, PackBuilder.NeedsShell),
                new TestCaseDescriptor(_Suite, "PackValidate", "A validation runs the commands of an approved pack and reports problems", PackValidateAsync, null, PackBuilder.NeedsShell),
                new TestCaseDescriptor(_Suite, "PackPause", "A paused run starts no pack trial", PackPauseAsync, null, PackBuilder.NeedsShell)
            });
        }

        private static JsonElement Json(string text)
        {
            using (JsonDocument doc = JsonDocument.Parse(text)) return doc.RootElement.Clone();
        }

        private static StubReply Answer(StubRequest r)
        {
            string hash = Waffle.Hashing.Fnv1a.Hex64(r.LastUserText);
            string[] replies = new string[] { "yes", "no", "4", "{\"answer\": 1}", "I do not know.", r.LastUserText };
            return StubReply.Text(replies[Convert.ToInt32(hash.Substring(8, 2), 16) % replies.Length]);
        }

        private static StubReply Slow(StubRequest r)
        {
            StubReply ret = Answer(r);
            ret.DelayMs = 40;
            return ret;
        }

        private static RunnerRunOffer Offer(string runId, StubModelServer model)
        {
            RunnerRunOffer o = RunnerFixture.Offer(runId);
            o.Subject.Endpoint = model.OpenAiEndpoint.AbsoluteUri;
            o.Subject.Model = "stub-model-a";
            o.Settings = new RunnerRunSettings { Dimensions = new List<string> { "output", "reasoning" }, Seed = 11 };
            return o;
        }

        private static string Scores(EvaluationReport report)
        {
            return report.ConfigurationHash + " " + report.Overall.Score + "\n" + String.Join("\n", report.Cases.OrderBy(c => c.CaseId, StringComparer.Ordinal).Select(c => c.CaseId + " " + c.Score + " " + String.Join(",", c.Trials.Select(t => t.Status + ":" + t.Score))));
        }

        private static EvaluationReport Report(RunnerFixture f, string runId)
        {
            return JsonReportWriter.Deserialize(f.Server.Records(runId).Last(r => r.Kind == "report").Data!.Value.GetRawText());
        }

        private static PackEvaluation Packs(RunnerFixture f, string runId)
        {
            return JsonSerializer.Deserialize(f.Server.Records(runId).Last(r => r.Kind == "packs").Data!.Value.GetRawText(), PackJsonContext.Default.PackEvaluation)!;
        }

        private static List<string> TrialKeys(RunnerFixture f, string runId)
        {
            return f.Server.Records(runId).Where(r => r.Kind == "trial").Select(r => r.Data!.Value.GetProperty("caseId").GetString() + "#" + r.Data!.Value.GetProperty("trial").GetInt32()).ToList();
        }

        private static int Given(RunSettings settings)
        {
            return typeof(RunSettings).GetProperties().Count(p => p.GetValue(settings) != null);
        }

        private static Task ExplicitAsync(CancellationToken ct)
        {
            RunnerRunOffer offer = RunnerFixture.Offer("r");
            offer.Settings = new RunnerRunSettings();
            offer.Profile = Json(_Profile);
            EvaluationRequest none = RunnerRequestMapper.ToRequest(offer);
            foreach (RunStepEnum step in Enum.GetValues<RunStepEnum>()) CoreAssert.Equal(0, Given(none.ExplicitSettings(step)), "explicit values of " + step);
            CoreAssert.True(!none.DimensionsGiven, "no selection is given");
            CoreAssert.Equal("r p", none.RunId + " " + none.Profile!.Name, "run id and profile");

            // Every setting, even with the value of the default, is explicit once it is given.
            offer.Settings = new RunnerRunSettings
            {
                Variants = 1, Trials = 1, Seed = 1, MinCases = 60, MinCasesPerSubDimension = 0, MaxVariantsPerTemplate = 500, Temperature = 0, TopP = 1, MaxTokens = 10, ReasoningEffort = "low", SamplingSeed = 3,
                ToolMode = ToolModeEnum.Auto, MaxContextTokens = 200000, Concurrency = 4, RequestsPerMinute = 100, MaxRetries = 4, RetryBaseDelayMs = 1000, MaxToolIterations = 10, MaxErrorRate = 0.1, StopAfterIdenticalErrors = 5,
                MaxTokensTotal = 1000, MaxRequests = 10, AttemptTimeoutSeconds = 1, FirstOutputTimeoutSeconds = 2, IdleTimeoutSeconds = 3, TrialTimeoutSeconds = 4, StepTimeoutSeconds = 5, RunTimeoutSeconds = 6, PauseBetweenTrialsMs = 0,
                OnTrialTimeout = "fail", Votes = 3, VotePolicy = "unanimous", Streaming = StreamingModeEnum.Off
            };
            EvaluationRequest all = RunnerRequestMapper.ToRequest(offer);
            RunSettings s = all.ExplicitSettings(RunStepEnum.Behavior);
            CoreAssert.Equal("1 1 1 60 0 500 0 1 10 low 3 auto 200000 4 100 4 1000 10 0.1 5 1000 10 1 2 3 4 5 6 0 fail off", String.Join(" ", new object?[] { s.Variants, s.Trials, s.Seed, s.MinCases, s.MinCasesPerSubDimension, s.MaxVariantsPerTemplate, s.Temperature, s.TopP, s.MaxTokens, s.ReasoningEffort, s.SamplingSeed, s.ToolMode, s.MaxContextTokens, s.Concurrency, s.RequestsPerMinute, s.MaxRetries, s.RetryBaseDelayMs, s.MaxToolIterations, s.MaxErrorRate, s.StopAfterIdenticalErrors, s.Limits?.MaxTokens, s.Limits?.MaxRequests, s.AttemptTimeoutSeconds, s.FirstOutputTimeoutSeconds, s.IdleTimeoutSeconds, s.TrialTimeoutSeconds, s.StepTimeoutSeconds, s.RunTimeoutSeconds, s.PauseBetweenTrialsMs, s.OnTrialTimeout, s.Streaming }.Select(v => Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture))), "given values");
            CoreAssert.Equal("3 unanimous", all.ExplicitSettings(RunStepEnum.Judging).Votes + " " + all.ExplicitSettings(RunStepEnum.Judging).VotePolicy, "judging");
            return Task.CompletedTask;
        }

        private static Task LoweredAsync(CancellationToken ct)
        {
            RunnerPolicyChecker checker = new RunnerPolicyChecker(new RunnerPolicy { MaxConcurrency = 2, MaxTelemetryLevel = RunnerTelemetryLevelEnum.Standard }, new RunnerEnvironment(Path.GetTempPath(), n => null));
            foreach (int? asked in new int?[] { null, 1, 64 })
            {
                RunnerRunOffer offer = RunnerFixture.Offer("r");
                offer.Settings.Concurrency = asked;
                offer.TelemetryLevel = RunnerTelemetryLevelEnum.Full;
                offer.Profile = Json("""
                    {"schemaVersion":"1.0","name":"all","defaults":{"concurrency":64,"telemetryLevel":"full","captureContent":true},
                     "steps":{"behavior":{"concurrency":63,"telemetryLevel":"full","captureContent":true,"dimensions":{"output":{"concurrency":62,"captureContent":true}},"subDimensions":{"output.format":{"concurrency":61}},"templates":{"t":{"concurrency":60}}},
                       "performance":{"concurrencyLevels":[1,8,64]},
                       "packs":{"concurrency":59,"packs":{"small":{"concurrency":58}},"tasks":{"small/a":{"concurrency":57}}}}}
                    """);
                RunnerRunLimits limits = checker.Limits(offer);
                CoreAssert.Equal((asked == 1 ? 1 : 2) + " Standard", limits.Concurrency + " " + limits.TelemetryLevel, "limits when the offer asks for " + asked);
                RunProfile profile = RunnerRequestMapper.ToRequest(offer).Profile!;
                RunnerProfileReader.Lower(profile, limits, false);
                List<RunSettings> scopes = new List<RunSettings> { profile.Defaults };
                foreach (StepProfile step in profile.Steps.Values)
                {
                    scopes.Add(step.Settings);
                    scopes.AddRange(step.Scopes.Values.SelectMany(n => n.Values));
                }
                CoreAssert.Equal(9, scopes.Count, "scopes in the profile");
                CoreAssert.True(scopes.All(s => (s.Concurrency ?? 1) <= limits.Concurrency && (s.TelemetryLevel ?? "standard") == "standard" && s.CaptureContent != true && (s.ConcurrencyLevels ?? new List<int>()).All(c => c <= limits.Concurrency)), "a scope is above the limits");
                CoreAssert.Equal(8, scopes.Count(s => s.Concurrency == limits.Concurrency), "scopes that asked for too much");
            }
            return Task.CompletedTask;
        }

        private static async Task BadProfilesAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                await f.StartAsync().ConfigureAwait(false);
                Dictionary<string, string> bad = new Dictionary<string, string>
                {
                    { "[]", "not a JSON object" },
                    { "{\"schemaVersion\":\"1.0\",\"name\":\"x\",\"defaults\":{\"trials\":0}}", "trials" },
                    { "{\"schemaVersion\":\"1.0\",\"name\":\"x\",\"steps\":{\"behavior\":{\"reasoningEffort\":\"--dangerous\"}}}", "reasoningEffort" },
                    { "{\"schemaVersion\":\"1.0\",\"name\":\"x\",\"steps\":{\"judging\":{\"judge\":\"other\"}}}", "judge" }
                };
                int n = 0;
                foreach (KeyValuePair<string, string> b in bad)
                {
                    RunnerRunOffer offer = RunnerFixture.Offer("r" + n++);
                    offer.Profile = Json(b.Key);
                    await f.SendAsync(offer).ConfigureAwait(false);
                    RunnerRunRefused refused = await f.ReceivedAsync<RunnerRunRefused>(r => r.RunId == offer.RunId).ConfigureAwait(false);
                    CoreAssert.True(refused.Code == RunnerErrorCodes.InvalidConfiguration && refused.Reason!.Contains(b.Value, StringComparison.OrdinalIgnoreCase), b.Key + " gave " + refused.Code + " " + refused.Reason);
                }
                foreach (string effort in new string[] { "-c", "a b", "x=y", "a\"b" }) CoreAssert.Throws<ArgumentException>(() => new RunnerRunSettings { ReasoningEffort = effort }, effort);
            }
        }

        private static async Task ProfileAsync(CancellationToken ct)
        {
            using (StubModelServer model = new StubModelServer(Answer))
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer offer = Offer("r1", model);
                offer.Profile = Json(_Profile);
                await f.SendAsync(offer).ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                EvaluationReport remote = Report(f, "r1");
                CoreAssert.Equal("Completed r1", end.Outcome + " " + remote.RunId, "end: " + end.Reason);
                CoreAssert.True(remote.Cases.Where(c => c.Dimension == "output" && c.Trials.Count > 0).All(c => c.Trials.Count == 3), "the dimension wins over the defaults");
                CoreAssert.True(remote.Cases.Where(c => c.SubDimension == "reasoning.arithmetic" && c.Trials.Count > 0).All(c => c.Trials.Count == 1), "the sub-dimension");
                CoreAssert.True(remote.Cases.Any(c => c.Dimension == "reasoning" && c.SubDimension != "reasoning.arithmetic" && c.Trials.Count == 2), "the defaults");

                // As the server builds it: the profile as it is, and only the settings that were given.
                EvaluationRequest local = new EvaluationRequest { Dimensions = offer.Settings.Dimensions, Seed = 11, Profile = RunProfileJson.Parse(_Profile) };
                using (ISubject subject = SubjectFactory.Create(new SubjectSpec { Endpoint = offer.Subject.Endpoint, Model = "stub-model-a", Auth = "none" }, n => null, null).Subject!)
                {
                    local.Subject = subject;
                    CoreAssert.Equal(Scores(await new WaffleEvaluator().RunAsync(local, null, ct).ConfigureAwait(false)), Scores(remote), "hash and scores");
                }

                offer = Offer("r2", model);
                offer.Profile = Json(_Profile);
                offer.Settings.Trials = 1;
                await f.SendAsync(offer).ConfigureAwait(false);
                await f.EndAsync("r2").ConfigureAwait(false);
                EvaluationReport less = Report(f, "r2");
                CoreAssert.True(less.Cases.Any(c => c.Dimension == "reasoning" && c.Trials.Count == 1) && !less.Cases.Any(c => c.Dimension == "reasoning" && c.Trials.Count > 1), "a given setting wins over the defaults");
                CoreAssert.True(less.Cases.Where(c => c.Dimension == "output" && c.Trials.Count > 0).All(c => c.Trials.Count == 3), "and not over a narrower scope");
                f.NoViolations();
            }
        }

        private static async Task ProfileSeedAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                await f.StartAsync().ConfigureAwait(false);
                f.Executor!.Features.Add(RunnerCapabilities.Profiles);
                foreach (int? given in new int?[] { null, 5 })
                {
                    RunnerRunOffer offer = RunnerFixture.Offer("r" + given);
                    offer.Settings.Seed = given;
                    offer.Profile = Json("{\"schemaVersion\":\"1.0\",\"name\":\"x\",\"defaults\":{\"seed\":42}}");
                    f.Executor.Work = (c, t) => Task.FromResult(new RunnerRunResult());
                    await f.SendAsync(offer).ConfigureAwait(false);
                    CoreAssert.Equal(given ?? 42, (await f.ReceivedAsync<RunnerRunAccepted>(a => a.RunId == offer.RunId).ConfigureAwait(false)).Seed, "seed");
                    await f.EndAsync(offer.RunId).ConfigureAwait(false);
                }
            }
        }

        private static async Task LimitsAsync(CancellationToken ct)
        {
            int running = 0;
            int most = 0;
            object held = new object();
            using (StubModelServer model = new StubModelServer(r =>
            {
                lock (held) most = Math.Max(most, ++running);
                Thread.Sleep(15);
                lock (held) running--;
                return Answer(r);
            }))
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                f.Policy(p => p.MaxConcurrency = 2);
                await f.StartAsync().ConfigureAwait(false);
                foreach (int? asked in new int?[] { null, 64 })
                {
                    RunnerRunOffer offer = Offer("r" + asked, model);
                    offer.Profile = Json(_Profile);
                    offer.Settings.Concurrency = asked;
                    offer.TelemetryLevel = RunnerTelemetryLevelEnum.Full;
                    most = 0;
                    await f.SendAsync(offer).ConfigureAwait(false);
                    CoreAssert.Equal(2, (await f.ReceivedAsync<RunnerRunAccepted>(a => a.RunId == offer.RunId).ConfigureAwait(false)).Limits.Concurrency, "the server is told");
                    RunnerRunCompleted end = await f.EndAsync(offer.RunId).ConfigureAwait(false);
                    CoreAssert.Equal("Completed 2", end.Outcome + " " + most, "most requests at a time");
                }
                // A long run ends at the owner's limit even though the profile allows days.
                await f.StopAsync().ConfigureAwait(false);
                f.Timings.MinuteLength = TimeSpan.FromMilliseconds(300);
                f.Policy(p => p.MaxRunMinutes = 1);
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer longer = Offer("long", model);
                longer.Profile = Json("{\"schemaVersion\":\"1.0\",\"name\":\"x\",\"defaults\":{\"trials\":50,\"runTimeoutSeconds\":604800}}");
                await f.SendAsync(longer).ConfigureAwait(false);
                CoreAssert.Equal("Incomplete timeLimit", (await f.EndAsync("long").ConfigureAwait(false)) is RunnerRunCompleted e ? e.Outcome + " " + e.Code : "", "run minutes");
            }
        }

        private static async Task OnePlaceAsync(CancellationToken ct)
        {
            using (StubModelServer model = new StubModelServer(r => StubReply.Text("{\"pass\": true, \"evidence\": \"ok\"}")))
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                f.Policy(p => p.MaxRequests = 1);
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer offer = Offer("r1", model);
                offer.Settings = new RunnerRunSettings { Dimensions = new List<string> { "writing.clarity" }, Variants = 1, Trials = 1, Seed = 1, MaxRetries = 0 };
                offer.Judge = new RunnerJudge { Subject = Offer("j", model).Subject };
                offer.Judge.Subject.Model = "stub-model-b";
                await f.SendAsync(offer).ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.Equal(RunnerRunOutcomeEnum.Completed, end.Outcome, "end: " + end.Reason);
                CoreAssert.True(model.Requests.Any(r => r.Model == "stub-model-b") && model.Requests.Any(r => r.Model == "stub-model-a"), "subject and judge were asked");
            }
        }

        private static async Task ResumeAsync(CancellationToken ct)
        {
            using (StubModelServer model = new StubModelServer(Slow))
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer offer = Offer("whole", model);
                offer.Settings.Variants = 1;
                offer.Settings.Concurrency = 2;
                await f.SendAsync(offer).ConfigureAwait(false);
                await f.EndAsync("whole").ConfigureAwait(false);
                int whole = model.Requests.Count(q => q.Provider == "openai");
                List<TelemetryRecord> telemetry = Telemetry(f, "whole");
                Ended(telemetry);
                CoreAssert.Equal("whole " + whole + " " + Report(f, "whole").Cases.Sum(c => c.Trials.Count), telemetry.OfType<RunTelemetry>().Last().Id + " " + telemetry.OfType<AttemptTelemetry>().Count() + " " + telemetry.OfType<TrialTelemetry>().Count(t => t.Status != TelemetryStatusEnum.Running), "run, attempts and trials in the telemetry");

                offer.RunId = "r1";
                await f.SendAsync(offer).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => TrialKeys(f, "r1").Count > 5, "some trials").ConfigureAwait(false);
                await f.CrashAsync().ConfigureAwait(false);
                CoreAssert.True(f.Server.End("r1") == null, "interrupted");
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.Equal("Completed 2 True True", end.Outcome + " " + end.Attempt + " " + end.TelemetryComplete + " " + end.HasReport, "end: " + end.Reason + "; log: " + String.Join(" | ", f.Log.Lines) + "; kinds " + String.Join(",", f.Server.Records("r1").Select(r => r.Attempt + r.Kind)));
                CoreAssert.Equal(Scores(Report(f, "whole")), Scores(Report(f, "r1")), "hash and scores");
                List<string> trials = TrialKeys(f, "r1");
                CoreAssert.Equal(Report(f, "r1").Cases.Sum(c => c.Trials.Count) + " " + trials.Count, trials.Distinct().Count() + " " + trials.Count, "one record for each trial");
                // The copied folder is a little older than the end of the first process, which has two trials more at most.
                int extra = model.Requests.Count(q => q.Provider == "openai") - 2 * whole;
                CoreAssert.True(extra >= 0 && extra <= 8, "requests made twice: " + extra + " of " + whole);
                CoreAssert.True(f.Server.Messages.OfType<RunnerRunStateMessage>().Single(s => s.RunId == "r1" && s.Attempt == 2 && s.State == RunnerRunStateEnum.Running).Continues, "the server is told that it continues");
                f.NoViolations();
            }
        }

        private static async Task DamagedJournalAsync(CancellationToken ct)
        {
            using (StubModelServer model = new StubModelServer(Slow))
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer offer = Offer("r1", model);
                offer.Settings.Variants = 1;
                await f.SendAsync(offer).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => TrialKeys(f, "r1").Count > 5, "some trials").ConfigureAwait(false);
                await f.CrashAsync().ConfigureAwait(false);
                string journal = Directory.EnumerateFiles(f.Folder, "journal-1.jsonl", SearchOption.AllDirectories).Single();
                string[] lines = File.ReadAllLines(journal);
                lines[2] = lines[2].Substring(0, lines[2].Length / 2);
                File.WriteAllText(journal, String.Join("\n", lines) + "\n");
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.Equal("Completed 2", end.Outcome + " " + end.Attempt, "end: " + end.Reason);
                RunnerRunStateMessage told = f.Server.Messages.OfType<RunnerRunStateMessage>().Last(s => s.State == RunnerRunStateEnum.Running);
                CoreAssert.True(!told.Continues && (told.Message ?? "").Contains("starts over", StringComparison.Ordinal), "the server is told: " + told.Message);
                CoreAssert.True(f.Log.Lines.Exists(l => l.Contains("starts over", StringComparison.Ordinal)), "the log says so");
                List<string> after = f.Server.Records("r1").Where(r => r.Kind == "trial" && r.Attempt == 2).Select(r => r.Data!.Value.GetProperty("caseId").GetString() + "#" + r.Data!.Value.GetProperty("trial").GetInt32()).ToList();
                CoreAssert.Equal(Report(f, "r1").Cases.Sum(c => c.Trials.Count) + " " + after.Count, after.Count + " " + after.Distinct().Count(), "every record was sent again, once");
                CoreAssert.True(Report(f, "r1").Complete, "the report is whole");
            }
        }

        private static PackBuilder Tasks(params string[] ids)
        {
            PackBuilder b = new PackBuilder();
            foreach (string id in ids) b.Task(id, "{'type':'command','commands':[" + PackBuilder.Sh("grep -q done value.txt") + "]}");
            return b;
        }

        private static RunnerPackRef Approve(RunnerFixture f, PackBuilder pack)
        {
            string folder = Path.Combine(RunnerFixture.TempFolder(), "pack");
            string hash = pack.Save(folder);
            f.Policy(p => p.Packs = new List<RunnerPackRule>(p.Packs) { new RunnerPackRule { Name = "pack", Path = folder, Sha256 = hash } });
            return new RunnerPackRef { Name = "pack", Sha256 = hash };
        }

        private static RunnerRunOffer PackOffer(RunnerFixture f, string runId, string script, params RunnerPackRef[] packs)
        {
            f.Policy(p => p.Commands = new List<RunnerCommandRule> { new RunnerCommandRule { Name = "worker", Executable = "sh", Arguments = new List<string> { "-c", script } } });
            RunnerRunOffer offer = RunnerFixture.Offer(runId);
            offer.Subject = new RunnerSubject { Access = RunnerAccessEnum.Command, Command = "worker" };
            offer.Packs = packs.ToList();
            offer.CaptureContent = false;
            offer.Settings = new RunnerRunSettings { Seed = 1, Trials = 1, MaxRetries = 0 };
            offer.Profile = Json("{\"schemaVersion\":\"1.0\",\"name\":\"only packs\",\"steps\":{\"behavior\":{\"enabled\":false}}}");
            return offer;
        }

        private static List<TelemetryRecord> Telemetry(RunnerFixture f, string runId)
        {
            return f.Server.Records(runId).Where(r => r.Kind == RunnerTelemetrySink.RecordKind).Select(r => TelemetryJson.Deserialize(System.Text.Encoding.UTF8.GetBytes(r.Data!.Value.GetRawText()))!).ToList();
        }

        /// <summary>
        /// Whatever was opened is ended by a second record with the same id.
        /// </summary>
        private static void Ended(List<TelemetryRecord> records)
        {
            HashSet<string> ended = records.Where(r => r.Status != TelemetryStatusEnum.Running).Select(r => r.Id).ToHashSet();
            List<TelemetryRecord> open = records.Where(r => r.Status == TelemetryStatusEnum.Running && !ended.Contains(r.Id)).ToList();
            CoreAssert.True(records.Count > 0 && open.Count == 0, "of " + records.Count + " records these never ended: " + String.Join(",", open.Select(r => r.Kind + " " + r.Id)));
            CoreAssert.Equal(ended.Count, records.Count(r => r.Status != TelemetryStatusEnum.Running), "an ended record came twice");
        }

        private static async Task PackAsync(bool harness, CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                PackBuilder pack = Tasks("a", "b");
                if (harness)
                {
                    // The fake harness writes the prompt to a file in its folder.
                    pack = new PackBuilder().Task("a", "{'type':'command','commands':[" + PackBuilder.Sh("grep -q Do.a fake-output.txt") + "]}").Task("b", "{'type':'command','commands':[" + PackBuilder.Sh("exit 1") + "]}");
                }
                RunnerPackRef reference = Approve(f, pack);
                RunnerRunOffer offer = PackOffer(f, "r1", "read x; case \"$x\" in *a.*) echo done SECRET-WORK > value.txt;; esac; echo SECRET-WORK", reference);
                if (harness)
                {
                    f.Policy(p => p.Harnesses = new List<RunnerHarnessRule> { new RunnerHarnessRule { Name = "fake", ExecutablePath = FakeHarnessPaths.Dll(), Arguments = new List<string> { "--behavior", "write-file" } } });
                    offer.Subject = new RunnerSubject { Access = RunnerAccessEnum.Harness, Harness = "fake", Model = "m" };
                }
                offer.Settings.Trials = 2;
                await f.StartAsync().ConfigureAwait(false);
                CoreAssert.True(f.Server.Messages.OfType<RunnerHandshake>().Last().Capabilities.Contains("packs"), "the capability is announced");
                await f.SendAsync(offer).ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.Equal("Completed False True", end.Outcome + " " + end.HasReport + " " + end.HasPacks, "end: " + end.Reason);
                PackEvaluation packs = Packs(f, "r1");
                CoreAssert.Equal("sha256:" + reference.Sha256, packs.Packs.Single().ContentHash, "hash");
                CoreAssert.Equal("a:Passed,Passed b:Failed,Failed", String.Join(" ", packs.Packs.Single().Tasks.Select(t => t.Task + ":" + String.Join(",", t.Trials.Select(r => r.Outcome)))), "outcomes: " + packs.Packs.Single().Tasks[0].Trials[0].Reason);
                CoreAssert.Equal(4, f.Server.Records("r1").Count(r => r.Kind == "packTrial"), "a record for each trial");
                List<TelemetryRecord> telemetry = Telemetry(f, "r1");
                Ended(telemetry);
                CoreAssert.Equal(4, telemetry.OfType<TrialTelemetry>().Count(t => t.Status != TelemetryStatusEnum.Running), "telemetry of the trials");
                CoreAssert.Equal("r1" + EvaluatorRunnerExecutor.PacksRunSuffix, telemetry.OfType<RunTelemetry>().Last().Id, "the packs have a run record of their own");
                CoreAssert.True(!f.Server.Raw.Exists(r => r.Contains("SECRET-WORK", StringComparison.Ordinal)), "content was sent without capture: " + f.Server.Raw.Find(r => r.Contains("SECRET-WORK", StringComparison.Ordinal)));
                f.NoViolations();
            }
        }

        private static async Task PackRefusedAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                string mark = Path.Combine(f.Folder, "ran");
                RunnerPackRef good = Approve(f, new PackBuilder().Task("a", "{'type':'command','commands':[" + PackBuilder.Sh("touch " + mark) + "]}"));
                RunnerRunOffer offer = PackOffer(f, "r1", "true", new RunnerPackRef { Name = "other", Sha256 = new string('a', 64) });
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(offer).ConfigureAwait(false);
                CoreAssert.Equal(RunnerErrorCodes.PackNotAllowed, (await f.ReceivedAsync<RunnerRunRefused>(r => r.RunId == "r1").ConfigureAwait(false)).Code, "not approved");
                offer = PackOffer(f, "r2", "true", good, good);
                await f.SendAsync(offer).ConfigureAwait(false);
                CoreAssert.Equal(RunnerErrorCodes.InvalidConfiguration, (await f.ReceivedAsync<RunnerRunRefused>(r => r.RunId == "r2").ConfigureAwait(false)).Code, "named twice");
                offer = PackOffer(f, "r3", "true", good);
                offer.Subject = RunnerFixture.Offer("x").Subject;
                await f.SendAsync(offer).ConfigureAwait(false);
                CoreAssert.Equal(RunnerErrorCodes.Unsupported, (await f.ReceivedAsync<RunnerRunRefused>(r => r.RunId == "r3").ConfigureAwait(false)).Code, "an endpoint");
                RunnerPackRule rule = new RunnerPolicyStore(f.Folder).Load().Packs.Single();
                File.WriteAllText(Path.Combine(rule.Path, "fixture", "value.txt"), "changed");
                await f.SendAsync(PackOffer(f, "r4", "true", good)).ConfigureAwait(false);
                CoreAssert.Equal(RunnerErrorCodes.PackChanged, (await f.ReceivedAsync<RunnerRunRefused>(r => r.RunId == "r4").ConfigureAwait(false)).Code, "changed");
                CoreAssert.True(!File.Exists(mark), "a command ran");
                // The executor checks again, so a change after the offer was accepted does not run either.
                RunnerRunContext late = new RunnerRunContext { Offer = PackOffer(f, "r5", "true", good), Packs = new List<RunnerPackRule> { rule }, WorkFolder = f.Folder };
                using (EvaluatorRunnerExecutor executor = new EvaluatorRunnerExecutor()) CoreAssert.Equal("Failed invalidConfiguration", (await executor.RunAsync(late, ct).ConfigureAwait(false)) is RunnerRunResult r ? r.Outcome + " " + r.Code : "", "changed after the offer");
                CoreAssert.True(!File.Exists(mark), "a command ran");
            }
        }

        private static async Task PackResumeAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                string runs = Path.Combine(RunnerFixture.TempFolder(), "runs");
                RunnerPackRef pack = Approve(f, Tasks("a", "b", "c", "d", "e", "f"));
                // Leaves a folder that cannot be listed, as a tool can.
                RunnerRunOffer offer = PackOffer(f, "r1", "read x; echo \"$x\" >> " + runs + "; mkdir locked; touch locked/x; chmod 500 locked; sleep 0.2; echo done > value.txt", pack);
                offer.Settings.Concurrency = 1;
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(offer).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Server.Records("r1").Count(r => r.Kind == "packTrial") > 1, "two trials").ConfigureAwait(false);
                await f.CrashAsync().ConfigureAwait(false);
                string left = Path.Combine(Directory.EnumerateDirectories(Path.Combine(f.Folder, "runs")).Single(), "work", "workspaces", "waffle-ws-left");
                Directory.CreateDirectory(Path.Combine(left, "locked"));
                File.WriteAllText(Path.Combine(left, "locked", "x"), "");
                if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(Path.Combine(left, "locked"), UnixFileMode.UserRead | UnixFileMode.UserExecute);
                await f.StartAsync().ConfigureAwait(false);
                CoreAssert.True(!Directory.Exists(left), "the folder that was left behind is gone");
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.Equal("Completed 2", end.Outcome + " " + end.Attempt, "end: " + end.Reason);
                PackEvaluation all = Packs(f, "r1");
                CoreAssert.True(!f.Server.Messages.OfType<RunnerRunStateMessage>().Any(m => m.Message != null), "nothing started over");
                CoreAssert.True(all.Complete && all.Packs.Single().Passed == 6, "every task passed: " + all.Packs.Single().Passed);
                List<string> records = f.Server.Records("r1").Where(r => r.Kind == "packTrial").Select(r => r.Data!.Value.GetProperty("task").GetString()!).OrderBy(t => t, StringComparer.Ordinal).ToList();
                CoreAssert.Equal("a,b,c,d,e,f", String.Join(",", records), "each record once");
                int worked = File.ReadAllLines(runs).Length;
                CoreAssert.True(worked >= 6 && worked <= 8, "episodes: " + worked);
                f.NoViolations();
            }
        }

        private static async Task PackJournalDamagedAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                string runs = Path.Combine(RunnerFixture.TempFolder(), "runs");
                RunnerPackRef pack = Approve(f, Tasks("a", "b", "c", "d"));
                RunnerRunOffer offer = PackOffer(f, "r1", "read x; case \"$x\" in Do*) echo \"$x\" >> " + runs + "; sleep 0.2; echo done > value.txt;; *) echo e >> " + runs + ".behavior; echo yes;; esac", pack);
                offer.Profile = null;
                offer.Settings = new RunnerRunSettings { Dimensions = new List<string> { "reasoning" }, Variants = 1, Trials = 1, Seed = 1, MaxRetries = 0, Concurrency = 1 };
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(offer).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Server.Records("r1").Count(r => r.Kind == "packTrial") > 1, "two trials").ConfigureAwait(false);
                await f.CrashAsync().ConfigureAwait(false);
                int evaluated = File.ReadAllLines(runs + ".behavior").Length;
                string journal = Directory.EnumerateFiles(f.Folder, "packs-1.jsonl", SearchOption.AllDirectories).Single();
                File.WriteAllText(journal, File.ReadAllText(journal).Replace("\"Passed\"", "\"Failed\"", StringComparison.OrdinalIgnoreCase));
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.Equal("Completed True True", end.Outcome + " " + end.HasReport + " " + end.HasPacks, "end: " + end.Reason);
                CoreAssert.Equal(evaluated, File.ReadAllLines(runs + ".behavior").Length, "the evaluation is not repeated");
                CoreAssert.Equal(4, Packs(f, "r1").Packs.Single().Passed, "a damaged result is not believed");
                RunnerRunStateMessage told = f.Server.Messages.OfType<RunnerRunStateMessage>().Last(s => s.State == RunnerRunStateEnum.Running);
                CoreAssert.True(told.Continues && (told.Message ?? "").Contains("task packs start over", StringComparison.Ordinal), "the server is told: " + told.Message);
                CoreAssert.Equal(TrialKeys(f, "r1").Count, TrialKeys(f, "r1").Distinct().Count(), "trial records are not repeated");
            }
        }

        private static async Task PackValidateAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                // Passes before any work is done, which is a problem of the pack.
                RunnerPackRef easy = Approve(f, new PackBuilder().Task("a", "{'type':'command','commands':[" + PackBuilder.Sh("true") + "]}"));
                RunnerPackRef good = Approve(f, new PackBuilder { Id = "good" }.Add("right/value.txt", "done\n").Task("a", "{'type':'command','commands':[" + PackBuilder.Sh("grep -q done value.txt") + "]}", ",'reference':{'overlay':'right'}"));
                RunnerPackRef slow = Approve(f, new PackBuilder { Id = "slow" }.Task("a", "{'type':'command','commands':[" + PackBuilder.Sh("sleep 60") + "]}"));
                f.Timings.PackValidateTimeout = TimeSpan.FromSeconds(3);
                f.Timings.TestTimeout = TimeSpan.FromMilliseconds(1);
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(new RunnerPackValidateRequest { CorrelationId = "good", Pack = good }).ConfigureAwait(false);
                RunnerPackValidateResult ok = await f.ReceivedAsync<RunnerPackValidateResult>(r => r.CorrelationId == "good").ConfigureAwait(false);
                CoreAssert.Equal("True 1 0", ok.Success + " " + ok.Tasks + " " + ok.Problems.Count, "a good pack: " + ok.Code + " " + ok.Reason + " " + String.Join(";", ok.Problems));
                await f.SendAsync(new RunnerPackValidateRequest { CorrelationId = "easy", Pack = easy }).ConfigureAwait(false);
                RunnerPackValidateResult bad = await f.ReceivedAsync<RunnerPackValidateResult>(r => r.CorrelationId == "easy").ConfigureAwait(false);
                CoreAssert.True(!bad.Success && bad.Problems.Count > 0, "a pack that is solved from the start");
                await f.SendAsync(new RunnerPackValidateRequest { CorrelationId = "slow", Pack = slow }).ConfigureAwait(false);
                await f.SendAsync(new RunnerPackValidateRequest { CorrelationId = "second", Pack = good }).ConfigureAwait(false);
                CoreAssert.Equal(RunnerErrorCodes.Busy, (await f.ReceivedAsync<RunnerPackValidateResult>(r => r.CorrelationId == "second").ConfigureAwait(false)).Code, "one at a time");
                CoreAssert.Equal(RunnerErrorCodes.Timeout, (await f.ReceivedAsync<RunnerPackValidateResult>(r => r.CorrelationId == "slow").ConfigureAwait(false)).Code, "the time limit");
                CoreAssert.True(!Directory.Exists(Path.Combine(f.Folder, "validate")) || !Directory.EnumerateFileSystemEntries(Path.Combine(f.Folder, "validate")).Any(), "no folder is left");
            }
        }

        private static async Task PackPauseAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                string runs = Path.Combine(RunnerFixture.TempFolder(), "runs");
                RunnerRunOffer offer = PackOffer(f, "r1", "echo x >> " + runs + "; sleep 0.1; echo done > value.txt", Approve(f, Tasks("a", "b", "c", "d", "e", "f")));
                offer.Settings.Concurrency = 1;
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(offer).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => File.Exists(runs), "work").ConfigureAwait(false);
                await f.SendAsync(new RunnerRunPause { RunId = "r1", LeaseEpoch = 1 }).ConfigureAwait(false);
                await f.ReceivedAsync<RunnerRunStateMessage>(s => s.State == RunnerRunStateEnum.Paused).ConfigureAwait(false);
                int before = File.ReadAllLines(runs).Length;
                await Task.Delay(500, ct).ConfigureAwait(false);
                CoreAssert.Equal(before, File.ReadAllLines(runs).Length, "episodes while paused");
                CoreAssert.True(before < 6, "it was paused in time");
                await f.SendAsync(new RunnerRunResume { RunId = "r1", LeaseEpoch = 1 }).ConfigureAwait(false);
                await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.Equal(6, Packs(f, "r1").Packs.Single().Passed, "every task passed");
            }
        }
    }
}
