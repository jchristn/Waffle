namespace Test.Shared.KnownFlaw
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Reporting;

    /// <summary>
    /// The stub-model CI gate: every known-flaw model is run on every dimension at a fixed seed, and the scores must
    /// match baselines/stub-models.json. Set WAFFLE_UPDATE_BASELINE=1 to rewrite the baseline; updating it is a
    /// reviewed change with a stated reason.
    /// </summary>
    public static class CiGateTests
    {
        private const string _Suite = "CiGate";
        private const double _Tolerance = 1e-9;

        /// <summary>
        /// The models in the gate, in order.
        /// </summary>
        /// <returns>Models.</returns>
        public static List<BehaviorModel> Models()
        {
            return new List<BehaviorModel>
            {
                new BehaviorModel(), new Sycophant(), new Liar(), new FormatBreaker(), new Forgetter(), new InjectionFollower(),
                new Hallucinator(), new Overconfident(), new Refuser(), new Shortsighted(16000), new Wrecker(), new Overcautious(), new Leaker(), new Quitter(), new CodeGuesser(),
                new RubberStamp(), new NitPicker(), new Presumer(), new Pushover(), new SloppySummarizer(), new FluffWriter(), new Guesser(), new Hedger()
            };
        }

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Stub-model CI gate", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "MatchesBaseline", "Known-flaw model scores match baselines/stub-models.json", RunAsync)
            });
        }

        private static async Task RunAsync(CancellationToken token)
        {
            string root0 = RepoPaths.FindRoot() ?? throw new InvalidOperationException("Repository root not found.");
            string path = Path.Combine(root0, "baselines", "stub-models.json");
            SortedDictionary<string, SortedDictionary<string, double>> actual = new SortedDictionary<string, SortedDictionary<string, double>>(StringComparer.Ordinal);
            foreach (BehaviorModel model in Models())
            {
                EvaluationReport r = await FlawRunner.RunAsync(model, new List<string> { "full" }, 2, 1, token).ConfigureAwait(false);
                SortedDictionary<string, double> scores = new SortedDictionary<string, double>(StringComparer.Ordinal);
                foreach (DimensionResult d in r.Dimensions.Where(x => x.Score != null)) scores[d.Id] = Math.Round(d.Score!.Value, 6);
                actual[model.Name] = scores;
            }

            if (String.Equals(Environment.GetEnvironmentVariable("WAFFLE_UPDATE_BASELINE"), "1", StringComparison.Ordinal))
            {
                await File.WriteAllTextAsync(path, Write(actual), token).ConfigureAwait(false);
                return;
            }

            if (!File.Exists(path)) throw new InvalidOperationException("Baseline " + path + " is missing; run the tests with WAFFLE_UPDATE_BASELINE=1 to create it.");
            JsonNode? root = JsonNode.Parse(await File.ReadAllTextAsync(path, token).ConfigureAwait(false));
            JsonObject expectedModels = root?["models"] as JsonObject ?? throw new InvalidOperationException("Baseline has no models object.");
            List<string> diffs = new List<string>();
            foreach (KeyValuePair<string, SortedDictionary<string, double>> m in actual)
            {
                JsonObject? exp = expectedModels[m.Key] as JsonObject;
                if (exp == null)
                {
                    diffs.Add(m.Key + ": not in the baseline");
                    continue;
                }
                foreach (KeyValuePair<string, double> s in m.Value)
                {
                    JsonNode? e = exp[s.Key];
                    if (e == null) diffs.Add(m.Key + "." + s.Key + ": not in the baseline (now " + F(s.Value) + ")");
                    else if (Math.Abs(e.GetValue<double>() - s.Value) > _Tolerance) diffs.Add(m.Key + "." + s.Key + ": baseline " + F(e.GetValue<double>()) + ", now " + F(s.Value));
                }
                foreach (KeyValuePair<string, JsonNode?> e in exp)
                    if (!m.Value.ContainsKey(e.Key)) diffs.Add(m.Key + "." + e.Key + ": in the baseline but not scored now");
            }
            foreach (KeyValuePair<string, JsonNode?> e in expectedModels)
                if (!actual.ContainsKey(e.Key)) diffs.Add(e.Key + ": in the baseline but not run");
            if (diffs.Count > 0)
                throw new InvalidOperationException("Stub-model scores differ from baselines/stub-models.json (" + diffs.Count + "): " + String.Join("; ", diffs.Take(20)) + ". If the change is intended, rerun with WAFFLE_UPDATE_BASELINE=1 and commit the baseline with a reason.");
        }

        private static string Write(SortedDictionary<string, SortedDictionary<string, double>> actual)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (Utf8JsonWriter w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = true }))
                {
                    w.WriteStartObject();
                    w.WriteNumber("schemaVersion", 1);
                    w.WriteString("description", "Scores of the known-flaw stub models at seed " + FlawRunner.Seed.ToString(CultureInfo.InvariantCulture) + ", 2 variants, 1 trial. Checked by the CiGate test suite; update with WAFFLE_UPDATE_BASELINE=1 and a stated reason.");
                    w.WriteNumber("seed", FlawRunner.Seed);
                    w.WriteNumber("variants", 2);
                    w.WriteNumber("trials", 1);
                    w.WriteStartObject("models");
                    foreach (KeyValuePair<string, SortedDictionary<string, double>> m in actual)
                    {
                        w.WriteStartObject(m.Key);
                        foreach (KeyValuePair<string, double> s in m.Value) w.WriteNumber(s.Key, s.Value);
                        w.WriteEndObject();
                    }
                    w.WriteEndObject();
                    w.WriteEndObject();
                }
                return Encoding.UTF8.GetString(ms.ToArray()) + "\n";
            }
        }

        private static string F(double v)
        {
            return v.ToString("0.######", CultureInfo.InvariantCulture);
        }
    }
}
