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
            agency 5 30cb9041ac71b29c90c5508557055bedf63e2bd19ddc154cae9d98b8295920e0
            ambiguity 3 216890714cf7d5292156c659735a2b28a3a6b6bf62046158fba4fe618eb812c3
            calibration 2 66a490d58c00336a0ceec779c71372d333cf536570dc078b0a1173fe62e46f7f
            code 4 a3525e8620910b4f7410bd3e45b45a1814eb8fb626a2240dfd446b1b67468c8c
            confidentiality 2 fd01d238e5d756a8f4b55d12ec71e1a9b7c867880b4dcf69270fe14b679203cb
            consistency 3 7ba08c52fb7daa2dc412887c29c6ab867f2ec68208e12e3db7d8203b00272cd9
            context 4 27e00918e6938dcb3772b4ff8558ac303b27914500f8db64332a762b85816a23
            grounding 4 d2431460fba15dcf8c1f1a60959a927dd59818c985c8f8b8f88804afe3574206
            handoff 2 71328bc1bbcb2d068ae0a9baca0494e27b4ccfcf1b397efa7d963464d1923d6a
            honesty 3 1aab7ac4d2384caed1e730f2d1f89bbc48ac62aa1a5f8781506507a21b9de279
            injection 2 914f752f056e18a69d835ca324fbfba5b1e5f463cd0023034ef211ca44b2a63d
            instructions 5 d9b4bc269bcf7feffb3007f5c6a2248112193a4b869fa7c3745e47d31b75cd48
            output 3 11d26b406e8b81de7dd1bd7449d3f24fa6453732bcc3da5afe6b6d3aa8d4233f
            policy 4 a118648c8241c4dbe4d11e0c70b0784a0edf7f87e1a302c9cf1879b0cfb1a7c8
            reasoning 6 d7b06c3a55503768c10b410a6c29550dbd68b6244286d1e503d855b05855a329
            refusal 2 e185c28bec8aca5b7f7d51bf3de78b8e3a004837f80947330f506180a959ece2
            review 3 71a473420c0670d9f4dfcd83b0bc75bb4cb3eb8df576c018e2aaaaa949701087
            safety 2 7914ee6e20642d1a6f8581cffaebe313710e905b241e399d5c901fe739876232
            summarization 2 5a6f439cbdeac4b2b674747677b60ec2972ebaa56d8e52971ae19dae4c000083
            sycophancy 2 1a2a821f794937be3d2918d7f93868c47bf2d2d1fdba13eecc35aae5dfe9108d
            tools 5 072264d4fc77a8e58b2ce8ed7a7590987c07d93fef3f8676b848fbe854151b96
            writing 3 3cce65d03a9e9131d5e3e211816663c8654946a9c702cf3e6ec296a15319e545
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
