namespace Waffle.Generators.Review
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Graders;
    using Waffle.Hashing;

    /// <summary>
    /// Builds changes from the scenarios: language, names, numbers, surrounding functions, defects and their positions all
    /// come from the random stream. Thread safe (stateless).
    /// </summary>
    public static class ReviewBuilder
    {
        private static readonly Regex _Name = new Regex(@"\$([A-Za-z]+)\$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));
        private static readonly string[] _Nouns = new string[]
        {
            "invoice", "parcel", "ticket", "booking", "coupon", "voucher", "sensor", "meter", "badge", "permit", "recipe",
            "refund", "payment", "shipment", "contract", "device", "vehicle", "product", "visitor", "lesson"
        };

        /// <summary>
        /// Build a change.
        /// </summary>
        /// <param name="random">Random stream. Not null.</param>
        /// <param name="tasks">Tasks the change does, each in a file of its own: 1 to 3.</param>
        /// <param name="defects">Defects to seed: 0 (a clean change) to 3. Fewer are seeded when no more fit.</param>
        /// <returns>Change.</returns>
        /// <exception cref="ArgumentNullException">Random is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Tasks or defects is outside its range.</exception>
        public static ReviewChange Build(SeededRandom random, int tasks, int defects)
        {
            ArgumentNullException.ThrowIfNull(random);
            ArgumentOutOfRangeException.ThrowIfLessThan(tasks, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(tasks, 3);
            ArgumentOutOfRangeException.ThrowIfNegative(defects);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(defects, 3);
            return Build(random, tasks, defects, 0, 0);
        }

        /// <summary>
        /// Builds a change from tasks of a list of scenarios, all in one language.
        /// </summary>
        /// <param name="random">Random numbers of the case.</param>
        /// <param name="pool">Scenarios. Each language that one of them has needs as many as there are tasks.</param>
        /// <param name="tasks">How many tasks, 1 to 3.</param>
        /// <param name="defects">How many defects, 0 to 3.</param>
        /// <returns>The change.</returns>
        public static ReviewChange Build(SeededRandom random, IReadOnlyList<ReviewScenario> pool, int tasks, int defects)
        {
            ArgumentNullException.ThrowIfNull(random);
            Guard.NoNulls(pool, nameof(pool));
            ArgumentOutOfRangeException.ThrowIfLessThan(tasks, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(tasks, 3);
            ArgumentOutOfRangeException.ThrowIfNegative(defects);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(defects, 3);
            if (pool.Count < tasks) throw new ArgumentException("There are fewer scenarios than tasks.", nameof(pool));
            return Make(random, pool, pool.SelectMany(s => s.Snippets).Select(x => x.Language).Distinct().OrderBy(l => l).ToArray(), tasks, defects, 0, 0);
        }

        /// <summary>
        /// Build a change of which some tasks have to fit another file that is shown.
        /// </summary>
        /// <param name="random">Random stream. Not null.</param>
        /// <param name="tasks">Tasks that stand alone: 1 to 3.</param>
        /// <param name="defects">Defects to seed in them: 0 to 3. Fewer are seeded when no more fit.</param>
        /// <param name="linked">Tasks that have to fit another file: 0 to 3. With any, the language is Python or TypeScript.</param>
        /// <param name="linkedDefects">Defects to seed in those: 0 to 3, fewer when no more fit.</param>
        /// <returns>Change.</returns>
        /// <exception cref="ArgumentNullException">Random is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A number is outside its range.</exception>
        public static ReviewChange Build(SeededRandom random, int tasks, int defects, int linked, int linkedDefects)
        {
            ArgumentNullException.ThrowIfNull(random);
            ArgumentOutOfRangeException.ThrowIfLessThan(tasks, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(tasks, 3);
            ArgumentOutOfRangeException.ThrowIfNegative(defects);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(defects, 3);
            ArgumentOutOfRangeException.ThrowIfNegative(linked);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(linked, 3);
            ArgumentOutOfRangeException.ThrowIfNegative(linkedDefects);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(linkedDefects, 3);
            return Make(random, ReviewScenarios.All, linked > 0 ? new ReviewLanguageEnum[] { ReviewLanguageEnum.Python, ReviewLanguageEnum.TypeScript } : Enum.GetValues<ReviewLanguageEnum>(), tasks, defects, linked, linkedDefects);
        }

        private static ReviewChange Make(SeededRandom random, IReadOnlyList<ReviewScenario> pool, ReviewLanguageEnum[] languages, int tasks, int defects, int linked, int linkedDefects)
        {
            ReviewLanguageEnum language = random.Pick(languages);
            List<ReviewScenario> scenarios = random.Sample(pool.Where(s => s.Snippets.Any(x => x.Language == language)).ToList(), tasks);
            List<List<ReviewDefect>> chosen;
            if (linked > 0)
            {
                List<ReviewScenario> others = random.Sample(ReviewLinkedScenarios.All, linked);
                chosen = Choose(random, others, language, linkedDefects, new List<List<ReviewDefect>>());
                chosen = Choose(random, scenarios, language, defects, chosen).Concat(chosen).ToList();
                // The tasks come in any order.
                scenarios = scenarios.Concat(others).ToList();
                List<int> order = random.Shuffle(Enumerable.Range(0, scenarios.Count));
                scenarios = order.Select(i => scenarios[i]).ToList();
                chosen = order.Select(i => chosen[i]).ToList();
                tasks = scenarios.Count;
            }
            else chosen = new List<List<ReviewDefect>>();
            List<string> nouns = random.Sample(_Nouns, tasks);
            List<string> helpers = random.Shuffle(ReviewHelpers.For(language));
            ReviewChange change = new ReviewChange { Id = String.Join("+", scenarios.Select(s => s.Id)), Language = language };
            List<string> requests = new List<string>();
            if (linked < 1) chosen = Choose(random, scenarios, language, defects, new List<List<ReviewDefect>>());
            string notes = "";
            for (int i = 0; i < tasks; i++)
            {
                ReviewSnippet snippet = scenarios[i].Snippets.First(x => x.Language == language);
                Dictionary<string, string> names = Names(random, scenarios[i], snippet, nouns[i]);
                int slots = snippet.Source.Split('\n').Count(l => l.StartsWith('~'));
                List<string> around = Around(random, helpers, slots, language);
                ReviewFile file = new ReviewFile { Path = Fill(snippet.Path, names), Fence = Fence(language), Lines = ReviewSource.Parse(Fill(snippet.Source, names), around) };
                List<ReviewDefect> filled = chosen[i].Select(d => Fill(d, names)).ToList();
                List<ReviewSeed> seeds = ReviewSource.Seed(file, filled);
                if (tasks > 1 && chosen.Count(c => c.Count > 0) > 1) foreach (ReviewSeed s in seeds) s.Item.Id = scenarios[i].Id + "-" + s.Item.Id;
                change.Files.Add(file);
                if (snippet.ShownPath != null) change.Files.Add(new ReviewFile { Path = Fill(snippet.ShownPath, names), Fence = Fence(language), Lines = ReviewSource.Parse(Fill(snippet.ShownSource!, names), Array.Empty<string>()) });
                change.Seeds.AddRange(seeds);
                requests.Add(Fill(scenarios[i].Request, names));
                notes += "+|- `" + names["fn"] + "` in `" + file.Path + "`: " + Fill(scenarios[i].Note, names) + "\n";
            }
            change.Request = String.Join("\n\n", requests);
            if (random.Next(3) == 0)
            {
                // A harmless second file, so that naming the file is not free.
                string log = " |# Changelog\n |\n |## Next version\n |\n" + notes + " |- Faster start after an update.\n |\n |## " + random.Range(1, 9).ToString(CultureInfo.InvariantCulture) + "." + random.Range(0, 20).ToString(CultureInfo.InvariantCulture) + "\n |\n |- First public version of the " + nouns[0] + " list.";
                change.Files.Add(new ReviewFile { Path = "CHANGELOG.md", Fence = "markdown", Lines = ReviewSource.Parse(log, Array.Empty<string>()) });
                change.Request += "\n\nNote the change in `CHANGELOG.md`.";
            }
            return change;
        }

        private static List<List<ReviewDefect>> Choose(SeededRandom random, List<ReviewScenario> scenarios, ReviewLanguageEnum language, int count, List<List<ReviewDefect>> before)
        {
            List<List<ReviewDefect>> ret = scenarios.Select(s => new List<ReviewDefect>()).ToList();
            List<KeyValuePair<int, ReviewDefect>> pool = new List<KeyValuePair<int, ReviewDefect>>();
            for (int i = 0; i < scenarios.Count; i++)
                foreach (ReviewDefect d in scenarios[i].Snippets.First(x => x.Language == language).Defects) pool.Add(new KeyValuePair<int, ReviewDefect>(i, d));
            foreach (KeyValuePair<int, ReviewDefect> candidate in random.Shuffle(pool))
            {
                if (ret.Sum(r => r.Count) >= count) break;
                if (ret[candidate.Key].Any(d => d.Edits.Keys.Any(candidate.Value.Edits.ContainsKey))) continue;
                // Two defects that are described in the same words could be credited for each other.
                if (ret.Concat(before).Any(r => r.Any(d => Alike(d, candidate.Value) || Alike(candidate.Value, d)))) continue;
                ret[candidate.Key].Add(candidate.Value);
            }
            return ret;
        }

        private static bool Alike(ReviewDefect a, ReviewDefect b)
        {
            return b.Keywords.Any(k => ResponseText.ContainsKeyword(a.Description, k));
        }

        private static Dictionary<string, string> Names(SeededRandom random, ReviewScenario scenario, ReviewSnippet snippet, string noun)
        {
            Dictionary<string, string> n = new Dictionary<string, string>(StringComparer.Ordinal);
            n["noun"] = noun;
            n["nouns"] = noun + "s";
            n["Noun"] = Capital(noun);
            n["Nouns"] = Capital(noun) + "s";
            n["unit"] = "seconds";
            switch (snippet.Language)
            {
                case ReviewLanguageEnum.Python:
                    n["bad"] = "raises ValueError";
                    n["passed"] = "is raised";
                    break;
                case ReviewLanguageEnum.TypeScript:
                    n["bad"] = "throws a RangeError";
                    n["passed"] = "is thrown";
                    break;
                case ReviewLanguageEnum.Go:
                    n["bad"] = "returns an error";
                    n["passed"] = "is returned";
                    break;
                default:
                    n["bad"] = "throws ArgumentOutOfRangeException";
                    n["passed"] = "is thrown";
                    break;
            }
            foreach (KeyValuePair<string, int[]> number in scenario.Numbers) n[number.Key] = random.Pick(number.Value).ToString(CultureInfo.InvariantCulture);
            foreach (KeyValuePair<string, string[]> word in scenario.Words) n[word.Key] = random.Pick(word.Value);
            n["fn"] = Identifier(Fill(random.Pick(scenario.Names), n), snippet.Language);
            n["path"] = Fill(snippet.Path, n);
            n["sig"] = Fill(snippet.Signature, n);
            return n;
        }

        private static string Identifier(string words, ReviewLanguageEnum language)
        {
            string[] parts = words.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (language == ReviewLanguageEnum.Python) return String.Join("_", parts);
            string pascal = String.Concat(parts.Select(Capital));
            return language == ReviewLanguageEnum.TypeScript ? Char.ToLowerInvariant(pascal[0]) + pascal.Substring(1) : pascal;
        }

        private static List<string> Around(SeededRandom random, List<string> helpers, int slots, ReviewLanguageEnum language)
        {
            List<string> ret = Enumerable.Repeat("", slots).ToList();
            if (slots < 1) return ret;
            int count = Math.Min(helpers.Count, random.Range(0, 3));
            string gap = language == ReviewLanguageEnum.Python ? "\n\n" : "\n";
            for (int i = 0; i < count; i++)
            {
                int slot = random.Next(slots);
                // Helpers are used up, so that no function appears twice in a change.
                ret[slot] += (ret[slot].Length > 0 ? "\n" : "") + helpers[0] + gap;
                helpers.RemoveAt(0);
            }
            return ret;
        }

        private static ReviewDefect Fill(ReviewDefect d, Dictionary<string, string> names)
        {
            ReviewDefect ret = new ReviewDefect(d.Id, Fill(d.Description, names), d.Keywords.Select(k => Fill(k, names)).ToArray());
            foreach (KeyValuePair<string, string> e in d.Edits) ret.Edit(e.Key, Fill(e.Value, names));
            foreach (string region in d.Also) ret.Near(region);
            return ret;
        }

        private static string Fill(string text, Dictionary<string, string> names)
        {
            return _Name.Replace(text, m =>
            {
                string? value;
                if (!names.TryGetValue(m.Groups[1].Value, out value)) throw new InvalidOperationException("Review scenario uses the unknown name " + m.Value + ".");
                return value;
            });
        }

        private static string Fence(ReviewLanguageEnum language)
        {
            return language.ToString().ToLowerInvariant();
        }

        private static string Capital(string word)
        {
            return Char.ToUpperInvariant(word[0]) + word.Substring(1);
        }
    }
}
