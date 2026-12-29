namespace Test.Shared.Cli
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Stub;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cli;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Commands;
    using Waffle.Cli.Profiles;
    using Waffle.Configuration;
    using Waffle.Journaling;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// Run profiles, journals and the resume command.
    /// </summary>
    public static class CliRunSettingsTests
    {
        private const string _Suite = "Cli-RunSettings";
        private const string _Small = "{\"name\":\"small\",\"selection\":[\"output.json\"],\"defaults\":{\"trials\":2},\"steps\":{\"behavior\":{\"variants\":2,\"concurrency\":1,\"stopAfterIdenticalErrors\":0}}}";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Run profiles, journals and resume", new List<TestCaseDescriptor>
            {
                Case("OptionsMapped", "Every new run option reaches the request", OptionsMappedAsync),
                Case("OptionErrors", "Bad values of the new options are usage errors", OptionErrorsAsync),
                Case("DefaultsWithoutProfile", "Without a profile the request is as before", DefaultsWithoutProfileAsync),
                Case("OnlyGivenOptions", "With a profile only the options given replace its values", OnlyGivenOptionsAsync),
                Case("ProfileCommand", "run-profile lists, shows, validates and resolves", ProfileCommandAsync),
                Case("ProfileLookup", "A file comes before the user's folder, and that before the built-in profiles", ProfileLookupAsync),
                Case("ProfileProblems", "validate prints every problem and exits 1", ProfileProblemsAsync),
                Case("DryRunOrigins", "A dry run shows each given setting with its origin", DryRunOriginsAsync),
                Case("RunWithProfile", "A run uses the profile and records it", RunWithProfileAsync),
                Case("SeedNotSent", "--seed is also sent to a provider that takes one, and a run against an Anthropic subject warns once", SeedNotSentAsync),
                Case("NamedJudge", "A profile's judge comes from the saved subject profile of that name", NamedJudgeAsync),
                Case("JudgeLimits", "Limits count the judge unless --limits-without-judge is given, also after a resume, and its prices count", JudgeLimitsAsync),
                Case("JournalDeleted", "The default journal is gone after a complete run, one given with --journal stays", JournalDeletedAsync),
                Case("ResumeEqual", "An interrupted run resumed by the command has the scores of a whole run", ResumeEqualAsync),
                Case("ResumeElsewhere", "A run resumes from another folder and writes where it was told to", ResumeElsewhereAsync),
                Case("ResumeSecrets", "A key on the command line is not stored and must be given again", ResumeSecretsAsync),
                Case("ResumeChanged", "An option that changes results is refused, a higher limit is not", ResumeChangedAsync),
                Case("RetryErrors", "resume --retry-errors runs failed trials again, and is offered only when errors ended the run", RetryErrorsAsync),
                Case("ResumeList", "resume without a journal lists the unfinished runs", ResumeListAsync),
                Case("ResumeErrors", "Missing, foreign and incomplete journals are clear errors", ResumeErrorsAsync),
                Case("UnwritableFolder", "A folder that cannot be written warns and does not stop the run", UnwritableFolderAsync)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body)
        {
            return new TestCaseDescriptor(_Suite, id, name, body);
        }

        private static void Has(string text, params string[] parts)
        {
            foreach (string p in parts) CliHarness.Assert(text.Contains(p, StringComparison.Ordinal), "Expected '" + p + "' in: " + (text.Length > 1500 ? text.Substring(0, 1500) : text));
        }

        private static EvaluationRequest Map(RunProfile? profile, params string[] args)
        {
            return RunOptionsMapper.ToRequest(RunOptionsMapper.ParseRun(args), null, profile);
        }

        private static Task OptionsMappedAsync(CancellationToken token)
        {
            EvaluationRequest r = Map(null, "--streaming", "auto", "--attempt-timeout", "11", "--first-output-timeout", "12", "--idle-timeout", "13", "--trial-timeout", "14", "--on-trial-timeout", "fail",
                "--run-timeout", "15", "--pause", "16", "--max-requests", "17", "--judge-votes", "5", "--judge-vote-policy", "unanimous", "--tag", "team=a=b", "--tag", "build = 7 ", "--timeout", "99");
            CliHarness.Assert(r.Streaming == StreamingModeEnum.Auto && r.AttemptTimeoutSeconds == 11 && r.FirstOutputTimeoutSeconds == 12 && r.IdleTimeoutSeconds == 13 && r.TrialTimeoutSeconds == 14 && r.OnTrialTimeout == "fail", "time and streaming");
            CliHarness.Assert(r.RunTimeoutSeconds == 15 && r.PauseBetweenTrialsMs == 16 && r.MaxRequests == 17 && r.Votes == 5 && r.VotePolicy == "unanimous", "limits and votes");
            CliHarness.Assert(r.Labels.Count == 2 && r.Labels["team"] == "a=b" && r.Labels["build"] == "7", "tags");
            foreach (string mode in new[] { "on", "off" }) CliHarness.Assert(Map(null, "--streaming", mode).Streaming.ToString()!.ToLowerInvariant() == mode, mode);
            return Task.CompletedTask;
        }

        private static async Task OptionErrorsAsync(CancellationToken token)
        {
            foreach (string args in new[]
            {
                "--judge-votes 2", "--judge-votes 17", "--judge-votes 0", "--judge-vote-policy most", "--streaming maybe", "--trial-timeout 0", "--attempt-timeout 7201", "--run-timeout x", "--pause -1", "--max-requests 0",
                "--on-trial-timeout stop", "--tag name", "--tag =value", "--tag a=1 --tag a=2", "--journal a --no-journal", "--run-profile nope", "--run-profile ./quick"
            })
            {
                EchoSubject s = new EchoSubject("m");
                CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "m" }.Concat(args.Split(' ')).ToArray(), env => env.SubjectFactoryOverride = CliHarness.Echo(s, null), token).ConfigureAwait(false);
                CliHarness.Assert(r.ExitCode == 2 && s.Calls == 0 && r.Stderr.StartsWith("Error: ", StringComparison.Ordinal), args + ": " + r.ExitCode + " " + r.Stderr);
            }
        }

        private static Task DefaultsWithoutProfileAsync(CancellationToken token)
        {
            RunSettings s = Map(null).ExplicitSettings(RunStepEnum.Behavior);
            CliHarness.Assert(s.Trials == 3 && s.MinCases == 60 && s.ToolMode == null && s.Streaming == null && s.AttemptTimeoutSeconds == null && s.Concurrency == null && s.MaxContextTokens == null, "standard depth and nothing else");
            CliHarness.Assert(Map(null, "--timeout", "50").AttemptTimeoutSeconds == null, "--timeout belongs to the subject, as in 0.1.0");
            CliHarness.Assert(Map(null, "--tools", "off").ToolMode == ToolModeEnum.Off && Map(null, "--tools", "auto").ExplicitSettings(RunStepEnum.Behavior).ToolMode == "auto", "tools");
            EvaluationRequest quick = RunOptionsMapper.ToRequest(RunOptionsMapper.ParseRun(new List<string>()), new CliSettings { DefaultDepth = "quick" });
            CliHarness.Assert(quick.Trials == 1 && quick.Targets.MinPerDimension == 40, "the saved depth");
            return Task.CompletedTask;
        }

        private static Task OnlyGivenOptionsAsync(CancellationToken token)
        {
            RunProfile p = RunProfileJson.Parse(_Small);
            EvaluationRequest none = RunOptionsMapper.ToRequest(RunOptionsMapper.ParseRun(new List<string>()), new CliSettings { DefaultDepth = "thorough" }, p);
            CliHarness.Assert(!RunProfileJson.HasValues(none.ExplicitSettings(RunStepEnum.Behavior)) && !none.DimensionsGiven, "nothing is given, not even the saved depth");
            RunSettings some = Map(p, "--cases", "9", "--timeout", "50").ExplicitSettings(RunStepEnum.Behavior);
            CliHarness.Assert(some.MinCases == 9 && some.MinCasesPerSubDimension == null && some.Trials == null && some.AttemptTimeoutSeconds == 50, "only the options given");
            RunSettings depth = Map(p, "--depth", "quick").ExplicitSettings(RunStepEnum.Behavior);
            CliHarness.Assert(depth.Trials == 1 && depth.MinCases == 40, "a depth that was given");
            CliHarness.Assert(Map(p, "--dimensions", "quick").DimensionsGiven, "dimensions given, even the default ones");
            return Task.CompletedTask;
        }

        private static async Task ProfileCommandAsync(CancellationToken token)
        {
            CliRunResult list = await CliHarness.RunAsync(new[] { "run-profile", "list" }, null, token).ConfigureAwait(false);
            CliHarness.ExpectExit(list, 0);
            foreach (string name in RunProfileLibrary.Names)
            {
                Has(list.Stdout, name.PadRight(16) + "built in");
                CliRunResult show = await CliHarness.RunAsync(new[] { "run-profile", "show", name }, null, token).ConfigureAwait(false);
                CliHarness.Assert(show.ExitCode == 0 && RunProfileJson.Parse(show.Stdout).Name == name, "show " + name);
                CliRunResult valid = await CliHarness.RunAsync(new[] { "run-profile", "validate", name }, null, token).ConfigureAwait(false);
                CliHarness.Assert(valid.ExitCode == 0 && valid.Stdout.Contains("is valid", StringComparison.Ordinal), "validate " + name + ": " + valid.Stdout + valid.Stderr);
            }
            CliRunResult resolved = await CliHarness.RunAsync(new[] { "run-profile", "resolve", "thorough", "--trials", "2" }, null, token).ConfigureAwait(false);
            CliHarness.ExpectExit(resolved, 0);
            CliHarness.Assert(resolved.Stdout.Split('\n').Any(l => l.Contains("trials ", StringComparison.Ordinal) && l.TrimEnd().EndsWith("request", StringComparison.Ordinal)), resolved.Stdout);
            CliHarness.Assert(!resolved.Stdout.Contains("maxRetries", StringComparison.Ordinal), "defaults are left out");
            CliRunResult all = await CliHarness.RunAsync(new[] { "run-profile", "resolve", "thorough", "--all", "--format", "json" }, null, token).ConfigureAwait(false);
            List<ResolvedSettingInfo> rows = System.Text.Json.JsonSerializer.Deserialize(all.Stdout, CliJsonContext.Default.ListResolvedSettingInfo)!;
            CliHarness.Assert(rows.Any(r => r.Setting == "maxRetries" && r.Origin == "default" && r.Value == "4") && rows.Any(r => r.Setting == "minCases" && r.Value == "120" && r.Origin == "step behavior"), "all rows as JSON");
            foreach (string bad in new[] { "", "list x", "show", "resolve", "drop quick", "show nope", "show quick extra" })
            {
                CliRunResult r = await CliHarness.RunAsync(new[] { "run-profile" }.Concat(bad.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToArray(), null, token).ConfigureAwait(false);
                CliHarness.Assert(r.ExitCode == 2, "'" + bad + "' exits " + r.ExitCode);
            }
        }

        private static async Task ProfileLookupAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            void In(CliEnvironment env)
            {
                env.CurrentDirectory = dir;
                env.ConfigDirectory = Path.Combine(dir, "config");
            }

            string own = Path.Combine(dir, "config", "run-profiles");
            Directory.CreateDirectory(own);
            await File.WriteAllTextAsync(Path.Combine(own, "quick.json"), "{\"name\":\"q\",\"description\":\"my quick\"}", token).ConfigureAwait(false);
            await File.WriteAllTextAsync(Path.Combine(own, "broken.json"), "{", token).ConfigureAwait(false);
            CliRunResult list = await CliHarness.RunAsync(new[] { "run-profile", "list" }, In, token).ConfigureAwait(false);
            Has(list.Stdout, "my quick", "broken", "invalid, see", "standard");
            CliHarness.Assert(list.Stdout.Split('\n').Count(l => l.StartsWith("quick ", StringComparison.Ordinal)) == 1, "an own profile hides the built-in one");
            Has((await CliHarness.RunAsync(new[] { "run-profile", "show", "quick" }, In, token).ConfigureAwait(false)).Stdout, "my quick");
            await File.WriteAllTextAsync(Path.Combine(dir, "quick"), "{\"name\":\"f\",\"description\":\"a file\"}", token).ConfigureAwait(false);
            Has((await CliHarness.RunAsync(new[] { "run-profile", "show", "quick" }, In, token).ConfigureAwait(false)).Stdout, "a file");
        }

        private static async Task ProfileProblemsAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            string file = Path.Combine(dir, "p.json");
            await File.WriteAllTextAsync(file, "{\"name\":\"x\",\"steps\":{\"behavior\":{\"trials\":0,\"nope\":1}}}", token).ConfigureAwait(false);
            CliRunResult r = await CliHarness.RunAsync(new[] { "run-profile", "validate", file }, null, token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 1);
            Has(r.Stdout, "$.steps.behavior.trials", "$.steps.behavior.nope");
            await File.WriteAllTextAsync(file, "{\"name\":\"x\",\"steps\":{\"behavior\":{\"templates\":{\"output.none\":{\"trials\":2}}}}}", token).ConfigureAwait(false);
            r = await CliHarness.RunAsync(new[] { "run-profile", "validate", file }, null, token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 1);
            Has(r.Stdout, "output.none");
            CliRunResult run = await CliHarness.RunAsync(new[] { "run", "--model", "m", "--run-profile", file }, env => env.SubjectFactoryOverride = CliHarness.Echo(null, null), token).ConfigureAwait(false);
            CliHarness.ExpectExit(run, 2);
            Has(run.Stderr, "output.none");
        }

        private static async Task DryRunOriginsAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            string file = Path.Combine(dir, "p.json");
            await File.WriteAllTextAsync(file, "{\"name\":\"x\",\"selection\":[\"output\"],\"defaults\":{\"maxContextTokens\":4096},\"steps\":{\"behavior\":{\"variants\":2,\"dimensions\":{\"output\":{\"temperature\":0.5}}}}}", token).ConfigureAwait(false);
            CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "m", "--run-profile", file, "--trials", "2", "--dry-run" }, env => env.SubjectFactoryOverride = CliHarness.Echo(null, null), token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            Has(r.Stdout, "Dimensions:        output", "4096 tokens (from the run profile)", "2 per template (fixed)", "Settings:          4 given");
            string temperature = r.Stdout.Split('\n').Single(l => l.Contains("temperature", StringComparison.Ordinal));
            CliHarness.Assert(temperature.Contains("behavior dimension output", StringComparison.Ordinal) && temperature.Contains("0.5", StringComparison.Ordinal), temperature);
            CliRunResult plain = await CliHarness.RunAsync(new[] { "run", "--model", "m", "--dimensions", "output", "--max-context", "2048", "--dry-run" }, env => env.SubjectFactoryOverride = CliHarness.Echo(null, null), token).ConfigureAwait(false);
            Has(plain.Stdout, "2048 tokens (from --max-context)", "at least 60 applicable per dimension");
        }

        // Runs the command in one folder with one configuration folder, so that runs can be resumed.
        private static Task<CliRunResult> InAsync(string dir, CliSubjectSource source, CancellationToken token, params string[] args)
        {
            return CliHarness.RunAsync(args, env =>
            {
                env.CurrentDirectory = source.Folder ?? dir;
                env.ConfigDirectory = Path.Combine(dir, "config");
                env.SubjectFactoryOverride = source.Build ?? CliHarness.Echo(source.Subject, null);
            }, token);
        }

        private static async Task<string> SmallAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            await File.WriteAllTextAsync(Path.Combine(dir, "small.json"), _Small, token).ConfigureAwait(false);
            return dir;
        }

        private static string[] Journals(string dir)
        {
            string folder = Path.Combine(dir, "config", "journals");
            return Directory.Exists(folder) ? Directory.GetFiles(folder) : Array.Empty<string>();
        }

        private static async Task SeedNotSentAsync(CancellationToken token)
        {
            string dir = await SmallAsync(token).ConfigureAwait(false);
            try
            {
                foreach (string provider in new[] { "anthropic", "openai" })
                {
                    foreach (bool seeded in new[] { true, false })
                    {
                        using (StubModelServer server = new StubModelServer(q => StubReply.Text("{}")))
                        {
                            string endpoint = (provider == "anthropic" ? server.AnthropicEndpoint : server.OpenAiEndpoint).ToString();
                            CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--provider", provider, "--endpoint", endpoint, "--auth", "none", "--model", "m", "--run-profile", "small.json" }.Concat(seeded ? new[] { "--seed", "7" } : Array.Empty<string>()).ToArray(), env =>
                            {
                                env.CurrentDirectory = dir;
                                env.ConfigDirectory = Path.Combine(dir, "config");
                            }, token).ConfigureAwait(false);
                            string what = provider + ", seed " + seeded;
                            EvaluationReport report = JsonReportWriter.Deserialize(r.Stdout);
                            CliHarness.Assert(report.Complete && (!seeded || report.Settings.Seed == 7) && server.Requests.Count > 0, what + ": " + r.Stderr);
                            CliHarness.Assert(report.Warnings.Count(w => w.StartsWith("The sampling seed is not sent to m,", StringComparison.Ordinal)) == (seeded && provider == "anthropic" ? 1 : 0), what + ": " + String.Join("; ", report.Warnings));
                            CliHarness.Assert(server.Requests.Where(q => q.Provider != "models").All(q => q.RawBody.Contains("\"seed\":", StringComparison.Ordinal) == (seeded && provider == "openai")), what + ": " + server.Requests[0].RawBody);
                            // The first trial has the given seed, and each further one its own.
                            foreach (int trial in Enumerable.Range(0, seeded && provider == "openai" ? report.Settings.Trials : 0))
                                CliHarness.Assert(server.Requests.Any(q => q.RawBody.Contains("\"seed\":" + (7 + trial).ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)), what + ", no request with the seed of trial " + (trial + 1));
                        }
                    }
                }
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        private static async Task RunWithProfileAsync(CancellationToken token)
        {
            string dir = await SmallAsync(token).ConfigureAwait(false);
            CliRunResult r = await InAsync(dir, new CliSubjectSource(), token, "run", "--model", "m", "--run-profile", "small.json", "--seed", "4", "--tag", "team=x", "--trials", "1").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            EvaluationReport report = JsonReportWriter.Deserialize(r.Stdout);
            CliHarness.Assert(report.Profile != null && report.Labels!["team"] == "x" && report.Cases.All(c => c.SubDimension == "output.json" && c.Trials.Count == 1) && report.Cases.GroupBy(c => c.Template).All(g => g.Count() == 2), "profile, tag and trials");
        }

        private static async Task NamedJudgeAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            await File.WriteAllTextAsync(Path.Combine(dir, "j.json"), "{\"name\":\"j\",\"selection\":[\"writing.clarity\"],\"defaults\":{\"trials\":1},\"steps\":{\"behavior\":{\"variants\":1},\"judging\":{\"judge\":\"strong\",\"votes\":3}}}", token).ConfigureAwait(false);
            List<SubjectSpec> seen = new List<SubjectSpec>();
            EchoSubject judge = new EchoSubject("judge-model") { Reply = "VERDICT: PASS\nEVIDENCE: ready" };
            CliSubjectSource source = new CliSubjectSource
            {
                Build = spec =>
                {
                    seen.Add(spec);
                    return new SubjectBuildResult { Subject = spec.Model == "judge-model" ? judge : new EchoSubject(spec.Model) };
                }
            };
            CliRunResult missing = await InAsync(dir, source, token, "run", "--model", "m", "--run-profile", "j.json").ConfigureAwait(false);
            CliHarness.ExpectExit(missing, 2);
            Has(missing.Stderr, "strong", "waffle profile save strong");
            CliRunResult dry = await InAsync(dir, source, token, "run", "--model", "m", "--run-profile", "j.json", "--dry-run").ConfigureAwait(false);
            CliHarness.ExpectExit(dry, 0);
            Has(dry.Stdout, "Warning:", "strong");
            CliHarness.ExpectExit(await InAsync(dir, source, token, "profile", "save", "strong", "--model", "judge-model").ConfigureAwait(false), 0);
            CliRunResult r = await InAsync(dir, source, token, "run", "--model", "m", "--run-profile", "j.json").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            EvaluationReport report = JsonReportWriter.Deserialize(r.Stdout);
            CliHarness.Assert(judge.Calls >= 3 && report.Judges!.Any(j => j.Name == "strong" && j.Model == "judge-model"), "the saved profile judged: " + judge.Calls);
        }

        private static async Task JudgeLimitsAsync(CancellationToken token)
        {
            CliHarness.Assert(Map(null).LimitsIncludeJudge == null && Map(null, "--limits-without-judge").LimitsIncludeJudge == false, "the option reaches the request");
            string dir = CliHarness.TempDir();
            CliSubjectSource source = new CliSubjectSource
            {
                Build = spec => new SubjectBuildResult { Subject = new EchoSubject(spec.Model ?? "") { Reply = spec.Model == "j" ? "VERDICT: PASS\nEVIDENCE: ready" : "ready" } }
            };
            List<string> run = new List<string> { "run", "--model", "m", "--dimensions", "writing.clarity", "--variants", "2", "--trials", "1", "--seed", "3", "--concurrency", "1", "--judge-model", "j" };

            Task<CliRunResult> RunAsync(params string[] more)
            {
                return InAsync(dir, source, token, run.Concat(more).ToArray());
            }

            CliRunResult r = await RunAsync("--price-input", "1", "--judge-price-input", "2", "--judge-price-output", "3").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            UsageSummary whole = JsonReportWriter.Deserialize(r.Stdout).Usage;
            CliHarness.Assert(whole.JudgeRequests > 1 && Math.Abs(whole.JudgeCostUsd!.Value - (whole.JudgeInputTokens!.Value * 2m + whole.JudgeOutputTokens!.Value * 3m) / 1000000m) <= 0.000001m * whole.JudgeRequests, "the prices of the judge: " + whole.JudgeCostUsd + " for " + whole.JudgeInputTokens + " and " + whole.JudgeOutputTokens + " in " + whole.JudgeRequests);
            r = await RunAsync("--price-input", "1", "--judge-price-input", "2", "--dry-run").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            Has(r.Stdout, "Judge (est.):", whole.JudgeRequests + " requests", "not in the numbers above");
            Has((await RunAsync("--dry-run").ConfigureAwait(false)).Stdout, "cost not known (no prices given)");

            string few = (whole.RequestsWithJudge - 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            r = await RunAsync("--max-requests", few, "--markdown", "cut.md").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 3);
            EvaluationReport cut = JsonReportWriter.Deserialize(r.Stdout);
            Has(cut.IncompleteReason!, "the judge included");
            CliHarness.Assert(cut.Usage.RequestsWithJudge < whole.RequestsWithJudge, "nothing passed the limit");
            Has(await File.ReadAllTextAsync(Path.Combine(dir, "cut.md"), token).ConfigureAwait(false), "| Total | With the judge | Without the judge |", "| Requests | " + cut.Usage.RequestsWithJudge + " | " + cut.Usage.Requests + " |", "| Estimated cost | not known | not known |");
            string journal = Journals(dir).Single();
            r = await InAsync(dir, source, token, "resume", journal, "--limits-without-judge").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            CliHarness.Assert(JsonReportWriter.Deserialize(r.Stdout).Complete, "the same limit without the judge is enough");
            CliHarness.ExpectExit(await RunAsync("--limits-without-judge", "--max-requests", whole.Requests.ToString(System.Globalization.CultureInfo.InvariantCulture)).ConfigureAwait(false), 0);

            r = await RunAsync("--price-input", "1", "--max-cost-usd", "5").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            CliHarness.Assert(JsonReportWriter.Deserialize(r.Stdout).Messages!.Any(m => m.Code == ReportMessageCodes.JudgeUnpriced), "a judge without prices");
            foreach (string bad in new[] { "--judge-price-input=-1", "--judge-price-output=x", "--limits-without-judge=maybe" }) CliHarness.ExpectExit(await RunAsync(bad).ConfigureAwait(false), 2);
        }

        private static async Task JournalDeletedAsync(CancellationToken token)
        {
            string dir = await SmallAsync(token).ConfigureAwait(false);
            CliHarness.ExpectExit(await InAsync(dir, new CliSubjectSource(), token, "run", "--model", "m", "--run-profile", "small.json").ConfigureAwait(false), 0);
            CliHarness.Assert(Journals(dir).Length == 0, "deleted");
            CliHarness.ExpectExit(await InAsync(dir, new CliSubjectSource(), token, "run", "--model", "m", "--run-profile", "small.json", "--journal", "mine.jsonl").ConfigureAwait(false), 0);
            CliHarness.Assert(File.Exists(Path.Combine(dir, "mine.jsonl")) && Journals(dir).Length == 0, "kept where it was asked for");
            CliRunResult again = await InAsync(dir, new CliSubjectSource(), token, "run", "--model", "m", "--run-profile", "small.json", "--journal", "mine.jsonl").ConfigureAwait(false);
            CliHarness.ExpectExit(again, 2);
            Has(again.Stderr, "already holds a run");
            CliRunResult none = await InAsync(dir, new CliSubjectSource { Subject = new EchoSubject("m") { FailEvery = 1 } }, token, "run", "--model", "m", "--run-profile", "small.json", "--no-journal").ConfigureAwait(false);
            CliHarness.ExpectExit(none, 3);
            CliHarness.Assert(Journals(dir).Length == 0 && !none.Stderr.Contains("waffle resume", StringComparison.Ordinal), "no journal, no hint");
        }

        // Interrupts a run after some requests and returns its journal.
        private static async Task<string> InterruptAsync(string dir, int after, CancellationToken token, params string[] more)
        {
            using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                EchoSubject s = new EchoSubject("m") { CancelSource = cts, CancelAfter = after };
                CliRunResult r = await InAsync(dir, new CliSubjectSource { Subject = s }, cts.Token, new[] { "run", "--model", "m", "--run-profile", "small.json", "--seed", "4" }.Concat(more).ToArray()).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 130);
                string journal = Journals(dir).Single();
                Has(r.Stderr, "Continue this run with: waffle resume " + journal);
                return journal;
            }
        }

        private static async Task ResumeEqualAsync(CancellationToken token)
        {
            string dir = await SmallAsync(token).ConfigureAwait(false);
            EchoSubject one = new EchoSubject("m");
            EvaluationReport whole = JsonReportWriter.Deserialize((await InAsync(dir, new CliSubjectSource { Subject = one }, token, "run", "--model", "m", "--run-profile", "small.json", "--seed", "4").ConfigureAwait(false)).Stdout);
            for (int after = 1; after < one.Calls; after += 3)
            {
                string journal = await InterruptAsync(dir, after, token).ConfigureAwait(false);
                EchoSubject rest = new EchoSubject("m");
                CliRunResult r = await InAsync(dir, new CliSubjectSource { Subject = rest }, token, "resume", journal).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 0);
                EvaluationReport report = JsonReportWriter.Deserialize(r.Stdout);
                CliHarness.Assert(report.Overall.Score == whole.Overall.Score && report.ConfigurationHash == whole.ConfigurationHash
                    && report.Cases.Select(c => c.CaseId + c.Score).SequenceEqual(whole.Cases.Select(c => c.CaseId + c.Score)), "the same result after " + after);
                CliHarness.Assert(rest.Calls <= one.Calls - after + 1 && Journals(dir).Length == 0, "finished trials are not repeated, and the journal is gone");
            }
        }

        private static async Task ResumeElsewhereAsync(CancellationToken token)
        {
            string dir = await SmallAsync(token).ConfigureAwait(false);
            string journal = await InterruptAsync(dir, 3, token, "--output", "out.json", "--label", "x y").ConfigureAwait(false);
            File.Delete(Path.Combine(dir, "out.json"));
            string other = CliHarness.TempDir();
            CliRunResult r = await InAsync(dir, new CliSubjectSource { Folder = other }, token, "resume", Path.GetFileNameWithoutExtension(journal), "--markdown", "here.md").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            CliHarness.Assert(File.Exists(Path.Combine(dir, "out.json")) && File.Exists(Path.Combine(other, "here.md")), "stored paths belong to the first folder, new ones to this one");
            EvaluationReport report = JsonReportWriter.Deserialize(await File.ReadAllTextAsync(Path.Combine(dir, "out.json"), token).ConfigureAwait(false));
            CliHarness.Assert(report.Settings.Label == "x y" && report.Complete, "label");
        }

        private static async Task ResumeSecretsAsync(CancellationToken token)
        {
            string dir = await SmallAsync(token).ConfigureAwait(false);
            string journal = await InterruptAsync(dir, 3, token, "--api-key", "sk-hidden-1", "--header", "X-Key: hidden-2", "--label", "about sk-hidden-1").ConfigureAwait(false);
            string text = await File.ReadAllTextAsync(journal, token).ConfigureAwait(false);
            CliHarness.Assert(!text.Contains("hidden", StringComparison.Ordinal), "no secret in the journal");
            // The secret options are left out even when nobody listed their values.
            using (FileRunJournal unused = new FileRunJournal(Path.Combine(dir, "unused.jsonl")))
            {
                JournalFiles.Store(new CliEnvironment { ConfigDirectory = dir }, unused, RunOptionsMapper.ParseRun(new[] { "--model", "m", "--api-key", "k-9", "--header", "A: b-9" }), "m", new List<string>(), new Dictionary<string, string>());
                string stored = String.Join(" ", unused.HostData.Values);
                CliHarness.Assert(!stored.Contains("k-9", StringComparison.Ordinal) && !stored.Contains("b-9", StringComparison.Ordinal) && unused.HostData[JournalFiles.LeftOutKey] == "--api-key,--header", stored);
            }
            CliRunResult missing = await InAsync(dir, new CliSubjectSource(), token, "resume", journal).ConfigureAwait(false);
            CliHarness.ExpectExit(missing, 2);
            Has(missing.Stderr, "--api-key", "--header", "--label");
            CliRunResult r = await InAsync(dir, new CliSubjectSource(), token, "resume", journal, "--api-key-env", "KEY", "--header", "X-Key: hidden-2", "--label", "z").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            CliHarness.Assert(!r.Stdout.Contains("hidden", StringComparison.Ordinal), "no secret in the report");
        }

        private static async Task ResumeChangedAsync(CancellationToken token)
        {
            string dir = await SmallAsync(token).ConfigureAwait(false);
            string journal = await InterruptAsync(dir, 3, token, "--label", "first").ConfigureAwait(false);
            EchoSubject s = new EchoSubject("m");
            CliRunResult r = await InAsync(dir, new CliSubjectSource { Subject = s }, token, "resume", journal, "--trials", "4", "--temperature", "0.5").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 2);
            Has(r.Stderr, "trials was 2 and is now 4", "temperature was not set and is now 0.5");
            await File.WriteAllTextAsync(Path.Combine(dir, "small.json"), _Small.Replace("\"variants\":2", "\"variants\":3", StringComparison.Ordinal), token).ConfigureAwait(false);
            r = await InAsync(dir, new CliSubjectSource { Subject = s }, token, "resume", journal).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 2);
            Has(r.Stderr, "variants was 2 and is now 3");
            CliHarness.Assert(s.Calls == 0, "nothing was sent");
            await File.WriteAllTextAsync(Path.Combine(dir, "small.json"), _Small, token).ConfigureAwait(false);
            r = await InAsync(dir, new CliSubjectSource(), token, "resume", journal, "--max-requests", "4").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 3);
            CliHarness.Assert(File.Exists(journal), "an incomplete run keeps its journal");
            r = await InAsync(dir, new CliSubjectSource(), token, "resume", journal, "--concurrency", "8", "--max-requests", "1000", "--label", "second").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            CliHarness.Assert(JsonReportWriter.Deserialize(r.Stdout).Settings.Label == "second", "an option given now replaces the stored one");
        }

        private static async Task RetryErrorsAsync(CancellationToken token)
        {
            string dir = await SmallAsync(token).ConfigureAwait(false);
            string[] run = new[] { "run", "--model", "m", "--run-profile", "small.json", "--seed", "4" };
            EvaluationReport whole = JsonReportWriter.Deserialize((await InAsync(dir, new CliSubjectSource(), token, run).ConfigureAwait(false)).Stdout);
            int trials = whole.Cases.Sum(c => c.Trials.Count);
            foreach (bool retry in new[] { false, true })
            {
                CliRunResult broken = await InAsync(dir, new CliSubjectSource { Subject = new EchoSubject("m") { FailEvery = 2 } }, token, run).ConfigureAwait(false);
                CliHarness.ExpectExit(broken, 3);
                string journal = Journals(dir).Single();
                Has(broken.Stderr, "Continue this run with: waffle resume " + journal, "Add --retry-errors to run the " + (trials / 2) + " trial(s) again");
                Has((await InAsync(dir, new CliSubjectSource(), token, "resume").ConfigureAwait(false)).Stdout, (trials / 2) + " ended with an error (--retry-errors)");
                if (!retry)
                {
                    EchoSubject none = new EchoSubject("m");
                    CliRunResult plain = await InAsync(dir, new CliSubjectSource { Subject = none }, token, "resume", journal).ConfigureAwait(false);
                    CliHarness.ExpectExit(plain, 3);
                    CliHarness.Assert(none.Calls == 0 && JsonReportWriter.Deserialize(plain.Stdout).RepeatedTrials == null, "without the option nothing is sent again: " + none.Calls);
                    File.Delete(journal);
                    continue;
                }
                EchoSubject back = new EchoSubject("m");
                CliRunResult r = await InAsync(dir, new CliSubjectSource { Subject = back }, token, "resume", journal, "--retry-errors").ConfigureAwait(false);
                CliHarness.ExpectExit(r, 0);
                EvaluationReport report = JsonReportWriter.Deserialize(r.Stdout);
                CliHarness.Assert(back.Calls == trials / 2 && report.RepeatedTrials == trials / 2 && report.Overall.Score == whole.Overall.Score && report.Usage.Requests == trials + trials / 2, "calls " + back.Calls + ", repeated " + report.RepeatedTrials);
                CliHarness.Assert(report.Warnings.Any(w => w.Contains("can raise the scores", StringComparison.Ordinal)), "warning");
            }
            CliHarness.ExpectExit(await InAsync(dir, new CliSubjectSource(), token, run.Append("--retry-errors").ToArray()).ConfigureAwait(false), 2);
            string canceled = await InterruptAsync(dir, 3, token).ConfigureAwait(false);
            CliHarness.Assert(!(await InAsync(dir, new CliSubjectSource(), token, "resume").ConfigureAwait(false)).Stdout.Contains("--retry-errors", StringComparison.Ordinal), "not offered for a canceled run: " + canceled);
        }

        private static async Task ResumeListAsync(CancellationToken token)
        {
            string dir = await SmallAsync(token).ConfigureAwait(false);
            CliRunResult empty = await InAsync(dir, new CliSubjectSource(), token, "resume").ConfigureAwait(false);
            CliHarness.Assert(empty.ExitCode == 0 && empty.Stdout.Length == 0 && empty.Stderr.Contains("No unfinished runs", StringComparison.Ordinal), empty.Stderr);
            string journal = await InterruptAsync(dir, 4, token).ConfigureAwait(false);
            await File.WriteAllTextAsync(Path.Combine(dir, "config", "journals", "x.jsonl"), "junk\n", token).ConfigureAwait(false);
            CliRunResult r = await InAsync(dir, new CliSubjectSource(), token, "resume").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            Has(r.Stdout, "UTC  m  3 of ", journal, "unreadable: ");
        }

        private static async Task ResumeErrorsAsync(CancellationToken token)
        {
            string dir = await SmallAsync(token).ConfigureAwait(false);
            CliRunResult r = await InAsync(dir, new CliSubjectSource(), token, "resume", "none.jsonl").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 1);
            Has(r.Stderr, "does not exist");
            string foreign = Path.Combine(dir, "foreign.jsonl");
            using (FileRunJournal j = new FileRunJournal(foreign)) await j.AppendAsync(new RunJournalEntry { Kind = RunJournalEntryKindEnum.Plan, Plan = new RunJournalPlan() }, token).ConfigureAwait(false);
            r = await InAsync(dir, new CliSubjectSource(), token, "resume", foreign).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 2);
            Has(r.Stderr, "not written by the waffle command");
            foreach (string option in new[] { "--dry-run", "--no-journal", "--journal=x" }) CliHarness.ExpectExit(await InAsync(dir, new CliSubjectSource(), token, "resume", foreign, option).ConfigureAwait(false), 2);
            CliHarness.ExpectExit(await InAsync(dir, new CliSubjectSource(), token, "resume", foreign, "extra").ConfigureAwait(false), 2);
        }

        private static async Task UnwritableFolderAsync(CancellationToken token)
        {
            string dir = await SmallAsync(token).ConfigureAwait(false);
            Directory.CreateDirectory(Path.Combine(dir, "config"));
            // A file where the folder should be.
            await File.WriteAllTextAsync(Path.Combine(dir, "config", "journals"), "", token).ConfigureAwait(false);
            CliRunResult r = await InAsync(dir, new CliSubjectSource(), token, "run", "--model", "m", "--run-profile", "small.json").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            Has(r.Stderr, "No journal is kept");
        }
    }
}
