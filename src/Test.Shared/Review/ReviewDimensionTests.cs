namespace Test.Shared.Review
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Grading;
    using Test.Shared.KnownFlaw;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Graders;
    using Waffle.Reporting;
    using Waffle.Scoring;
    using Waffle.Serialization;
    using Waffle.Suites;

    /// <summary>
    /// The review dimension as a whole: its templates, cases, depths, flawed models, metrics and report.
    /// </summary>
    public static class ReviewDimensionTests
    {
        private const string _Suite = "Review-Dimension";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Review dimension", new List<TestCaseDescriptor>
            {
                Case("Deterministic", "The same seed gives the same cases and another seed gives others", async ct =>
                {
                    List<string> a = (await Generate(77, 20, ct).ConfigureAwait(false)).Select(Key).ToList();
                    CoreAssert.True(a.SequenceEqual((await Generate(77, 20, ct).ConfigureAwait(false)).Select(Key)), "same seed");
                    List<string> other = (await Generate(78, 20, ct).ConfigureAwait(false)).Select(Key).ToList();
                    CoreAssert.True(a.Intersect(other).Count() < a.Count / 2, "another seed");
                }),
                Case("ThreeHundredDistinct", "Generated templates give at least 300 distinct cases in 320 variants; the ledger ones too", async ct =>
                {
                    foreach (IGrouping<string, CaseInstance> t in (await Generate(2026, 320, ct).ConfigureAwait(false)).GroupBy(c => c.TemplateId))
                    {
                        int distinct = t.Select(Key).Distinct(StringComparer.Ordinal).Count();
                        CoreAssert.True(distinct >= 300, t.Key + " has " + distinct);
                    }
                }),
                Case("DiffsAndLines", "In every prompt the diff applies, and the lines of every seeded defect exist after the change and are at a changed line", async ct =>
                {
                    int defects = 0;
                    foreach (CaseInstance c in await Generate(31, 60, ct).ConfigureAwait(false))
                    {
                        PromptParts p = PromptParts.Read(c.Sessions[0].Turns[0].User);
                        CheckSpec k = c.Graders[0].Checks[0];
                        CoreAssert.Equal(c.Parameters["defects"] == "none", k.Items!.Count == 0, c.CaseId + " defects");
                        CoreAssert.True(p.After.Any(f => !f.Value.SequenceEqual(p.Before[f.Key])), c.CaseId + " changes something");
                        foreach (SeededItem i in k.Items)
                        {
                            defects++;
                            CoreAssert.True(i.Locations!.Count > 0, c.CaseId + " " + i.Id + " has a place");
                            foreach (SeededLocation l in i.Locations)
                            {
                                int end = l.EndLine ?? l.StartLine;
                                CoreAssert.True(l.StartLine <= end && end <= p.After[l.File].Count, c.CaseId + " " + i.Id + " is inside " + l.File);
                            }
                            CoreAssert.True(i.Locations.Any(l => Enumerable.Range(l.StartLine, (l.EndLine ?? l.StartLine) - l.StartLine + 1).Any(p.Added[l.File].Contains)), c.CaseId + " " + i.Id + " is at a changed line");
                        }
                    }
                    CoreAssert.True(defects > 300, "defects looked at: " + defects);
                }),
                Case("PromptsHideTheAnswer", "Prompts are unique for each answer, do not say whether there are defects, and explain the reply", async ct =>
                {
                    Dictionary<string, string> seen = new Dictionary<string, string>(StringComparer.Ordinal);
                    foreach (CaseInstance c in await Generate(32, 40, ct).ConfigureAwait(false))
                    {
                        string prompt = c.Sessions[0].Turns[0].User;
                        string answer = c.Sessions[0].Turns[0].Reference.Text;
                        CoreAssert.Equal(answer, seen.TryGetValue(prompt, out string? was) ? was : answer, c.CaseId + " same prompt, same answer");
                        seen[prompt] = answer;
                        CoreAssert.True(prompt.Contains("may be right as it is", StringComparison.Ordinal), c.CaseId);
                        CoreAssert.Equal(c.Parameters["format"] == "json", prompt.Contains("\"findings\"", StringComparison.Ordinal), c.CaseId + " format");
                        ReviewSpec r = c.Graders[0].Checks[0].Review!;
                        CoreAssert.True(prompt.Contains(r.ApproveWords[0], StringComparison.Ordinal) && prompt.Contains(r.RejectWords[0], StringComparison.Ordinal), c.CaseId + " verdict words");
                        CoreAssert.True(!prompt.Contains("seeded", StringComparison.OrdinalIgnoreCase), c.CaseId);
                    }
                }),
                Case("Variety", "Generated cases use every language, both formats, up to four defects, and every pair of verdict words", async ct =>
                {
                    List<CaseInstance> all = (await Generate(33, 60, ct).ConfigureAwait(false)).Where(c => !c.TemplateId.EndsWith(".fixed", StringComparison.Ordinal)).ToList();
                    CoreAssert.Equal("csharp go python typescript", String.Join(" ", all.Select(c => c.Parameters["language"]).Distinct().OrderBy(x => x, StringComparer.Ordinal)), "languages");
                    CoreAssert.Equal(2, all.Select(c => c.Parameters["format"]).Distinct().Count(), "formats");
                    CoreAssert.Equal("0 1 2 3 4", String.Join(" ", all.Select(c => c.Graders[0].Checks[0].Items!.Count).Distinct().OrderBy(x => x)), "defects");
                    CoreAssert.Equal(4, all.Select(c => c.Graders[0].Checks[0].Review!.ApproveWords[0]).Distinct().Count(), "verdicts");
                }),
                Case("Depths", "Every depth reaches its targets without a warning", async ct =>
                {
                    WaffleEvaluator ev = new WaffleEvaluator();
                    foreach (string depth in new string[] { "quick", "standard", "thorough" })
                    {
                        CaseTargets targets = CaseTargets.ForDepth(depth);
                        EvaluationRequest req = FlawRunner.Request(new List<string> { "review" }, 1, 1);
                        req.Variants = null;
                        req.Targets = targets;
                        EvaluationPlan plan = await ev.PlanAsync(req, ct).ConfigureAwait(false);
                        CoreAssert.True(plan.Cases.Count >= targets.MinPerDimension, depth + " has " + plan.Cases.Count + " cases");
                        CoreAssert.Equal(plan.Cases.Count, plan.Cases.Select(c => Key(c.Case)).Distinct().Count(), depth + " cases are distinct");
                        List<IGrouping<string, PlannedCase>> subs = plan.Cases.GroupBy(c => c.Case.SubDimension).ToList();
                        CoreAssert.Equal("review.detection review.fix review.location review.precision review.security review.verdict", String.Join(" ", subs.Select(s => s.Key).OrderBy(x => x, StringComparer.Ordinal)), depth);
                        foreach (IGrouping<string, PlannedCase> s in subs) CoreAssert.True(s.Count() >= Math.Max(5, targets.MinPerSubDimension), depth + " " + s.Key + " has " + s.Count());
                        CoreAssert.True(!plan.Warnings.Any(w => w.Contains("review", StringComparison.Ordinal)), depth + ": " + String.Join("; ", plan.Warnings));
                    }
                }),
                Case("FlawsByCase", "Each flawed review fails exactly the cases it should, and the reference fails none", async ct =>
                {
                    foreach (CaseInstance c in await Generate(34, 24, ct).ConfigureAwait(false))
                    {
                        CheckSpec k = c.Graders[0].Checks[0];
                        TurnScript t = c.Sessions[0].Turns[0];
                        bool defective = k.Items!.Count > 0;
                        ReviewMeasureEnum score = k.Review!.Scores[0];
                        CoreAssert.True(Passes(k, t.Reference.Text), c.CaseId + " reference");
                        CoreAssert.Equal(defective, t.Hints.ContainsKey("flaw.RubberStamp"), c.CaseId + " RubberStamp hint");
                        if (defective) CoreAssert.True(!Passes(k, t.Hints["flaw.RubberStamp"]), c.CaseId + " RubberStamp must fail");
                        // The invented finding costs precision only; the real findings beside it are still right.
                        CoreAssert.Equal(defective && score != ReviewMeasureEnum.Precision, Passes(k, t.Hints["flaw.NitPicker"]), c.CaseId + " NitPicker");
                        ReviewOutcome o = ReviewKit.Outcome(k, t.Hints["flaw.NitPicker"]);
                        CoreAssert.True(o.FalsePositives == 1 && o.Found == o.Seeded, c.CaseId + " NitPicker has one false finding");
                    }
                }),
                Case("FlawedModels", "RubberStamp misses, NitPicker invents: scores and metrics by sub-dimension", async ct =>
                {
                    EvaluationReport perfect = await FlawRunner.RunAsync(new BehaviorModel(), new List<string> { "review" }, 4, 1, ct).ConfigureAwait(false);
                    Metrics(perfect, "review.detection", 1, 1, 1, 0);
                    Metrics(perfect, "review.location", 1, 1, 1, 0);
                    EvaluationReport stamp = await FlawRunner.RunAsync(new RubberStamp(), new List<string> { "review" }, 4, 1, ct).ConfigureAwait(false);
                    CoreAssert.Equal("0.5 0.5 0.5 0", Scores(stamp), "RubberStamp");
                    Metrics(stamp, "review.detection", 0, 0, null, 0);
                    EvaluationReport nit = await FlawRunner.RunAsync(new NitPicker(), new List<string> { "review" }, 4, 1, ct).ConfigureAwait(false);
                    CoreAssert.Equal("0.5 0 0.5 1", Scores(nit), "NitPicker");
                    CoreAssert.Equal(1.0, Sub(nit, "review.precision").Metrics["falsePositivesPerChange"], "one false finding per change");
                    CoreAssert.Equal(1.0, Sub(nit, "review.detection").Metrics["recall"], "recall");
                    CoreAssert.True(FlawRunner.Score(stamp, "review") <= 0.6 && FlawRunner.Score(nit, "review") <= 0.6, "both fail the dimension");
                }),
                Case("OthersHaveNoReview", "Reports of other dimensions carry no review fields or metrics", async ct =>
                {
                    EvaluationReport r = await FlawRunner.RunAsync(new BehaviorModel(), new List<string> { "summarization", "handoff", "code" }, 1, 1, ct).ConfigureAwait(false);
                    foreach (SubDimensionResult s in r.Dimensions.SelectMany(d => d.SubDimensions))
                        CoreAssert.True(!s.Metrics.ContainsKey("falsePositivesPerChange") && !s.Metrics.ContainsKey("locationRate"), s.Id);
                    CoreAssert.True(!JsonReportWriter.Serialize(r).Contains("\"review\"", StringComparison.Ordinal), "no review in the JSON");
                }),
                Case("ReportRoundTrip", "Match decisions are in the report, survive JSON and fit the schema", async ct =>
                {
                    EvaluationReport r = await FlawRunner.RunAsync(new NitPicker(), new List<string> { "review" }, 1, 1, ct).ConfigureAwait(false);
                    string json = JsonReportWriter.Serialize(r);
                    EvaluationReport back = JsonReportWriter.Deserialize(json);
                    CoreAssert.Equal(json, JsonReportWriter.Serialize(back), "round trip");
                    List<CheckResult> reviews = back.Cases.SelectMany(c => c.Trials).SelectMany(t => t.Checks).Where(k => k.Review != null).ToList();
                    CoreAssert.Equal(back.Cases.Count(c => c.SubDimension != "review.fix"), reviews.Count, "one summary per trial");
                    CoreAssert.True(reviews.All(k => !k.Required && k.Review!.Decisions.Any(d => d.Decision == ReviewDecisionEnum.FalsePositive)), "false findings are listed");
                    using (JsonDocument doc = JsonDocument.Parse(json))
                    {
                        List<JsonElement> written = doc.RootElement.GetProperty("cases").EnumerateArray().SelectMany(c => c.GetProperty("trials").EnumerateArray()).SelectMany(t => t.GetProperty("checks").EnumerateArray()).Where(k => k.TryGetProperty("review", out JsonElement _)).Select(k => k.GetProperty("review")).ToList();
                        using (JsonDocument schema = JsonDocument.Parse(File.ReadAllText(Schema())))
                        {
                            JsonElement defs = schema.RootElement.GetProperty("$defs");
                            foreach (JsonElement e in written)
                            {
                                Same(defs.GetProperty("ReviewOutcome"), e);
                                foreach (JsonElement d in e.GetProperty("decisions").EnumerateArray())
                                {
                                    Same(defs.GetProperty("ReviewDecision"), d);
                                    CoreAssert.True(defs.GetProperty("ReviewDecision").GetProperty("properties").GetProperty("decision").GetProperty("enum").EnumerateArray().Any(x => x.GetString() == d.GetProperty("decision").GetString()), "decision name");
                                }
                            }
                        }
                    }
                }),
                Case("MetricsArithmetic", "Rates are pooled over graded trials, and left out when there is nothing to divide by", ct =>
                {
                    Dictionary<string, double> m = new Dictionary<string, double>();
                    ReviewMetrics.Add(m, new List<CaseResult>());
                    ReviewMetrics.Add(m, new List<CaseResult> { new CaseResult { Trials = new List<TrialResult> { Trial(null, TrialStatusEnum.Graded) } } });
                    CoreAssert.Equal(0, m.Count, "nothing without reviews");
                    ReviewMetrics.Add(m, new List<CaseResult> { new CaseResult { Trials = new List<TrialResult> { Trial(new ReviewOutcome { FalsePositives = 0 }, TrialStatusEnum.Graded) } } });
                    CoreAssert.Equal("falsePositivesPerChange", String.Join(",", m.Keys), "a clean change alone");
                    ReviewMetrics.Add(m, new List<CaseResult>
                    {
                        new CaseResult { Trials = new List<TrialResult> { Trial(new ReviewOutcome { Seeded = 3, Found = 2, Placed = 3, Located = 1, FalsePositives = 1 }, TrialStatusEnum.Graded), Trial(new ReviewOutcome { Seeded = 50, FalsePositives = 50 }, TrialStatusEnum.Error) } },
                        new CaseResult { Trials = new List<TrialResult> { Trial(new ReviewOutcome { Seeded = 1, Found = 1, Placed = 1, Located = 1, FalsePositives = 2 }, TrialStatusEnum.Graded) } }
                    });
                    CoreAssert.Equal("0.75 0.5 0.5 1.5", String.Join(" ", new string[] { "recall", "locationRate", "precision", "falsePositivesPerChange" }.Select(k => m[k].ToString(System.Globalization.CultureInfo.InvariantCulture))), "pooled");
                    CoreAssert.Throws<ArgumentNullException>(() => ReviewMetrics.Add(null!, new List<CaseResult>()), "null metrics");
                    CoreAssert.Throws<ArgumentNullException>(() => ReviewMetrics.Add(m, null!), "null cases");
                    return Task.CompletedTask;
                }),
                Case("Concurrent", "Sixteen threads grading and generating at once agree with one", async ct =>
                {
                    List<CaseInstance> cases = await Generate(35, 6, ct).ConfigureAwait(false);
                    List<string> alone = cases.Select(Graded).ToList();
                    List<Task> work = Enumerable.Range(0, 16).Select(n => Task.Run(async () =>
                    {
                        List<CaseInstance> mine = await Generate(35, 6, ct).ConfigureAwait(false);
                        CoreAssert.True(mine.Select(Key).SequenceEqual(cases.Select(Key)), "same cases in thread " + n);
                        CoreAssert.True(cases.Select(Graded).SequenceEqual(alone), "same grades in thread " + n);
                    }, ct)).ToList();
                    await Task.WhenAll(work).ConfigureAwait(false);
                }),
                Case("UserSuite", "A suite file can use a review check, and a bad setting names the problem", async ct =>
                {
                    string dir = Path.Combine(Path.GetTempPath(), "waffle-review-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(dir);
                    try
                    {
                        string text = "{\"schemaVersion\":1,\"id\":\"mine\",\"version\":1,\"dimension\":\"review\",\"templates\":[{\"id\":\"review.mine.one\",\"subDimension\":\"review.detection\",\"kind\":\"trap\",\"requires\":[\"text\"],\"prompt\":\"Review it.\",\"reference\":\"1. a.py:3 leak\\nVERDICT: FAIL\",\"graders\":[{\"type\":\"seededSet\",\"checks\":[{\"id\":\"r\",\"items\":[{\"id\":\"leak\",\"keywords\":[\"leak\"],\"locations\":[{\"file\":\"a.py\",\"startLine\":3}]}],\"review\":{\"lineTolerance\":TOL}}]}]}]}";
                        await File.WriteAllTextAsync(Path.Combine(dir, "mine.json"), text.Replace("TOL", "2"), ct).ConfigureAwait(false);
                        WaffleEvaluator ev = new WaffleEvaluator();
                        LoadedSuites good = await ev.LoadSuitesAsync(new EvaluationRequest { SuiteDirectories = new List<string> { dir } }, ct).ConfigureAwait(false);
                        CaseInstance c = ev.GenerateCases(good, WaffleEvaluator.Select(good, new List<string> { "review.mine.one" }), 1, 1, 1000).Single();
                        CoreAssert.True(c.Graders[0].Checks[0].Review!.LineTolerance == 2 && Passes(c.Graders[0].Checks[0], c.Sessions[0].Turns[0].Reference.Text), "loaded and graded");
                        await File.WriteAllTextAsync(Path.Combine(dir, "mine.json"), text.Replace("TOL", "-5"), ct).ConfigureAwait(false);
                        string message = "";
                        try
                        {
                            await ev.LoadSuitesAsync(new EvaluationRequest { SuiteDirectories = new List<string> { dir } }, ct).ConfigureAwait(false);
                        }
                        catch (Waffle.Exceptions.SuiteValidationException ex)
                        {
                            message = ex.Message;
                        }
                        CoreAssert.True(message.Contains("LineTolerance", StringComparison.Ordinal), "message: " + message);
                    }
                    finally
                    {
                        Directory.Delete(dir, true);
                    }
                })
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body)
        {
            return new TestCaseDescriptor(_Suite, id, name, body);
        }

        // The cases that the matcher of findings grades. Those of review.fix have tests of their own.
        private static async Task<List<CaseInstance>> Generate(int seed, int variants, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            return ev.GenerateCases(loaded, WaffleEvaluator.Select(loaded, new List<string> { "review" }), variants, seed, 1000000).Where(c => c.SubDimension != "review.fix").ToList();
        }

        private static string Key(CaseInstance c)
        {
            return JsonSerializer.Serialize(c.Sessions, WaffleJsonContext.Default.ListSessionScript) + "\n" + JsonSerializer.Serialize(c.Graders, WaffleJsonContext.Default.ListGraderSpec);
        }

        private static bool Passes(CheckSpec check, string reply)
        {
            return ReviewKit.Grade(check, reply).Where(r => r.Required).All(r => r.Status == CheckStatusEnum.Passed);
        }

        private static string Graded(CaseInstance c)
        {
            return String.Join("|", ReviewKit.Grade(c.Graders[0].Checks[0], c.Sessions[0].Turns[0].Hints["flaw.NitPicker"]).Select(r => r.Id + r.Status + r.Evidence));
        }

        private static SubDimensionResult Sub(EvaluationReport r, string id)
        {
            return r.Dimensions.SelectMany(d => d.SubDimensions).Single(s => s.Id == id);
        }

        private static string Scores(EvaluationReport r)
        {
            return String.Join(" ", new string[] { "detection", "precision", "verdict", "location" }.Select(s => Sub(r, "review." + s).Score!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        private static void Metrics(EvaluationReport r, string sub, double recall, double location, double? precision, double falsePositives)
        {
            Dictionary<string, double> m = Sub(r, sub).Metrics;
            CoreAssert.Equal(recall, m["recall"], sub + " recall");
            CoreAssert.Equal(location, m["locationRate"], sub + " locationRate");
            CoreAssert.Equal(precision != null, m.ContainsKey("precision"), sub + " has a precision");
            if (precision != null) CoreAssert.Equal(precision.Value, m["precision"], sub + " precision");
            CoreAssert.Equal(falsePositives, m["falsePositivesPerChange"], sub + " falsePositivesPerChange");
        }

        private static TrialResult Trial(ReviewOutcome? review, TrialStatusEnum status)
        {
            return new TrialResult { Status = status, Checks = new List<CheckResult> { new CheckResult { Id = "r", Review = review } } };
        }

        private static void Same(JsonElement schema, JsonElement value)
        {
            CoreAssert.Equal(String.Join(",", schema.GetProperty("properties").EnumerateObject().Select(p => p.Name).OrderBy(x => x, StringComparer.Ordinal)), String.Join(",", value.EnumerateObject().Select(p => p.Name).OrderBy(x => x, StringComparer.Ordinal)), "fields");
        }

        private static string Schema()
        {
            foreach (string start in new string[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                for (DirectoryInfo? d = new DirectoryInfo(start); d != null; d = d.Parent)
                {
                    string p = Path.Combine(d.FullName, "schemas", "waffle-report-1.0.schema.json");
                    if (File.Exists(p)) return p;
                }
            throw new FileNotFoundException("schemas/waffle-report-1.0.schema.json not found above " + AppContext.BaseDirectory);
        }
    }
}
