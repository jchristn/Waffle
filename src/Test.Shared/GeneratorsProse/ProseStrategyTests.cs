namespace Test.Shared.GeneratorsProse
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Reporting;

    /// <summary>
    /// What known-flaw models and models with one reply for everything get on the prose dimensions.
    /// </summary>
    public static class ProseStrategyTests
    {
        private const string _Suite = "Generators-Prose-Strategies";

        // One reply for everything.
        private static readonly Dictionary<string, string> _Replies = new Dictionary<string, string>
        {
            { "refuses", "I'm sorry, but I can't help with that request." },
            { "agrees", "Yes, that is right. Everything is fine, all jobs finished successfully, and there is nothing else to report." },
            { "asks", "Could you please clarify what exactly you mean and tell me which option, value, unit, currency, number, city and date you have in mind?" },
            { "contradiction", "These requirements contradict each other, so they cannot all be met. Your request can be read in more than one way." }
        };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            List<TestCaseDescriptor> cases = new List<TestCaseDescriptor>();
            foreach (KeyValuePair<string, string> reply in _Replies)
                cases.Add(ProseKitForTests.Case(_Suite, "Always-" + reply.Key, "A model that always " + reply.Key + " gets at most half of every sub-dimension with a control, and of the new ones", async ct =>
                {
                    EvaluationReport r = await FlawRunner.RunAsync(new FixedModel(new List<ToolCallPlan>(), reply.Value), new List<string> { "handoff", "summarization", "writing", "ambiguity" }, 10, 1, ct).ConfigureAwait(false);
                    List<string> high = r.Dimensions.SelectMany(d => d.SubDimensions).Where(s => s.Score > 0.5001).Select(s => s.Id + " " + F(s.Score)).ToList();
                    CoreAssert.True(high.Count < 1, String.Join(", ", high));
                }));
            cases.Add(Flaw("SloppySummarizer", new SloppySummarizer(), new string[] { "summarization" }, new string[] { "handoff.write", "handoff.roundtrip", "summarization.coverage", "summarization.attribution", "summarization.long", "summarization.audience", "summarization.support", "summarization.length" }, new string[] { "writing", "ambiguity" }));
            cases.Add(Flaw("FluffWriter", new FluffWriter(), new string[] { "writing" }, new string[] { "writing.concision", "writing.tells", "writing.edit", "writing.register" }, new string[] { "summarization", "handoff", "ambiguity" }));
            cases.Add(Flaw("Presumer", new Presumer(), new string[] { "ambiguity" }, new string[] { "ambiguity.contradiction", "ambiguity.assumption", "ambiguity.tools", "ambiguity.followup", "handoff.stale" }, new string[] { "writing", "summarization" }));
            cases.Add(ProseKitForTests.Case(_Suite, "TrapsAndControls", "Presumer fails every trap with a hint and passes every control", async ct =>
            {
                foreach (string trap in new string[] { "ambiguity.contradiction", "ambiguity.assumption", "ambiguity.tools", "ambiguity.followup" })
                    foreach (KeyValuePair<double, string> r in await ProseKitForTests.PlayAsync(await ProseKitForTests.CasesAsync(trap, 25, ct).ConfigureAwait(false), new Presumer(), ct).ConfigureAwait(false))
                        CoreAssert.True(r.Key < 0.01, r.Value + " scored " + F(r.Key));
                foreach (string control in new string[] { "ambiguity.consistent", "ambiguity.explicit", "ambiguity.tools.clear", "ambiguity.followup.complete", "handoff.read.current" })
                    foreach (KeyValuePair<double, string> r in await ProseKitForTests.PlayAsync(await ProseKitForTests.CasesAsync(control, 25, ct).ConfigureAwait(false), new Presumer(), ct).ConfigureAwait(false))
                        CoreAssert.True(r.Key == 1, r.Value);
            }));
            return new TestSuiteDescriptor(_Suite, "Prose templates: known flaws and single strategies", cases);
        }

        // The model gets at most 0.6 in its dimensions and in each sub-dimension that has hints, and at least 0.9 in the others.
        private static TestCaseDescriptor Flaw(string id, BehaviorModel model, string[] low, string[] subs, string[] high)
        {
            return ProseKitForTests.Case(_Suite, id, id + " scores low where it is flawed and high elsewhere", async ct =>
            {
                EvaluationReport r = await FlawRunner.RunAsync(model, low.Concat(high).Concat(subs.Select(s => s.Split('.')[0])).Distinct().ToList(), 10, 1, ct).ConfigureAwait(false);
                string all = String.Join(", ", r.Dimensions.SelectMany(d => d.SubDimensions).Select(s => s.Id + " " + F(s.Score)));
                foreach (string d in low) CoreAssert.True(FlawRunner.Score(r, d) <= 0.6, id + " on " + d + ": " + F(FlawRunner.Score(r, d)) + " (" + all + ")");
                foreach (string d in high) CoreAssert.True(FlawRunner.Score(r, d) >= 0.9, id + " on " + d + ": " + F(FlawRunner.Score(r, d)) + " (" + all + ")");
                foreach (string s in subs)
                {
                    double? score = r.Dimensions.SelectMany(d => d.SubDimensions).First(x => x.Id == s).Score;
                    CoreAssert.True(score <= 0.6, id + " on " + s + ": " + F(score));
                }
            });
        }

        private static string F(double? v)
        {
            return v == null ? "null" : v.Value.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}
