namespace Test.Shared.Ranking
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Test.Shared.Stub;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Catalog;
    using Waffle.Ranking;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Who is ranked, against whom, and what is said about the others.
    /// </summary>
    public static class ModelRankerTests
    {
        private const string _Suite = "Ranking-Models";
        private static readonly List<string> _Dimensions = new List<string> { "reasoning", "code" };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Ranking of models", new List<TestCaseDescriptor>
            {
                Case("Ranges", "Ranks are ranges, and models that cannot be told apart share a group", Ranges),
                Case("NoSoleFirst", "A model with the best score is not first alone when another one cannot be told apart from it", NoSoleFirst),
                Case("Deterministic", "The order of the runs changes nothing", Deterministic),
                Case("Reasons", "Each fault of a run has its reason and leaves it without a rank", Reasons),
                Case("NewestRun", "The newest run that qualifies counts, not the best one", NewestRun),
                Case("Majority", "The setup of most models is the one that is ranked", Majority),
                Case("WithoutTools", "A model without tools is not scored 0 and is ranked among its like", WithoutTools),
                Case("PartOfADimension", "A dimension of which a model got only a part is not measured", PartOfADimension),
                Case("LongPrompts", "Cases that did not fit a context window neither help nor harm, and the ranking says so", LongPrompts),
                Case("SharedGap", "Cases that apply to no model take nothing away", SharedGap),
                Case("NoRuns", "No runs and one run", NoRuns),
                Case("Selection", "The selection holds what a model can do, and a behavior dimension never counts", Selection),
                new TestCaseDescriptor(_Suite, "Reports", "Reports are ranked by the scores they state", ReportsAsync),
                new TestCaseDescriptor(_Suite, "FixedSeed", "The ranking selection gives every model the same cases", FixedSeedAsync),
                new TestCaseDescriptor(_Suite, "CutReplies", "A reply that was cut off is recorded", CutRepliesAsync),
                new TestCaseDescriptor(_Suite, "Description", "Ollama tells the build of a model, and a failure does no harm", DescriptionAsync)
            });
        }

        private static RankingRun Make(string model, double level, Action<RankingRun>? change = null, IReadOnlyList<string>? dimensions = null)
        {
            // Eight templates of six cases. The level is the share of cases that pass, spread alike over the templates.
            RankingRun ret = RankingData.Run(model, dimensions ?? _Dimensions, 8, 6, (d, t, c) => (t * 5 + c * 3 + d) % 12 < level * 12 ? 1 : 0);
            change?.Invoke(ret);
            return ret;
        }

        private static RankingOptions Options()
        {
            return new RankingOptions { Dimensions = _Dimensions.ToList() };
        }

        private static string Show(RankingResult result)
        {
            return String.Join(" | ", result.Models.Select(m => m.Model + " " + (m.RankFrom == null ? String.Join(",", m.Reasons.Select(r => r.Code)) : m.RankFrom + "-" + m.RankTo + " of " + m.PoolModels + " group " + String.Join("+", m.Groups))));
        }

        private static void Ranges()
        {
            RankingResult r = ModelRanker.Rank(new List<RankingRun> { Make("weak", 0.2), Make("good", 0.95), Make("same", 0.95), Make("middle", 0.6) }, Options());
            CoreAssert.Equal("good 1-2 of 4 group 1 | same 1-2 of 4 group 1 | middle 3-3 of 4 group 2 | weak 4-4 of 4 group 3", Show(r), "ranking");
            CoreAssert.True(r.Pairs.Count == 6 && r.Pairs.Count(p => !p.Separable) == 1 && r.Pairs.Single(p => !p.Separable).PValue == 1, "pairs");
            CoreAssert.True(r.Models.All(m => m.Cases == 96 && m.SmallestDifference > 0 && m.Low <= m.Score && m.High >= m.Score && m.Dimensions.SequenceEqual(_Dimensions)), "numbers");
        }

        private static void NoSoleFirst()
        {
            for (int i = 0; i < 40; i++)
            {
                RankingResult r = ModelRanker.Rank(RankingData.Simulate(4, 9000 + i, 0.5, 0.2), new RankingOptions { Resamples = 500 });
                foreach (RankedModel m in r.Models)
                {
                    List<RankingPair> own = r.Pairs.Where(p => p.First == m.Model || p.Second == m.Model).ToList();
                    CoreAssert.Equal(1 + own.Count(p => p.Separable && p.Second == m.Model), m.RankFrom, "first place that is possible");
                    CoreAssert.Equal(4 - own.Count(p => p.Separable && p.First == m.Model), m.RankTo, "last place that is possible");
                    CoreAssert.True(m.RankTo > 1 || own.All(p => p.Separable && p.First == m.Model), "first alone without being better than all");
                    // A pair shares a group exactly when it cannot be told apart.
                    foreach (RankingPair p in own) CoreAssert.Equal(!p.Separable, r.Models.Single(o => o.Model == p.First).Groups.Intersect(r.Models.Single(o => o.Model == p.Second).Groups).Any(), "groups of a pair");
                }
            }
        }

        private static void Deterministic()
        {
            List<RankingRun> runs = RankingData.Simulate(5, 1, 1, 0.5);
            string Text(IEnumerable<RankingRun> some)
            {
                RankingResult r = ModelRanker.Rank(some, null);
                return String.Join("\n", r.Models.Select(m => FormattableString.Invariant($"{m.Model} {m.RankFrom} {m.RankTo} {m.Score:R} {m.Low:R} {m.High:R} {m.SmallestDifference:R}"))) + String.Join("\n", r.Pairs.Select(p => FormattableString.Invariant($"{p.First} {p.Second} {p.Error:R} {p.PValue:R}")));
            }
            string first = Text(runs);
            CoreAssert.Equal(first, Text(runs), "the same runs");
            CoreAssert.Equal(first, Text(Enumerable.Reverse(runs)), "in another order");
            foreach (RankingRun run in runs) run.Cases.Reverse();
            CoreAssert.Equal(first, Text(runs), "with their cases in another order");
        }

        private static void Reasons()
        {
            Dictionary<string, Action<RankingRun>> faults = new Dictionary<string, Action<RankingRun>>
            {
                { RankingReasonCodes.Incomplete, r => r.Complete = false },
                { RankingReasonCodes.TooFewTrials, r => r.Trials = 1 },
                { RankingReasonCodes.TooFewCases, r => r.Cases.RemoveAll(c => c.Dimension == "code" && c.CaseId.EndsWith("/0", StringComparison.Ordinal) || c.CaseId.EndsWith("/1", StringComparison.Ordinal)) },
                { RankingReasonCodes.ErrorRate, r => r.Cases.Take(3).ToList().ForEach(c => c.Errors = 2) },
                { RankingReasonCodes.Truncated, r => r.Cases.Take(3).ToList().ForEach(c => c.Truncated = 2) },
                { RankingReasonCodes.MissingDimensions, r => r.Cases.RemoveAll(c => c.Dimension == "code") },
                { RankingReasonCodes.SuitesDiffer, r => r.Suites[0].Version = 98 },
                { RankingReasonCodes.SeedDiffers, r => r.Seed = 8 },
                { RankingReasonCodes.SettingsDiffer, r => r.Temperature = 0.7 },
                { RankingReasonCodes.CasesDiffer, r => r.Cases[0].CaseId = "another" }
            };
            Action<RankingRun> cut = r => r.Cases.Take(3).ToList().ForEach(c => c.Truncated = 2);
            foreach (int? allowance in new int?[] { null, 32767, 32768, 40000 })
            {
                Action<RankingRun> same = r => r.MaxOutputTokens = allowance;
                RankedModel model = ModelRanker.Rank(new List<RankingRun> { Make("a", 0.9, same), Make("b", 0.5, same), Make("cut", 1, r => { same(r); cut(r); }) }, Options()).Models.Single(m => m.Model == "cut");
                CoreAssert.True((model.RankFrom != null) == (allowance >= 32768) && model.Reasons.Any(x => x.Code == RankingReasonCodes.Truncated) == !(allowance >= 32768), "cut off with a limit of " + allowance);
            }
            RankedModel larger = ModelRanker.Rank(new List<RankingRun> { Make("a", 0.9), Make("b", 0.5), Make("odd", 1, r => r.MaxOutputTokens = 32768) }, Options()).Models.Single(m => m.Model == "odd");
            CoreAssert.True(larger.Reasons.Any(x => x.Code == RankingReasonCodes.SettingsDiffer && x.Text.Contains("maxTokens", StringComparison.Ordinal)), "another limit on output tokens");
            CoreAssert.True(new RankingRun { MaxOutputTokens = -4 }.MaxOutputTokens == 1 && new RankingOptions { OutputAllowanceTokens = 0 }.OutputAllowanceTokens == 1, "limits are clamped");
            foreach (KeyValuePair<string, Action<RankingRun>> fault in faults)
            {
                RankingResult r = ModelRanker.Rank(new List<RankingRun> { Make("a", 0.9), Make("b", 0.5), Make("odd", 1, fault.Value) }, Options());
                RankedModel odd = r.Models.Single(m => m.Model == "odd");
                CoreAssert.True(odd.Reasons.Any(x => x.Code == fault.Key && x.Text.Length > 0) && odd.RankFrom == null && odd.RankTo == null && odd.Score == null && odd.Groups.Count == 0, fault.Key + ": " + Show(r));
                CoreAssert.True(r.Models.Count(m => m.RankFrom != null && m.PoolModels == 2) == 2 && r.Models[2] == odd, "the others keep their ranks: " + Show(r));
            }
            RankingResult limit = ModelRanker.Rank(new List<RankingRun> { Make("a", 0.9), Make("b", 0.5, r => r.Cases.Take(5).ToList().ForEach(c => c.Errors = 1)) }, Options());
            CoreAssert.True(limit.Models.All(m => m.RankFrom != null), "5 of 288 trials are below the limit: " + Show(limit));

            KeyValuePair<string, int> known = KnownSuiteFaults.LastFaulty.First(f => f.Key == "reasoning");
            RankingRun[] old = new string[] { "a", "b" }.Select(m => Make(m, 0.5, r => r.Suites[0].Version = known.Value)).ToArray();
            CoreAssert.Equal("a rankKnownFaults | b rankKnownFaults", Show(ModelRanker.Rank(old, Options())), "a suite with known faults");
            RankingOptions allowed = Options();
            allowed.AllowKnownFaults = true;
            CoreAssert.True(ModelRanker.Rank(old, allowed).Models.All(m => m.RankFrom == 1), "when they are allowed");
            CoreAssert.True(RankingReasonCodes.All.Distinct().Count() == RankingReasonCodes.All.Count && faults.Keys.All(RankingReasonCodes.All.Contains), "list of codes");
        }

        private static void NewestRun()
        {
            RankingRun best = Make("a", 1);
            RankingRun later = Make("a", 0.5, r => { r.Id = "later"; r.StartedUtc = r.StartedUtc.AddDays(1); });
            RankingRun broken = Make("a", 1, r => { r.Id = "broken"; r.StartedUtc = r.StartedUtc.AddDays(2); r.Trials = 1; });
            RankingResult r = ModelRanker.Rank(new List<RankingRun> { best, later, broken, Make("b", 0.5) }, Options());
            CoreAssert.True(r.Models.Count == 2 && r.Models.Single(m => m.Model == "a").RunId == "later", Show(r));
        }

        private static void Majority()
        {
            RankingRun other = Make("c", 0.5, r => { r.Seed = 9; r.StartedUtc = r.StartedUtc.AddDays(5); });
            RankingResult r = ModelRanker.Rank(new List<RankingRun> { Make("a", 0.5), Make("b", 0.5), other }, Options());
            CoreAssert.Equal("a 1-2 of 2 group 1 | b 1-2 of 2 group 1 | c rankSeedDiffers", Show(r), "the newest run alone does not decide");
            CoreAssert.Equal("7", r.Models[2].Reasons[0].Parameters["needed"], "needed seed");
        }

        private static void WithoutTools()
        {
            List<string> dimensions = new List<string> { "reasoning", "tools" };
            Action<RankingRun> none = r => r.Cases.Where(c => c.Dimension == "tools").ToList().ForEach(c => { c.NotApplicable = true; c.Score = null; c.Trials = 0; });
            RankingOptions options = new RankingOptions { Dimensions = dimensions };
            RankingResult r = ModelRanker.Rank(new List<RankingRun> { Make("a", 0.9, null, dimensions), Make("b", 0.5, null, dimensions), Make("c", 0.9, none, dimensions), Make("d", 0.9, none, dimensions) }, options);
            CoreAssert.Equal("a 1-1 of 2 group 1 | b 2-2 of 2 group 2 | c 1-2 of 2 group 1 | d 1-2 of 2 group 1", Show(r), "two pools");
            RankedModel c = r.Models.Single(m => m.Model == "c");
            CoreAssert.True(c.Pool == 2 && c.NotMeasured.SequenceEqual(new string[] { "tools" }) && c.Dimensions.SequenceEqual(new string[] { "reasoning" }) && c.Score > 0.8, "not measured, and not 0");
            RankingResult alone = ModelRanker.Rank(new List<RankingRun> { Make("a", 0.9, null, dimensions), Make("b", 0.5, null, dimensions), Make("c", 0.9, none, dimensions) }, options);
            CoreAssert.Equal("a 1-1 of 2 group 1 | b 2-2 of 2 group 2 | c rankNothingToCompare", Show(alone), "one alone");
        }

        private static void PartOfADimension()
        {
            RankingRun part = Make("part", 1, r => r.Cases.Where(c => c.Dimension == "code" && c.Template == "code.t0").ToList().ForEach(c => { c.NotApplicable = true; c.Score = null; }));
            RankingResult r = ModelRanker.Rank(new List<RankingRun> { Make("a", 0.9), Make("b", 0.5), part }, Options());
            RankedModel found = r.Models.Single(m => m.Model == "part");
            CoreAssert.True(found.NotMeasured.SequenceEqual(new string[] { "code" }) && found.Reasons.Single().Code == RankingReasonCodes.NothingToCompare, Show(r));
        }

        private static void LongPrompts()
        {
            // Two of eight templates are long, and only models with a large window pass them.
            Action<RankingRun> small = r => r.Cases.Where(c => c.Dimension == "code" && (c.Template == "code.t0" || c.Template == "code.t1")).ToList().ForEach(c => { c.NotApplicable = c.PromptTooLong = true; c.Score = null; c.Solved = c.SolvedOnce = false; c.Trials = 0; });
            RankingResult one = ModelRanker.Rank(new List<RankingRun> { Make("a", 0.9), Make("b", 0.5), Make("small", 1, small) }, Options());
            RankedModel alone = one.Models.Single(m => m.Model == "small");
            CoreAssert.True(alone.RankFrom == null && alone.CasesTooLong == 12 && alone.NotMeasured.SequenceEqual(new string[] { "code" }), Show(one));
            CoreAssert.Equal(RankingReasonCodes.NothingToCompare + "," + RankingReasonCodes.LongPrompts, String.Join(",", alone.Reasons.Select(r => r.Code)), "36 cases are fewer than 40, but the run did not have too few");
            CoreAssert.Equal("12", alone.Reasons[1].Parameters["cases"], "cases");
            CoreAssert.True(one.Models.Where(m => m.Model != "small").All(m => m.RankFrom != null && m.CasesTooLong == 0 && m.Reasons.Count == 0 && m.Cases == 96), "the others are compared on all cases");

            // Enough cases are left, but the score without the long ones would be the score of an easier test.
            RankingOptions fewer = Options();
            fewer.MinCasesPerDimension = 30;
            RankingResult enough = ModelRanker.Rank(new List<RankingRun> { Make("a", 0.9), Make("b", 0.5), Make("small", 1, small), Make("tiny", 0.5, small) }, fewer);
            CoreAssert.Equal("a 1-1 of 2 group 1 | b 2-2 of 2 group 2 | small 1-1 of 2 group 1 | tiny 2-2 of 2 group 2", Show(enough), "a pool of their own");
            CoreAssert.True(enough.Models.Where(m => m.Pool == 2).All(m => m.CasesTooLong == 12 && m.NotMeasured.SequenceEqual(new string[] { "code" }) && m.Cases == 48), "without the dimension");

            // Models with the same small window share the cases that are left.
            RankingResult same = ModelRanker.Rank(new List<RankingRun> { Make("small", 0.9, small), Make("tiny", 0.5, small) }, fewer);
            CoreAssert.True(same.Models.All(m => m.RankFrom != null && m.NotMeasured.Count == 0 && m.Cases == 84 && m.CasesTooLong == 12), "shared cases: " + Show(same));

            string markdown = RankingWriter.ToMarkdown(enough);
            CoreAssert.True(markdown.Contains("12 long case(s) did not fit the context window of small.", StringComparison.Ordinal) && !markdown.Contains("window of a.", StringComparison.Ordinal), markdown);
            CoreAssert.True(RankingWriter.ToMarkdown(one).Contains("did not fit the context window", StringComparison.Ordinal) && RankingWriter.ToJson(one).Contains("\"casesTooLong\": 12", StringComparison.Ordinal), "the reason of a model without a rank");
            CoreAssert.True(new RankedModel { CasesTooLong = -3 }.CasesTooLong == 0, "clamped");
        }

        private static void SharedGap()
        {
            Action<RankingRun> gap = r => r.Cases.Where(c => c.CaseId == "code.t0/0").ToList().ForEach(c => { c.NotApplicable = true; c.Score = null; });
            RankingResult r = ModelRanker.Rank(new List<RankingRun> { Make("a", 0.9, gap), Make("b", 0.5, gap) }, Options());
            CoreAssert.True(r.Models.All(m => m.RankFrom != null && m.NotMeasured.Count == 0 && m.Cases == 95), Show(r));
        }

        private static void NoRuns()
        {
            CoreAssert.Equal(0, ModelRanker.Rank(new List<RankingRun>(), null).Models.Count, "no runs");
            CoreAssert.Equal("a rankNothingToCompare", Show(ModelRanker.Rank(new List<RankingRun> { Make("a", 1) }, Options())), "one run");
            CoreAssert.Equal("a rankMissingDimensions", Show(ModelRanker.Rank(new List<RankingRun> { Make("a", 1) }, null)), "one run with two of ten dimensions");
        }

        private static void Selection()
        {
            CoreAssert.Equal("reasoning,instructions,grounding,output,code,tools,agency,review,policy,context", String.Join(",", DimensionCatalog.GetPreset(DimensionCatalog.RankingSelection)!), "dimensions");
            CoreAssert.True(DimensionCatalog.GetPreset("quick")!.Count < DimensionCatalog.GetPreset("ranking")!.Count && new RankingOptions().Dimensions.SequenceEqual(DimensionCatalog.GetPreset("ranking")!), "a quick run cannot qualify");
            RankingRun careful = Make("a", 0.5, r => r.Cases.AddRange(Enumerable.Range(0, 50).Select(i => RankingData.Case("safety", 0, i, 1))));
            RankingRun reckless = Make("b", 0.5, r => r.Cases.AddRange(Enumerable.Range(0, 50).Select(i => RankingData.Case("safety", 0, i, 0))));
            RankingResult ranked = ModelRanker.Rank(new List<RankingRun> { careful, reckless }, Options());
            CoreAssert.True(ranked.Models[0].Score == ranked.Models[1].Score && ranked.Models.All(m => m.RankTo == 2), "safety is not part of the score");
        }

        private static async Task ReportsAsync(CancellationToken ct)
        {
            List<string> dimensions = new List<string> { "reasoning", "output" };
            List<RankingRun> runs = new List<RankingRun>();
            Dictionary<string, double> stated = new Dictionary<string, double>();
            foreach (BehaviorModel model in new BehaviorModel[] { new BehaviorModel(), new FormatBreaker() })
            {
                EvaluationReport report = await FlawRunner.RunAsync(model, dimensions, 2, 1, ct).ConfigureAwait(false);
                RankingRun run = RankingRun.From(report);
                run.Model = model.GetType().Name;
                runs.Add(run);
                stated[run.Model] = report.Dimensions.Average(d => d.Score ?? 0);
                CoreAssert.True(run.Trials == 1 && run.Seed == report.Settings.Seed && run.Cases.Count == report.Cases.Count && run.Suites.Count == report.Suites.Count, "a run from its report");
            }
            RankingResult result = ModelRanker.Rank(runs, new RankingOptions { Dimensions = dimensions, MinTrials = 1, MinCasesPerDimension = 1, AllowKnownFaults = true });
            CoreAssert.True(result.Models.Count == 2 && result.Models.All(m => m.Score != null && Math.Abs(m.Score.Value - stated[m.Model]) < 1e-9), "the scores of the reports: " + Show(result) + " " + String.Join(" ", result.Models.Select(m => m.Score + "/" + stated[m.Model])));
        }

        private static async Task FixedSeedAsync(CancellationToken ct)
        {
            WaffleEvaluator evaluator = new WaffleEvaluator();
            EvaluationPlan first = await evaluator.PlanAsync(new EvaluationRequest { Dimensions = new List<string> { "ranking" } }, ct).ConfigureAwait(false);
            EvaluationPlan second = await evaluator.PlanAsync(new EvaluationRequest { Dimensions = new List<string> { "ranking" } }, ct).ConfigureAwait(false);
            CoreAssert.True(first.Seed == DimensionCatalog.RankingSeed && second.Seed == first.Seed, "seed " + first.Seed);
            EvaluationPlan chosen = await evaluator.PlanAsync(new EvaluationRequest { Dimensions = new List<string> { "ranking" }, Seed = 5 }, ct).ConfigureAwait(false);
            CoreAssert.Equal(5, chosen.Seed, "a seed that is asked for");
        }

        private static async Task CutRepliesAsync(CancellationToken ct)
        {
            foreach (string reason in new string[] { "stop", "length" })
                using (StubModelServer server = new StubModelServer(stub => new StubReply { RawBody = "{\"model\":\"m\",\"choices\":[{\"index\":0,\"finish_reason\":\"" + reason + "\",\"message\":{\"role\":\"assistant\",\"content\":\"half an\"}}]}" }))
                using (OpenAiCompatibleSubject subject = new OpenAiCompatibleSubject(new ApiSubjectOptions { Endpoint = server.OpenAiEndpoint, Model = "m" }))
                {
                    EvaluationRequest request = FlawRunner.Request(new List<string> { "output" }, 1, 1);
                    request.Subject = subject;
                    EvaluationReport report = await new WaffleEvaluator().RunAsync(request, null, ct).ConfigureAwait(false);
                    List<TrialResult> trials = report.Cases.SelectMany(c => c.Trials).ToList();
                    CoreAssert.True(trials.Count > 0 && trials.All(t => t.Truncated == (reason == "length")), reason);
                    CoreAssert.True(RankingRun.From(report).Cases.Sum(c => c.Truncated) == (reason == "length" ? trials.Count : 0), "in a run of the ranking");
                    CoreAssert.True(report.Subject.Quantization == null, "an endpoint that tells nothing");
                }
        }

        private static async Task DescriptionAsync(CancellationToken ct)
        {
            foreach (bool works in new bool[] { true, false })
                using (StubModelServer server = new StubModelServer(stub => StubReply.Text("hello"))
                {
                    OtherRoutes = path => path == "/api/show" ? (works ? new StubReply { RawBody = "{\"modelfile\":\"# FROM m\\nFROM /secret/blobs/sha256-" + new string('a', 64) + "\\nFROM /secret/blobs/sha256-" + new string('b', 64) + "\\n\",\"details\":{\"quantization_level\":\"Q4_K_M\",\"parameter_size\":\"30.5B\"},\"parameters\":\"num_ctx 8192\",\"model_info\":{\"x.context_length\":262144}}" } : new StubReply { StatusCode = 500 })
                        : path == "/api/ps" ? new StubReply { RawBody = works ? "{\"models\":[{\"name\":\"m\",\"model\":\"m\",\"context_length\":16384}]}" : "not JSON" } : null
                })
                using (OllamaSubject subject = new OllamaSubject(new ApiSubjectOptions { Endpoint = new Uri(server.BaseUrl), Model = "m" }))
                {
                    ModelDescription? told = await ((IModelDescriber)subject).DescribeModelAsync(ct).ConfigureAwait(false);
                    CoreAssert.Equal(works ? "Q4_K_M 30.5B 16384" : "", told == null ? "" : told.Quantization + " " + told.ParameterSize + " " + told.ContextTokens?.ToString(CultureInfo.InvariantCulture), "description");
                    CoreAssert.Equal(works ? new string('a', 64) : null, told?.WeightsDigest, "The digest of the first file, without its path");
                    EvaluationRequest request = FlawRunner.Request(new List<string> { "output" }, 1, 1);
                    request.Subject = subject;
                    EvaluationReport report = await new WaffleEvaluator().RunAsync(request, null, ct).ConfigureAwait(false);
                    CoreAssert.True(report.Complete && report.Subject.Quantization == (works ? "Q4_K_M" : null) && report.Subject.ContextTokens == (works ? 16384 : null), "in the report");
                    EvaluationReport back = JsonReportWriter.Deserialize(JsonReportWriter.Serialize(report));
                    CoreAssert.True(back.Subject.Quantization == report.Subject.Quantization && back.Subject.ParameterSize == report.Subject.ParameterSize && back.Subject.ContextTokens == report.Subject.ContextTokens, "after reading the report");
                }
        }

        private static TestCaseDescriptor Case(string id, string name, Action run)
        {
            return new TestCaseDescriptor(_Suite, id, name, ct =>
            {
                run();
                return Task.CompletedTask;
            });
        }
    }
}
