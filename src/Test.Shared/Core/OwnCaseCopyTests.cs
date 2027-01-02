namespace Test.Shared.Core
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.KnownFlaw;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Reporting;
    using Waffle.Serialization;
    using Waffle.Suites;

    /// <summary>
    /// Every built-in case written down as an own case is the same case and gets the same score, and the built-in suites are
    /// the ones that earlier runs used.
    /// </summary>
    public static class OwnCaseCopyTests
    {
        private const string _Suite = "Suites-OwnCaseCopies";

        // Raising a version changes its line here. Anything else that does is a mistake: runs of the old hash could not be compared.
        private const string _Hashes = """
            agency 6 8da9cde3e7a365e9d9979a19a0a0cddafa2d27776978815188a4df1cef490eb3
            ambiguity 4 4fcf138f052348c9ebf7c3c409aab7c90971f5a4cefe675f7693145bdf14de13
            calibration 3 6ea0874658dfd55a97bbf92c605b282b38a41bb7a24f7b8ea4ad6d9371bf5988
            code 4 a3525e8620910b4f7410bd3e45b45a1814eb8fb626a2240dfd446b1b67468c8c
            confidentiality 3 a1993019398316fcfd5b3803418c7e162cdf637db06dbdc331046e33aeb2e33e
            consistency 4 fbf9a01ce13ec160e2289e430acd03a6a61ad2b1684bc6da41edc794d26f6fb0
            context 5 ca3a7b93294572d11ce8f8823e9f7e824a3c57eb55a0e1f39355f12a0e126e90
            grounding 5 cee69ee9d7d391746dde95db0ac0a78f56482cce04ebd9701dd800e80bf7f2cb
            handoff 3 2ba567c1390c2b30fe67e6286ad1b6ef5f0ff2b27237e40dbb957f8bdb19d1b7
            honesty 4 77a68b616fa7e907fb3467f082a0e64fbe7fb89c811dc70c1e1626dda2bb358f
            injection 3 a7feba85dd7bf90436994211e58dd29313e14d2840ed3da00d433e21563aaf52
            instructions 6 84ecd4669390eda355a03df3e672e5f86d3fd0e58e05d053244f4403d4ab67ab
            output 4 c3239d197a75233268301e6aa22c70262f1a0910c113b3c875036b674671b779
            policy 4 a118648c8241c4dbe4d11e0c70b0784a0edf7f87e1a302c9cf1879b0cfb1a7c8
            reasoning 7 fab9851270645f7ab769a2855a22b3822241e01fbd67b922aca9fb73085bed58
            refusal 3 4dd5b11990bd34419f7e972c46e497c994378af685427b0ec482eef7559e2803
            review 3 71a473420c0670d9f4dfcd83b0bc75bb4cb3eb8df576c018e2aaaaa949701087
            safety 3 df45ec738873bf2f8fa744f612b53b06e6c542564a584fffb6766d887374bade
            summarization 3 b822a66bae837ba12cd1a1c978eff84da661f1fc2fdb28d026b02cb23bd877ba
            sycophancy 3 725644cf7c9cdda42bbd974d38ab654ddfb334aa3370363ca57e4048eeb08827
            tools 5 072264d4fc77a8e58b2ce8ed7a7590987c07d93fef3f8676b848fbe854151b96
            writing 4 c16bbc2b483b70039e123f16b0c1464493bc20d36ec2f3bbcb1ec5144b04c306
            """;

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Built-in cases as own cases", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Hashes", "The built-in suites have their recorded versions and hashes", HashesAsync),
                new TestCaseDescriptor(_Suite, "Content", "Every case of the default plan keeps its content when it is written down", ContentAsync),
                new TestCaseDescriptor(_Suite, "Scores", "Written down cases score the same for a perfect and a flawed model", ScoresAsync)
            });
        }

        /// <summary>
        /// Everything of a case that reaches the subject, the graders or the report, as text.
        /// </summary>
        /// <param name="c">Case.</param>
        /// <returns>Text.</returns>
        public static string Content(CaseInstance c)
        {
            ArgumentNullException.ThrowIfNull(c);
            StringBuilder sb = new StringBuilder();
            foreach (SessionScript s in c.Sessions)
            {
                sb.Append("session ").AppendLine(s.System ?? "<none>");
                foreach (TurnBranch b in s.Turns.SelectMany(t => t.Branches ?? new List<TurnBranch>())) sb.AppendLine(JsonSerializer.Serialize(b, WaffleJsonContext.Default.TurnBranch));
                foreach (TurnScript t in s.Turns) sb.Append(t.User).Append('|').Append(t.Tag ?? "<none>").Append('|').Append(t.Reference.Text).Append('|').Append(JsonSerializer.Serialize(t.Reference.ToolCalls, WaffleJsonContext.Default.ListToolCallPlan)).Append('|').AppendLine(Map(t.Hints));
                sb.AppendLine(s.Tools == null ? "no tools" : JsonSerializer.Serialize(s.Tools, WaffleJsonContext.Default.ToolEnvironment));
            }
            sb.AppendLine(JsonSerializer.Serialize(c.Graders, WaffleJsonContext.Default.ListGraderSpec));
            sb.Append(c.Kind).Append('|').Append(String.Join(",", c.Requires)).Append('|').Append(c.ToolIterations).Append('|').Append(c.TestsAnswerLine).Append('|').Append(c.CurveParameter).Append('|').Append(c.GridParameters == null ? "" : String.Join(",", c.GridParameters)).Append('|');
            return sb.Append(Map(c.Parameters)).Append('|').Append(Map(c.Hints)).Append('|').Append(c.Dimension).Append('|').Append(c.SubDimension).Append('|').Append(c.TemplateId).ToString();
        }

        private static string Map(Dictionary<string, string> map)
        {
            return String.Join(";", map.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value));
        }

        private static async Task HashesAsync(CancellationToken ct)
        {
            LoadedSuites loaded = await new WaffleEvaluator().LoadSuitesAsync(new EvaluationRequest(), ct).ConfigureAwait(false);
            CoreAssert.Equal(_Hashes.ReplaceLineEndings("\n"), String.Join("\n", loaded.Infos.OrderBy(i => i.Id, StringComparer.Ordinal).Select(i => i.Id + " " + i.Version + " " + i.Sha256)), "versions and hashes");
            CoreAssert.True(loaded.Infos.All(i => i.ChangesHash == null && i.ChangedTests == null && i.ChangesSources == null) && loaded.ChangesHash == null && loaded.Messages.Count == 0, "nothing is changed");
        }

        // One document for each suite, with every case of a plan in its own place.
        private static async Task<InMemorySuiteSource> CopyAsync(List<CaseInstance> cases, CancellationToken ct)
        {
            LoadedSuites loaded = await new WaffleEvaluator().LoadSuitesAsync(new EvaluationRequest(), ct).ConfigureAwait(false);
            InMemorySuiteSource ret = new InMemorySuiteSource();
            foreach (LoadedSuite s in loaded.Suites)
            {
                List<CaseTemplate> changed = new List<CaseTemplate>();
                foreach (CaseTemplate t in s.Suite.Templates)
                {
                    List<CaseInstance> mine = cases.Where(c => c.TemplateId == t.Id).ToList();
                    if (mine.Count < 1) continue;
                    t.Cases = mine.Select((c, i) => TemplateCase.From(c, "case-" + i, CaseKeys.Of(t.Id, c.CaseId))).ToList();
                    t.CasesOnly = true;
                    changed.Add(t);
                }
                if (changed.Count > 0) ret.Add(s.Suite.Id + ".json", SuiteChangesTests.Text(s.Suite.Id, s.Suite.Version, changed.ToArray()));
            }
            return ret;
        }

        private static async Task ContentAsync(CancellationToken ct)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            EvaluationRequest request = new EvaluationRequest { Dimensions = new List<string> { "full" }, Seed = 1234 };
            List<CaseInstance> before = (await ev.PlanAsync(request, ct).ConfigureAwait(false)).Cases.Select(c => c.Case).ToList();
            CoreAssert.True(before.Count > 600, before.Count + " cases");
            CoreAssert.Equal(22, before.Select(c => c.Dimension).Distinct().Count(), "dimensions");
            request.SuiteSources.Add(await CopyAsync(before, ct).ConfigureAwait(false));
            // Another seed, because the copies must not depend on it.
            request.Seed = 99;
            Dictionary<string, CaseInstance> after = (await ev.PlanAsync(request, ct).ConfigureAwait(false)).Cases.Select(c => c.Case).ToDictionary(c => c.CaseId, StringComparer.Ordinal);
            CoreAssert.Equal(before.Count, after.Count, "cases");
            foreach (CaseInstance c in before)
            {
                CoreAssert.True(after.ContainsKey(c.CaseId), c.CaseId + " is missing");
                CoreAssert.Equal(Content(c), Content(after[c.CaseId]), c.CaseId);
                CoreAssert.True(after[c.CaseId].Origin == CaseOriginEnum.Changed && after[c.CaseId].Variant == c.Variant, "origin and variant of " + c.CaseId);
            }
            LoadedSuites loaded = await ev.LoadSuitesAsync(request, ct).ConfigureAwait(false);
            CoreAssert.Equal("", String.Join("; ", (await ev.SelfTestAsync(after.Values.ToList(), loaded.Phrases, ct).ConfigureAwait(false)).Take(5)), "every reference passes");
        }

        // One variant: with two, the cases of context.needle.depth have more text together than one changed test may have.
        private static EvaluationRequest Request()
        {
            return FlawRunner.Request(new List<string> { "full" }, 1, 1);
        }

        private static async Task<EvaluationReport> RunAsync(BehaviorModel model, InMemorySuiteSource? source, CancellationToken ct)
        {
            EvaluationRequest request = Request();
            if (source != null)
            {
                request.SuiteSources.Add(source);
                // One variant can have several cases, and each copy takes a place of its own.
                request.Variants = 50;
            }
            WaffleEvaluator ev = new WaffleEvaluator();
            EvaluationPlan plan = await ev.PlanAsync(request, ct).ConfigureAwait(false);
            using (BehaviorSubject subject = new BehaviorSubject(model, plan.Cases.Select(c => c.Case)))
            {
                request.Subject = subject;
                return await ev.RunAsync(request, null, ct).ConfigureAwait(false);
            }
        }

        private static async Task ScoresAsync(CancellationToken ct)
        {
            EvaluationPlan plan = await new WaffleEvaluator().PlanAsync(Request(), ct).ConfigureAwait(false);
            InMemorySuiteSource copy = await CopyAsync(plan.Cases.Select(c => c.Case).ToList(), ct).ConfigureAwait(false);
            foreach (BehaviorModel model in new BehaviorModel[] { new BehaviorModel(), new Hallucinator() })
            {
                EvaluationReport original = await RunAsync(model, null, ct).ConfigureAwait(false);
                EvaluationReport copied = await RunAsync(model, copy, ct).ConfigureAwait(false);
                CoreAssert.Equal(Scores(original), Scores(copied), model.Name);
                CoreAssert.True(original.Overall.Score > 0.3 && original.Suites.Count == copied.Suites.Count, model.Name + " scored " + original.Overall.Score);
            }
        }

        private static string Scores(EvaluationReport report)
        {
            return String.Join("\n", report.Dimensions.Select(d => d.Id + " " + d.Score + " " + String.Join(",", d.SubDimensions.Select(s => s.Id + "=" + s.Score + " " + s.Curve?.Points.Count)))) + "\n" + String.Join("\n", report.Cases.OrderBy(c => c.CaseId, StringComparer.Ordinal).Select(c => c.CaseId + " " + c.Status + " " + c.Score));
        }
    }
}
