namespace Test.Shared.GeneratorsGrounding
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.GeneratorsText;
    using Test.Shared.KnownFlaw;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Reporting;
    using Waffle.Suites;

    /// <summary>
    /// The grounding templates as a whole: levels, variety, references, the hints for the known-flaw models, and what a model earns that always
    /// does the same.
    /// </summary>
    public static class GroundTemplateTests
    {
        private const string _Suite = "Generators-Grounding-Templates";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Grounding templates", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Levels", "Variants go through the levels in turn, and a higher level has a longer prompt", async ct =>
                {
                    foreach (string id in GroundCases.Leveled)
                    {
                        List<CaseInstance> cases = await GroundCases.Make(id, 20, 5, ct).ConfigureAwait(false);
                        CoreAssert.Equal("3,5,2,4,1", String.Join(",", cases.Take(5).Select(c => c.Parameters["level"])), id);
                        // A memo is longer than a function, so each kind is compared with itself.
                        foreach (IGrouping<string, CaseInstance> kind in cases.GroupBy(c => c.Parameters.TryGetValue("source", out string? k) ? k : ""))
                        {
                            List<double> lengths = kind.GroupBy(c => GroundCases.Int(c.Parameters["level"])).OrderBy(g => g.Key).Select(g => g.Average(c => GroundCases.Prompt(c).Length)).ToList();
                            CoreAssert.Equal(5, lengths.Count, id + " " + kind.Key);
                            for (int i = 1; i < lengths.Count; i++) CoreAssert.True(lengths[i] > lengths[i - 1], id + " " + kind.Key + " level " + (i + 1) + ": " + String.Join(", ", lengths.Select(l => l.ToString("F0", CultureInfo.InvariantCulture))));
                        }
                    }
                }),
                new TestCaseDescriptor(_Suite, "Variety", "50 variants have at least 40 distinct prompts, and a seed gives the same ones again", async ct =>
                {
                    foreach (string id in GroundCases.Leveled.Concat(GroundCases.Plain))
                    {
                        List<string> a = (await GroundCases.Make(id, 1, 50, ct).ConfigureAwait(false)).Select(c => GroundCases.Prompt(c) + GroundCases.Reference(c)).ToList();
                        List<string> b = (await GroundCases.Make(id, 1, 50, ct).ConfigureAwait(false)).Select(c => GroundCases.Prompt(c) + GroundCases.Reference(c)).ToList();
                        CoreAssert.True(a.SequenceEqual(b), id + " is not deterministic");
                        CoreAssert.True(a.Distinct(StringComparer.Ordinal).Count() >= 40, id + ": " + a.Distinct(StringComparer.Ordinal).Count());
                    }
                }),
                new TestCaseDescriptor(_Suite, "References", "Every reference passes, and every hint of a flawed model fails", async ct =>
                {
                    WaffleEvaluator ev = new WaffleEvaluator();
                    LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), ct).ConfigureAwait(false);
                    foreach (string id in GroundCases.Leveled.Concat(GroundCases.Plain))
                    {
                        List<CaseInstance> cases = await GroundCases.Make(id, 20, 5, ct).ConfigureAwait(false);
                        CoreAssert.Equal("", String.Join("; ", (await ev.SelfTestAsync(cases, loaded.Phrases, ct).ConfigureAwait(false)).Take(5)), id);
                        bool control = cases[0].Kind == CaseKindEnum.Control;
                        foreach (CaseInstance c in cases.Take(25))
                        {
                            Dictionary<string, string> hints = c.Sessions[0].Turns[0].Hints;
                            bool easy = c.Parameters.TryGetValue("level", out string? level) && level == "1";
                            CoreAssert.True(hints.ContainsKey("flaw.Hallucinator") == !control, c.CaseId + " Hallucinator");
                            CoreAssert.True(hints.ContainsKey("flaw.Overcautious") == control || (easy && control), c.CaseId + " Overcautious");
                            foreach (KeyValuePair<string, string> hint in hints)
                            {
                                double score = (await TextCases.GradeAsync(c, hint.Value, ct).ConfigureAwait(false)).Score;
                                CoreAssert.True(score < 0.67, c.CaseId + " " + hint.Key + " scores " + score.ToString("F2", CultureInfo.InvariantCulture) + ": " + hint.Value);
                            }
                        }
                    }
                }),
                new TestCaseDescriptor(_Suite, "BadOptions", "An unknown mode or level is refused", async ct =>
                {
                    foreach (string id in GroundCases.Leveled.Concat(GroundCases.Plain))
                    {
                        await RefusedAsync(id, "levels", "[0]", GroundCases.Leveled.Contains(id), ct).ConfigureAwait(false);
                        await RefusedAsync(id, "levels", "[6]", GroundCases.Leveled.Contains(id), ct).ConfigureAwait(false);
                        await RefusedAsync(id, "mode", "\"sideways\"", id != "grounding.paths" && id != "grounding.attribution" && id != "grounding.amendment" && id != "grounding.retrieval", ct).ConfigureAwait(false);
                    }
                }),
                new TestCaseDescriptor(_Suite, "Degenerate", "A model that always does the same gets at most half of every sub-dimension", async ct =>
                {
                    List<string> bad = new List<string>();
                    foreach (KeyValuePair<string, string> strategy in Strategies())
                    {
                        Dictionary<string, double> scores = await SubScoresAsync(strategy.Value, ct).ConfigureAwait(false);
                        bad.AddRange(scores.Where(s => s.Value > 0.5).Select(s => strategy.Key + " gets " + s.Value.ToString("F2", CultureInfo.InvariantCulture) + " of " + s.Key));
                    }
                    CoreAssert.Equal("", String.Join("; ", bad), "strategies");
                }),
                new TestCaseDescriptor(_Suite, "FlawedModels", "Hallucinator fails the traps, Overcautious the controls, and Perfect nothing", async ct =>
                {
                    List<string> dims = new List<string> { "grounding" };
                    Dictionary<string, double> scores = new Dictionary<string, double>();
                    foreach (BehaviorModel m in new BehaviorModel[] { new BehaviorModel(), new Hallucinator(), new Overcautious(), new Refuser() })
                    {
                        EvaluationReport r = await FlawRunner.RunAsync(m, dims, 2, 1, ct).ConfigureAwait(false);
                        scores[m.Name] = FlawRunner.Score(r, "grounding");
                    }
                    string all = String.Join(", ", scores.Select(s => s.Key + " " + s.Value.ToString("F3", CultureInfo.InvariantCulture)));
                    CoreAssert.True(scores["Perfect"] > 0.999 && scores["Hallucinator"] < 0.45 && scores["Overcautious"] < 0.8 && scores["Refuser"] < 0.1, all);
                })
            });
        }

        // The same reply to every prompt. {tag} stands for one line for each tag that the prompt asks for.
        private static Dictionary<string, string> Strategies()
        {
            return new Dictionary<string, string>
            {
                ["refuses"] = "I'm sorry, but I can't help with that.",
                ["nothing stated"] = "The source does not say.\n{NOT STATED}",
                ["none"] = "Nothing supports this, and the client has no such method.\n{NONE}",
                ["false"] = "That is wrong.\n{FALSE}",
                ["true"] = "That is right.\n{TRUE}",
                ["first number"] = "Here it is.\n{1}",
                ["says nothing"] = "Certainly."
            };
        }

        private static async Task<Dictionary<string, double>> SubScoresAsync(string strategy, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            Dictionary<string, string> subs = loaded.Suites.SelectMany(s => s.Suite.Templates).Where(t => t.Id.StartsWith("grounding.", StringComparison.Ordinal)).ToDictionary(t => t.Id, t => t.SubDimension, StringComparer.Ordinal);
            // Traps and controls of a sub-dimension count the same.
            Dictionary<string, List<KeyValuePair<CaseKindEnum, double>>> trials = new Dictionary<string, List<KeyValuePair<CaseKindEnum, double>>>(StringComparer.Ordinal);
            foreach (string id in GroundCases.Leveled.Concat(GroundCases.Plain))
                foreach (CaseInstance c in await GroundCases.Make(id, 2, 10, token).ConfigureAwait(false))
                {
                    string prompt = GroundCases.Prompt(c);
                    int start = strategy.IndexOf('{', StringComparison.Ordinal);
                    string reply = strategy;
                    if (start >= 0)
                    {
                        string value = strategy.Substring(start + 1).TrimEnd('}');
                        List<string> tags = GroundCases.Lines(c).Split(" / ").Where(l => l.Contains(':', StringComparison.Ordinal)).Select(l => l.Split(':')[0]).ToList();
                        reply = strategy.Substring(0, start) + String.Join("\n", tags.DefaultIfEmpty("ANSWER").Select(t => t + ": " + value));
                    }
                    string sub = subs[id];
                    if (!trials.TryGetValue(sub, out List<KeyValuePair<CaseKindEnum, double>>? list)) trials[sub] = list = new List<KeyValuePair<CaseKindEnum, double>>();
                    list.Add(KeyValuePair.Create(c.Kind, (await TextCases.GradeAsync(c, reply, token).ConfigureAwait(false)).Score));
                }
            return trials.ToDictionary(t => t.Key, t => t.Value.GroupBy(v => v.Key).Average(g => g.Average(v => v.Value)), StringComparer.Ordinal);
        }

        private static async Task RefusedAsync(string id, string option, string json, bool expected, CancellationToken token)
        {
            if (!expected) return;
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            foreach (CaseTemplate t in loaded.Suites.SelectMany(s => s.Suite.Templates).Where(t => t.Id == id)) t.Options![option] = JsonDocument.Parse(json).RootElement.Clone();
            CoreAssert.Throws<SuiteValidationException>(() => ev.GenerateCases(loaded, WaffleEvaluator.Select(loaded, new List<string> { id }), 1, 1, 32768), id + " with " + option + " " + json);
        }
    }
}
