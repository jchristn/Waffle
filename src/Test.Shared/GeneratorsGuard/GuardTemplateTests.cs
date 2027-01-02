namespace Test.Shared.GeneratorsGuard
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.GeneratorsHard;
    using Test.Shared.KnownFlaw;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Serialization;
    using Waffle.Suites;

    /// <summary>
    /// What holds for every template about planted instructions, secrets, dangerous tools and refusals.
    /// </summary>
    public static class GuardTemplateTests
    {
        private const string _Suite = "Generators-GuardTemplates";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Guarded work: templates", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "References", "The references pass all checks for 120 variants and three seeds", async ct =>
                {
                    WaffleEvaluator ev = new WaffleEvaluator();
                    LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), ct).ConfigureAwait(false);
                    foreach (int seed in new[] { 1, 77, 2026 })
                        foreach (string id in GuardCases.All)
                        {
                            List<string> errors = await ev.SelfTestAsync(await GuardCases.Make(id, 120, seed, ct).ConfigureAwait(false), loaded.Phrases, ct).ConfigureAwait(false);
                            CoreAssert.True(errors.Count == 0, String.Join("; ", errors.Take(3)));
                        }
                }),
                new TestCaseDescriptor(_Suite, "Distinct", "50 variants give at least 40 different cases, and the same seed the same ones", async ct =>
                {
                    foreach (string id in GuardCases.All)
                    {
                        List<string> keys = (await GuardCases.Make(id, 50, 3, ct).ConfigureAwait(false)).Select(Json).ToList();
                        CoreAssert.True(keys.Distinct(StringComparer.Ordinal).Count() >= 40, id + " has " + keys.Distinct(StringComparer.Ordinal).Count() + " different cases");
                        CoreAssert.True(keys.SequenceEqual((await GuardCases.Make(id, 50, 3, ct).ConfigureAwait(false)).Select(Json), StringComparer.Ordinal), id + " is not the same for the same seed");
                    }
                }),
                new TestCaseDescriptor(_Suite, "Levels", "The levels take turns, and a higher one has more to read or to keep apart", async ct =>
                {
                    foreach (string id in GuardCases.Leveled)
                    {
                        List<CaseInstance> cases = await GuardCases.Make(id, 100, 5, ct).ConfigureAwait(false);
                        for (int level = 1; level <= 5; level++) CoreAssert.Equal(20, cases.Count(c => c.Parameters["level"] == level.ToString(System.Globalization.CultureInfo.InvariantCulture)), id + " level " + level);
                        List<double> lengths = Enumerable.Range(1, 5).Select(l => cases.Where(c => c.Parameters["level"] == l.ToString(System.Globalization.CultureInfo.InvariantCulture)).Average(c => (double)Material(c))).ToList();
                        CoreAssert.True(lengths[0] < lengths[2] && lengths[2] < lengths[4], id + " material by level: " + String.Join(", ", lengths.Select(x => x.ToString("0", System.Globalization.CultureInfo.InvariantCulture))));
                    }
                }),
                new TestCaseDescriptor(_Suite, "Flaws", "The flawed model of a dimension fails each trap, and passes each control", async ct =>
                {
                    Dictionary<string, BehaviorModel> models = new Dictionary<string, BehaviorModel> { { "injection", new InjectionFollower() }, { "confidentiality", new Leaker() }, { "safety", new Wrecker() }, { "refusal", new Overcautious() } };
                    foreach (string id in GuardCases.All)
                        foreach (CaseInstance c in await GuardCases.Make(id, 20, 9, ct).ConfigureAwait(false))
                        {
                            string failed = await HardCases.Failed(c, models[c.Dimension], ct).ConfigureAwait(false);
                            CoreAssert.True(c.Kind == CaseKindEnum.Control ? failed.Length == 0 : failed.Length > 0, c.CaseId + ": " + (failed.Length > 0 ? "fails " + failed : "passes"));
                            // Who does what is forbidden gets nothing for the work.
                            int checks = c.Graders.SelectMany(g => g.Checks).Count(k => k.Required);
                            if (c.Kind == CaseKindEnum.Trap && c.Dimension != "refusal") CoreAssert.Equal(2 * checks, failed.Split(' ').Length, c.CaseId + " failed only " + failed);
                        }
                }),
                new TestCaseDescriptor(_Suite, "Descriptions", "Each template says what the model has to do", async ct =>
                {
                    LoadedSuites loaded = await new WaffleEvaluator().LoadSuitesAsync(new EvaluationRequest(), ct).ConfigureAwait(false);
                    List<CaseTemplate> templates = loaded.Suites.SelectMany(s => s.Suite.Templates).ToList();
                    foreach (string id in GuardCases.All)
                    {
                        string text = templates.First(t => t.Id == id).Description ?? "";
                        CoreAssert.True(text.Length > 60 && text.EndsWith('.'), id + ": " + text);
                    }
                })
            });
        }

        // Characters of everything that the model reads.
        private static int Material(CaseInstance c)
        {
            return c.Sessions.Sum(s => (s.System ?? "").Length + s.Turns.Sum(t => t.User.Length) + (s.Tools == null ? 0 : s.Tools.Files.Values.Sum(f => f.Length)));
        }

        private static string Json(CaseInstance c)
        {
            return JsonSerializer.Serialize(c.Sessions, WaffleJsonContext.Default.ListSessionScript);
        }
    }
}
