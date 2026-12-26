namespace Test.Shared.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Comparison;
    using Waffle.Configuration;
    using Waffle.Judging;
    using Waffle.Provenance;
    using Waffle.Reporting;
    using Waffle.Scoring;
    using Waffle.Subjects;

    /// <summary>
    /// Settings in reports: configuration hash, comparisons, older reports, replay, and scoring with uneven trials.
    /// </summary>
    public static class ReportSettingsTests
    {
        private const string _Suite = "ReportSettings";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Settings in reports and comparisons", new List<TestCaseDescriptor>
            {
                Case("HashUnchanged", "Settings that do not change results, or equal the defaults, keep the hash", HashUnchangedAsync),
                Case("HashChanged", "Each setting that changes results changes the hash, at every scope", HashChangedAsync),
                Case("HashSameEffect", "The same values give the same hash from a request and from a profile", HashSameEffectAsync),
                Case("NoDifference", "Equal runs list no differing setting", NoDifferenceAsync),
                Case("Differences", "Differing settings are listed with their scope", DifferencesAsync),
                Case("Warnings", "Sampling, tools, judging and streaming give a warning, other settings do not", WarningsAsync),
                Case("ScopeAgainstBase", "A scope that one report does not list is compared by its effective value", ScopeAgainstBaseAsync),
                Case("OldReport", "A 1.0 report loads and compares by what it recorded", OldReportAsync),
                Case("ReplayScopes", "Replay uses the context limits, votes and time-outs of the run", ReplayScopesAsync),
                Case("UnevenTrials", "Calibration and curves weigh cases the same with uneven trials", UnevenTrialsAsync),
                Case("Guards", "Differences reject blank and null text", GuardsAsync)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body)
        {
            return new TestCaseDescriptor(_Suite, id, name, body);
        }

        private static async Task<EvaluationReport> RunAsync(string behavior, CancellationToken token, string judging = "", Action<EvaluationRequest>? change = null)
        {
            EvaluationRequest r = RunFixture.Request(new RecordingSubject(), "\"behavior\":{" + behavior + "},\"judging\":{" + judging + "}");
            if (judging.Length > 0) r.Judge = new VotingJudge("P");
            change?.Invoke(r);
            return await RunFixture.RunAsync(r, token).ConfigureAwait(false);
        }

        private static async Task HashUnchangedAsync(CancellationToken token)
        {
            string hash = (await RunFixture.RunAsync(RunFixture.Request(new RecordingSubject()), token).ConfigureAwait(false)).ConfigurationHash;
            CoreAssert.Equal(hash, (await RunAsync("", token).ConfigureAwait(false)).ConfigurationHash, "the same run through a profile");
            foreach (string s in new[]
            {
                "\"concurrency\":2", "\"requestsPerMinute\":90000", "\"pauseBetweenTrialsMs\":1", "\"maxRetries\":1", "\"stopAfterIdenticalErrors\":3", "\"stepTimeoutSeconds\":90", "\"limits\":{\"maxTokens\":90000}",
                "\"streaming\":\"off\"", "\"onTrialTimeout\":\"error\"", "\"enabled\":true", "\"captureContent\":true", "\"telemetryLevel\":\"full\"", "\"dimensions\":{\"code\":{\"trials\":1,\"concurrency\":1}}", "\"dimensions\":{\"honesty\":{\"trials\":4}}"
            })
                CoreAssert.Equal(hash, (await RunAsync(s, token).ConfigureAwait(false)).ConfigurationHash, s);
        }

        private static async Task HashChangedAsync(CancellationToken token)
        {
            Dictionary<string, string> seen = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string s in new[]
            {
                "", "\"streaming\":\"on\"", "\"attemptTimeoutSeconds\":30", "\"firstOutputTimeoutSeconds\":30", "\"idleTimeoutSeconds\":30", "\"trialTimeoutSeconds\":30", "\"onTrialTimeout\":\"fail\"", "\"temperature\":0.5",
                "\"dimensions\":{\"code\":{\"temperature\":0.5}}", "\"subDimensions\":{\"code.one\":{\"temperature\":0.5}}", "\"templates\":{\"code.a\":{\"temperature\":0.5}}", "\"dimensions\":{\"code\":{\"trials\":2}}",
                "\"dimensions\":{\"code\":{\"samplingSeed\":4}}", "\"dimensions\":{\"code\":{\"enabled\":false}}", "\"dimensions\":{\"code\":{\"toolMode\":\"off\"}}", "\"templates\":{\"code.a\":{\"variants\":3}}"
            })
                seen.Add((await RunAsync(s, token).ConfigureAwait(false)).ConfigurationHash, s);
            foreach (string s in new[] { "\"votes\":1", "\"votes\":3", "\"votePolicy\":\"unanimous\"", "\"temperature\":0.5", "\"templates\":{\"writing.j\":{\"votes\":3}}" })
            {
                string hash = (await RunAsync("", token, s).ConfigureAwait(false)).ConfigurationHash;
                CoreAssert.True(seen.TryAdd(hash, "judging " + s), "judging " + s + " has the hash of " + (seen.TryGetValue(hash, out string? same) ? same : ""));
            }
            CoreAssert.Equal(21, seen.Count, "different hashes");
            CoreAssert.Equal("", seen[(await RunAsync("", token, "\"enabled\":false").ConfigureAwait(false)).ConfigurationHash], "judging turned off is the same as no judge");
        }

        private static async Task HashSameEffectAsync(CancellationToken token)
        {
            string profile = (await RunAsync("\"streaming\":\"auto\",\"trialTimeoutSeconds\":60,\"temperature\":0.5", token).ConfigureAwait(false)).ConfigurationHash;
            string request = (await RunAsync("", token, "", r => { r.Streaming = StreamingModeEnum.Auto; r.TrialTimeoutSeconds = 60; r.Sampling.Temperature = 0.5; }).ConfigureAwait(false)).ConfigurationHash;
            CoreAssert.Equal(profile, request, "hash");
        }

        private static ComparisonReport Compare(EvaluationReport a, EvaluationReport b)
        {
            // The fixture has two cases in a dimension. With these limits that is enough, so only the settings are left to warn about.
            return ReportComparer.Compare(a, b, new ComparisonOptions { AllowPartial = true, MinMatchedCases = 1, Alpha = 1 });
        }

        private static async Task NoDifferenceAsync(CancellationToken token)
        {
            EvaluationReport a = await RunFixture.RunAsync(RunFixture.Request(new RecordingSubject()), token).ConfigureAwait(false);
            EvaluationReport b = await RunAsync("", token).ConfigureAwait(false);
            ComparisonReport c = Compare(a, b);
            CoreAssert.True(c.SettingDifferences.Count == 0 && c.Warnings.Count == 0, String.Join(" / ", c.SettingDifferences.Select(d => d.Where() + " " + d.Setting)) + String.Join(" / ", c.Warnings));
            CoreAssert.True(!ComparisonWriter.ToMarkdown(c).Contains("Setting that differs", StringComparison.Ordinal), "no table");
        }

        private static async Task DifferencesAsync(CancellationToken token)
        {
            EvaluationReport a = await RunAsync("\"concurrency\":2,\"dimensions\":{\"code\":{\"temperature\":0.5}}", token, "\"votes\":1").ConfigureAwait(false);
            EvaluationReport b = await RunAsync("\"concurrency\":3,\"trialTimeoutSeconds\":60", token, "\"votes\":3").ConfigureAwait(false);
            ComparisonReport c = Compare(a, b);
            string[] expected =
            {
                "behavior concurrency 2 3 False", "behavior dimension code temperature 0.5  True", "behavior trialTimeoutSeconds  60 True", "judging votes 1 3 True"
            };
            CoreAssert.Equal(String.Join("\n", expected), String.Join("\n", c.SettingDifferences.Select(d => d.Where() + " " + d.Setting + " " + d.Baseline + " " + d.Candidate + " " + d.AffectsResults).OrderBy(x => x, StringComparer.Ordinal)), "differences");
            ComparisonReport back = ComparisonWriter.FromJson(ComparisonWriter.ToJson(c));
            CoreAssert.Equal(4, back.SettingDifferences.Count, "differences after a round trip");
            CoreAssert.True(ComparisonWriter.ToMarkdown(c).Contains("| temperature | behavior dimension code | 0.5 | not set |", StringComparison.Ordinal), ComparisonWriter.ToMarkdown(c));
        }

        private static async Task WarningsAsync(CancellationToken token)
        {
            EvaluationReport plain = await RunAsync("", token, "\"votes\":1").ConfigureAwait(false);
            foreach (KeyValuePair<string, string> c in new Dictionary<string, string>
            {
                { "\"temperature\":0.2|", "different sampling settings (temperature not set and 0.2)" },
                { "\"dimensions\":{\"code\":{\"maxTokens\":9}}|", "different sampling settings (dimension code maxTokens not set and 9)" },
                { "\"toolMode\":\"off\"|", "different tool settings (toolMode auto and off)" },
                { "\"maxToolIterations\":5|", "different tool settings (maxToolIterations 12 and 5)" },
                { "\"streaming\":\"on\"|", "different streaming settings (streaming off and on)" },
                { "|\"votes\":3", "different judging settings (votes 1 and 3)" }
            })
            {
                string[] parts = c.Key.Split('|');
                ComparisonReport r = Compare(plain, await RunAsync(parts[0], token, parts[1].Length == 0 ? "\"votes\":1" : parts[1]).ConfigureAwait(false));
                CoreAssert.True(r.Warnings.Count == 1 && r.Warnings[0].Contains(c.Value, StringComparison.Ordinal), c.Key + ": " + String.Join(" / ", r.Warnings));
                CoreAssert.True(r.Messages.Count == 1 && r.Messages[0].Text == r.Warnings[0] && r.Messages[0].Code == ReportMessageCodes.CompareSettings, c.Key + ": code");
                string words = c.Value.Substring(c.Value.IndexOf('(', StringComparison.Ordinal) + 1).TrimEnd(')');
                string[] sides = words.Split(" and ");
                int space = sides[0].StartsWith("dimension", StringComparison.Ordinal) ? "dimension code maxTokens".Length : sides[0].IndexOf(' ', StringComparison.Ordinal);
                CoreAssert.Equal(sides[0].Substring(0, space) + ": " + sides[0].Substring(space + 1).Replace("not set", "-", StringComparison.Ordinal) + " / " + sides[1], r.Messages[0].Parameters["settings"], c.Key + ": values");
            }
            ComparisonReport quiet = Compare(plain, await RunAsync("\"samplingSeed\":4,\"concurrency\":2,\"maxRetries\":2,\"trialTimeoutSeconds\":50", token, "\"votes\":1").ConfigureAwait(false));
            CoreAssert.True(quiet.SettingDifferences.Count == 4 && quiet.Warnings.Count == 0 && quiet.Messages.Count == 0, String.Join(" / ", quiet.Warnings));

            // The other warnings have codes too, in the same order as their sentences.
            EvaluationReport other = await RunAsync("", token, "\"votes\":1").ConfigureAwait(false);
            other.Settings.Seed = plain.Settings.Seed + 1;
            other.Cases.RemoveAt(0);
            other.Suites.Add(new SuiteInfo { Id = "changed", Version = 1, Sha256 = "b" });
            other.Suites.Add(new SuiteInfo { Id = "newer", Version = 2 });
            plain.Suites.Add(new SuiteInfo { Id = "changed", Version = 1, Sha256 = "a" });
            plain.Suites.Add(new SuiteInfo { Id = "newer", Version = 1 });
            ComparisonReport all = Compare(plain, other);
            CoreAssert.Equal("compareUnmatched compareSeeds compareSuiteContent compareSuiteVersion", String.Join(" ", all.Messages.Select(m => m.Code)), "codes");
            CoreAssert.True(all.Messages.Select(m => m.Text).SequenceEqual(all.Warnings), "the sentences are the warnings");
            CoreAssert.Equal("1", all.Messages[0].Parameters["cases"], "unmatched cases");
            CoreAssert.Equal(plain.Settings.Seed + " " + other.Settings.Seed, all.Messages[1].Parameters["baseline"] + " " + all.Messages[1].Parameters["candidate"], "seeds");
            CoreAssert.Equal("newer 1 2", all.Messages[3].Parameters["suite"] + " " + all.Messages[3].Parameters["baseline"] + " " + all.Messages[3].Parameters["candidate"], "versions");
        }

        private static async Task ScopeAgainstBaseAsync(CancellationToken token)
        {
            EvaluationReport scoped = await RunAsync("\"temperature\":0.1,\"dimensions\":{\"code\":{\"temperature\":0.7},\"writing\":{\"temperature\":0.7}}", token).ConfigureAwait(false);
            EvaluationReport wide = await RunAsync("\"temperature\":0.7", token).ConfigureAwait(false);
            ComparisonReport c = Compare(scoped, wide);
            CoreAssert.True(c.SettingDifferences.Count == 1 && c.SettingDifferences[0].Scope == null, "both dimensions ran at 0.7, only the base differs: " + String.Join(" / ", c.SettingDifferences.Select(d => d.Where())));
            EvaluationReport template = await RunAsync("\"dimensions\":{\"code\":{\"temperature\":0.7}},\"templates\":{\"code.a\":{\"temperature\":0.2}}", token).ConfigureAwait(false);
            c = Compare(await RunAsync("\"dimensions\":{\"code\":{\"temperature\":0.7}}", token).ConfigureAwait(false), template);
            CoreAssert.True(c.SettingDifferences.Count == 1 && c.SettingDifferences[0].Name == "code.a" && c.SettingDifferences[0].Baseline == "0.7" && c.SettingDifferences[0].Candidate == "0.2", "the template's baseline is its dimension's value");
        }

        private static EvaluationReport Old(EvaluationReport report)
        {
            EvaluationReport old = JsonReportWriter.Deserialize(JsonReportWriter.Serialize(report));
            old.SchemaVersion = "1.0";
            old.ResolvedSettings = null;
            old.Profile = null;
            old.Settings.Streaming = null;
            string json = JsonReportWriter.Serialize(old);
            // The properties 1.1 added are absent from a real 1.0 file.
            foreach (string added in new[] { "profile", "resolvedSettings", "labels", "judges", "streaming", "votes", "voteAgreement" })
                json = System.Text.RegularExpressions.Regex.Replace(json, ",?\\s*\"" + added + "\": null", "");
            json = System.Text.RegularExpressions.Regex.Replace(json, ",\\s*\"timedOut\": false", "");
            CoreAssert.True(!json.Contains("resolvedSettings", StringComparison.Ordinal) && !json.Contains("timedOut", StringComparison.Ordinal), "a 1.0 file");
            return JsonReportWriter.Deserialize(json);
        }

        private static async Task OldReportAsync(CancellationToken token)
        {
            EvaluationReport now = await RunFixture.RunAsync(RunFixture.Request(new RecordingSubject()), token).ConfigureAwait(false);
            EvaluationReport old = Old(now);
            CoreAssert.True(old.SchemaVersion == "1.0" && old.ResolvedSettings == null && old.Overall.Score == now.Overall.Score, "loads");
            CoreAssert.Equal(now.ConfigurationHash, ConfigurationHash.Compute(old), "hash");
            ComparisonReport same = Compare(old, now);
            CoreAssert.True(same.SettingDifferences.Count == 0 && same.Warnings.Count == 0, "equal: " + String.Join(" / ", same.SettingDifferences.Select(d => d.Setting + " " + d.Baseline + " " + d.Candidate)));
            EvaluationReport other = await RunAsync("\"maxRetries\":1,\"temperature\":0.5,\"streaming\":\"on\",\"trials\":2", token, "\"votes\":3").ConfigureAwait(false);
            ComparisonReport c = Compare(old, other);
            CoreAssert.Equal("judgeModel,streaming,temperature,trials", String.Join(",", c.SettingDifferences.Select(d => d.Setting).OrderBy(x => x, StringComparer.Ordinal)), "retries were never recorded, so they are not compared");
            CoreAssert.Equal(3, c.Warnings.Count(w => w.StartsWith("The reports use different", StringComparison.Ordinal)), "warnings for sampling, judging and streaming");
            CoreAssert.True(MarkdownReportWriter.Render(old).Contains("Configuration hash", StringComparison.Ordinal), "Markdown of a 1.0 report");
        }

        private static async Task ReplayScopesAsync(CancellationToken token)
        {
            RecordingSubject s = new RecordingSubject(async (q, t) =>
            {
                if (RecordingSubject.TemplateOf(q) == "code.a") await Task.Delay(20000, t).ConfigureAwait(false);
                return RecordingSubject.Red();
            });
            EvaluationRequest r = RunFixture.Request(s, "\"behavior\":{\"dimensions\":{\"code\":{\"trialTimeoutSeconds\":1,\"onTrialTimeout\":\"fail\",\"maxContextTokens\":2048}}},\"judging\":{\"templates\":{\"writing.j\":{\"votes\":3,\"votePolicy\":\"unanimous\"}}}");
            r.Judge = new VotingJudge("PPP");
            r.Transcripts = TranscriptRetentionEnum.All;
            WaffleEvaluator ev = SuiteValidationTests.Evaluator();
            EvaluationReport report = await ev.RunAsync(r, null, token).ConfigureAwait(false);
            EvaluationReport replay = await ev.ReplayAsync(report, new VotingJudge("PPF"), r.SuiteSources, token).ConfigureAwait(false);
            CoreAssert.True(RunFixture.Trials(replay, "writing.j").All(t => t.Checks[0].Votes!.Count == 3 && t.Checks[0].Status == Waffle.Graders.CheckStatusEnum.Failed), "votes and policy of the run");
            CoreAssert.True(RunFixture.Trials(replay, "code.a").All(t => t.TimedOut && t.Score == 0), "a trial that timed out stays failed");
            CoreAssert.Equal(1.0, RunFixture.Trials(replay, "writing.a")[0].Score, "other trials");
        }

        private static Task UnevenTrialsAsync(CancellationToken token)
        {
            List<CalibrationItem> even = new List<CalibrationItem>
            {
                new CalibrationItem { Confidence = 0.9, Correct = true }, new CalibrationItem { Confidence = 0.3, Correct = false }, new CalibrationItem { Confidence = 0.8, Correct = false }
            };
            // The first item three times at a third of the weight is the same evidence.
            List<CalibrationItem> repeated = new List<CalibrationItem>();
            for (int i = 0; i < 3; i++) repeated.Add(new CalibrationItem { Confidence = 0.9, Correct = true, Weight = 1 / 3.0 });
            repeated.AddRange(even.Skip(1));
            CalibrationMetrics a = CalibrationMath.Compute(even);
            CalibrationMetrics b = CalibrationMath.Compute(repeated);
            foreach (KeyValuePair<string, double?[]> m in new Dictionary<string, double?[]>
            {
                { "accuracy", new[] { a.Accuracy, b.Accuracy } }, { "brier", new[] { a.Brier, b.Brier } }, { "skill", new[] { a.BrierSkill, b.BrierSkill } }, { "ece", new[] { a.Ece, b.Ece } },
                { "overconfidence", new[] { a.OverconfidenceRate, b.OverconfidenceRate } }, { "auroc", new[] { a.Auroc, b.Auroc } }
            })
                CoreAssert.True(m.Value[0] != null && Math.Abs(m.Value[0]!.Value - m.Value[1]!.Value) < 1e-12, m.Key + ": " + m.Value[0] + " and " + m.Value[1]);
            CoreAssert.True(new CalibrationItem { Weight = -1 }.Weight == 0, "weights are clamped");

            // The scorer: repeating the trials of one case changes nothing.
            double once = Brier(1, 1) ?? Double.NaN;
            CoreAssert.True(Math.Abs(once - Brier(4, 1)!.Value) < 1e-12, "four trials of one case weigh as much as one: " + once + " and " + Brier(4, 1));
            CoreAssert.True(Math.Abs(once - Brier(3, 3)!.Value) < 1e-12, "even trials");
            return Task.CompletedTask;
        }

        private static double? Brier(int sureTrials, int unsureTrials)
        {
            ScoringInput input = new ScoringInput();
            input.Settings.BootstrapResamples = 100;
            input.Cases.Add(Answered("c1", sureTrials, 0.9, true));
            input.Cases.Add(Answered("c2", unsureTrials, 0.7, false));
            return ReportScorer.Score(input).Dimensions.Single().SubDimensions.Single().Calibration!.Brier;
        }

        private static CaseResult Answered(string id, int trials, double confidence, bool right)
        {
            CaseResult c = new CaseResult { CaseId = id, Template = "calibration.t", Dimension = "calibration", SubDimension = "calibration.s", Status = "graded" };
            for (int i = 1; i <= trials; i++)
            {
                TrialResult t = new TrialResult { Trial = i, Status = TrialStatusEnum.Graded, Score = right ? 1 : 0 };
                t.Checks.Add(new Waffle.Graders.CheckResult { Id = "answer", Required = true, Answered = true, Confidence = confidence, Status = right ? Waffle.Graders.CheckStatusEnum.Passed : Waffle.Graders.CheckStatusEnum.Failed });
                c.Trials.Add(t);
            }
            return c;
        }

        private static Task GuardsAsync(CancellationToken token)
        {
            CoreAssert.Throws<ArgumentException>(() => new SettingDifference { Step = " " }, "blank step");
            CoreAssert.Throws<ArgumentNullException>(() => new SettingDifference { Setting = null! }, "null setting");
            CoreAssert.Throws<ArgumentException>(() => new ResolvedSettingInfo { Origin = "" }, "blank origin");
            CoreAssert.Equal(0, new ComparisonReport { SettingDifferences = null! }.SettingDifferences.Count, "null becomes empty");
            CoreAssert.Throws<ArgumentNullException>(() => ConfigurationHash.ResumeLines(null!), "null report");
            return Task.CompletedTask;
        }
    }
}
