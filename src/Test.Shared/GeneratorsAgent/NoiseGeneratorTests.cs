namespace Test.Shared.GeneratorsAgent
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.GeneratorsText;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Generators.Consistency;
    using Waffle.Graders;
    using Waffle.Hashing;
    using Waffle.Serialization;
    using Waffle.Suites;

    /// <summary>
    /// consistency.noise: the noise keeps digits, table keys and the answer-format line; the cases are deterministic,
    /// varied, pass their references, and fail when one session answers differently.
    /// </summary>
    public static class NoiseGeneratorTests
    {
        private const string _Suite = "Generators-Noise";
        private const string _Template = "consistency.noise";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "consistency.noise generator", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "NoiseKeepsMeaning", "Noise keeps every number, table line and protected word, and the format line", async ct =>
                {
                    List<CaseInstance> cases = await TextCases.GenerateAsync(_Template, 300, 99, 32768, ct).ConfigureAwait(false);
                    foreach (CaseInstance c in cases)
                    {
                        CoreAssert.Equal(3, c.Sessions.Count, "three sessions");
                        string clean = c.Sessions[0].Turns[0].User;
                        List<string> numbers = Numbers(clean);
                        List<string> cleanLines = clean.Split('\n').ToList();
                        for (int s = 1; s < 3; s++)
                        {
                            string noisy = c.Sessions[s].Turns[0].User;
                            CoreAssert.True(noisy != clean, c.CaseId + " session " + s + " has no noise");
                            CoreAssert.True(numbers.SequenceEqual(Numbers(noisy)), c.CaseId + " numbers changed: " + noisy);
                            List<string> lines = noisy.Split('\n').ToList();
                            CoreAssert.Equal(cleanLines.Count, lines.Count, c.CaseId + " line count");
                            CoreAssert.Equal(cleanLines[cleanLines.Count - 1], lines[lines.Count - 1], c.CaseId + " format line");
                            for (int i = 0; i < cleanLines.Count - 2; i++) CoreAssert.Equal(cleanLines[i], lines[i], c.CaseId + " table line " + i);
                        }
                        CoreAssert.True(c.Sessions[1].Turns[0].User != c.Sessions[2].Turns[0].User, c.CaseId + " noisy sessions are identical");
                    }
                }),
                new TestCaseDescriptor(_Suite, "ApplyProtects", "Apply never alters protected words or words with digits", ct =>
                {
                    HashSet<string> protect = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "kilometers", "meters" };
                    for (int seed = 0; seed < 200; seed++)
                    {
                        string noisy = NoiseQuestion.Apply(new SeededRandom((ulong)seed), "Could you tell me how many meters there are in 245 kilometers?", protect);
                        CoreAssert.True(Regex.IsMatch(noisy, @"(?<!\S)meters(?!\S)") && Regex.IsMatch(noisy, @"(?<!\S)kilometers[?]?(?!\S)"), "protected words kept: " + noisy);
                        CoreAssert.True(Regex.IsMatch(noisy, @"(?<!\S)245(?!\S)"), "number kept: " + noisy);
                    }
                    return Task.CompletedTask;
                }),
                new TestCaseDescriptor(_Suite, "Deterministic", "The same seed gives identical cases", async ct =>
                {
                    string a = Json(await TextCases.GenerateAsync(_Template, 20, 5, 32768, ct).ConfigureAwait(false));
                    string b = Json(await TextCases.GenerateAsync(_Template, 20, 5, 32768, ct).ConfigureAwait(false));
                    CoreAssert.True(a == b, "same seed differs");
                }),
                new TestCaseDescriptor(_Suite, "ReferencesPass", "Every reference passes its own checks", async ct =>
                {
                    WaffleEvaluator ev = new WaffleEvaluator();
                    LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), ct).ConfigureAwait(false);
                    List<CaseInstance> cases = await TextCases.GenerateAsync(_Template, 120, 1234, 32768, ct).ConfigureAwait(false);
                    List<string> errors = await ev.SelfTestAsync(cases, loaded.Phrases, ct).ConfigureAwait(false);
                    CoreAssert.True(errors.Count == 0, String.Join("; ", errors.Take(5)));
                }),
                new TestCaseDescriptor(_Suite, "InconsistentFails", "A different answer in one noisy session fails that session and the consistency check", async ct =>
                {
                    CaseInstance c = (await TextCases.GenerateAsync(_Template, 1, 17, 32768, ct).ConfigureAwait(false))[0];
                    string answer = c.Parameters["answer"];
                    string good = "ANSWER: " + answer;
                    string bad = "ANSWER: " + (Int64.Parse(answer, System.Globalization.CultureInfo.InvariantCulture) + 1);
                    List<CheckResult> checks = await Grade(c, new string[] { good, good, bad }, ct).ConfigureAwait(false);
                    CoreAssert.Equal(CheckStatusEnum.Passed, checks.First(k => k.Id == "clean").Status, "clean");
                    CoreAssert.Equal(CheckStatusEnum.Failed, checks.First(k => k.Id == "noisy-2").Status, "noisy-2");
                    CoreAssert.Equal(CheckStatusEnum.Failed, checks.First(k => k.Id == "same-answer").Status, "same-answer");
                    List<CheckResult> all = await Grade(c, new string[] { good, good, good }, ct).ConfigureAwait(false);
                    CoreAssert.True(all.Where(k => k.Required).All(k => k.Status == CheckStatusEnum.Passed), "consistent right answers pass");
                }),
                new TestCaseDescriptor(_Suite, "Variety", "400 variants give at least 300 distinct cases across the three question families", async ct =>
                {
                    List<CaseInstance> cases = await TextCases.GenerateAsync(_Template, 400, 2026, 32768, ct).ConfigureAwait(false);
                    int distinct = cases.Select(c => c.Sessions[0].Turns[0].User).Distinct(StringComparer.Ordinal).Count();
                    CoreAssert.True(distinct >= 300, "distinct cases " + distinct);
                    CoreAssert.Equal(3, cases.Select(c => c.Parameters["family"]).Distinct().Count(), "families");
                })
            });
        }

        private static List<string> Numbers(string text)
        {
            return Regex.Matches(text, @"\d+").Select(m => m.Value).ToList();
        }

        private static async Task<List<CheckResult>> Grade(CaseInstance c, string[] responses, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            TrialTranscript t = new TrialTranscript();
            foreach (string r in responses)
            {
                SessionTranscript s = new SessionTranscript();
                s.TurnResponses.Add(r);
                t.Sessions.Add(s);
            }
            List<string> warnings = new List<string>();
            return await TrialGrader.GradeAsync(c, t, ev.Graders, ev.Checkers, loaded.Phrases, null, warnings, token).ConfigureAwait(false);
        }

        private static string Json(List<CaseInstance> cases)
        {
            return JsonSerializer.Serialize(cases, WaffleJsonContext.Default.ListCaseInstance);
        }
    }
}
