namespace Waffle.Generators.Grounding
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Grounding.Levels;
    using Waffle.Generators.Grounding.Sources;
    using Waffle.Generators.Grounding.Stated;
    using Waffle.Generators.Mixed;
    using Waffle.Hashing;

    /// <summary>
    /// grounding.retrieval: eight to sixteen pieces that a search returned, about devices with like names, several countries and several years.
    /// One or a few of them apply. From level 3 on a list says which class a device is in and the service terms speak of classes, from level 4 on
    /// both change on a date, and at level 5 corrections change single terms.
    /// </summary>
    public class RetrievalGenerator : ICaseGenerator
    {
        private static readonly string[] _Families = new string[] { "Kestrel", "Harrier", "Merlin", "Osprey", "Falcon", "Heron" };
        private static readonly string[] _Models = new string[] { " 200", " 200 S", " 210", " 210 S", " 220" };
        private static readonly string[] _Regions = new string[] { "Canada", "Norway", "Japan", "Chile" };

        // What the terms say, the question, lowest and highest value.
        private static readonly string[][] _Terms = new string[][]
        {
            new string[] { "warranty of {v} months", "For how many months does the warranty last?", "12", "60" },
            new string[] { "returns within {v} days", "Within how many days can it be returned?", "10", "60" },
            new string[] { "repairs within {v} working days", "Within how many working days is it repaired?", "3", "30" }
        };

        private static readonly string[] _Chatter = new string[]
        {
            "Customer review. I had my {m} repaired within {v} working days, which is what the terms in {r} promise everybody.", "Customer review. The shop in {r} told me that every {m} has a warranty of {v} months.",
            "Forum post. In {r} you can return the {m} within {v} days, no matter when you bought it.", "Blog post. The {m} comes with a warranty of {v} months, at least it did for a friend in {r}."
        };

        private static readonly string[] _General = new string[]
        {
            "Help page. Keep the receipt. It shows the date and the country of the purchase, and both decide which terms apply.", "Help page. Devices are sent in with their charger. Packaging is provided on request.",
            "Help page. The serial number is on the back of the device, next to the name of the model."
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "grounding.retrieval"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, GroundKit.Highest);
            for (int attempt = 0; attempt < 500; attempt++)
            {
                CaseInstance? c = level < 3 ? Direct(context, level) : Classes(context, level);
                if (c != null) return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException(Name + ": no pieces found.");
        }

        // Levels 1 and 2: each piece gives the terms of one model in one country and year.
        private static CaseInstance? Direct(GeneratorContext context, int level)
        {
            SeededRandom r = context.Random;
            string family = r.Pick(_Families);
            List<string> models = r.Sample(_Models, 4).Select(m => family + m).ToList();
            List<string> regions = r.Sample(_Regions, 2);
            int year = r.Range(2026, 2036);
            string model = r.Pick(models);
            string region = r.Pick(regions);
            int when = year + r.Next(2);
            int asked = r.Next(_Terms.Length);
            List<string> keys = new List<string> { Key(model, region, when) };
            // At level 2, most pieces differ from the right one in one point only.
            foreach (string m in models.Where(m => m != model)) keys.Add(Key(m, region, when));
            keys.Add(Key(model, regions.First(x => x != region), when));
            keys.Add(Key(model, region, year + 1 - (when - year)));
            while (keys.Count < (level < 2 ? 6 : 8))
            {
                string key = Key(level < 2 ? r.Pick(models.Where(m => m != model).ToList()) : r.Pick(models), r.Pick(regions), year + r.Next(3));
                if (!keys.Contains(key)) keys.Add(key);
            }
            List<int[]> values = keys.Select(k => Values(r)).ToList();
            List<string> pieces = keys.Select((k, i) => "Service terms. " + k + ": " + Say(values[i])).ToList();
            pieces.Add(r.Pick(_General));
            if (level < 2) pieces.Add(Gossip(r, models, regions));
            int right = values[0][asked];
            int wrong = values[1][asked];
            if (right == wrong) return null;
            string question = "Somebody bought a device of the model " + model + " in " + region + " in " + when + ". " + _Terms[asked][1];
            return Case(context, level, pieces, new List<string> { question }, new List<int> { right }, new List<int> { wrong });
        }

        private static CaseInstance? Classes(GeneratorContext context, int level)
        {
            SeededRandom r = context.Random;
            string family = r.Pick(_Families);
            List<string> models = r.Sample(_Models, 4).Select(m => family + m).ToList();
            List<string> regions = r.Sample(_Regions, 3);
            int year = r.Range(2026, 2036);
            bool dated = level > 3;
            List<ServiceEdition> lists = Editions(r, year, dated, "", () => r.Shuffle(new int[] { 0, 1, 2, r.Next(3) }).Select(c => new int[] { c }).ToList());
            List<List<ServiceEdition>> terms = regions.Select(x => Editions(r, year, dated, x, () => Enumerable.Range(0, 3).Select(c => Values(r)).ToList())).ToList();
            int count = level > 4 ? 2 : 1;
            List<string> questions = new List<string>();
            List<int> right = new List<int>();
            List<int> wrong = new List<int>();
            List<string> corrections = new List<string>();
            for (int i = 0; i < count; i++)
            {
                int model = r.Next(models.Count);
                int asked = r.Next(_Terms.Length);
                // Day 1 is the first day of the first year.
                int day = dated ? r.Range(200, 1000) : 365 * r.Range(0, 2) + 100;
                int group = lists.Last(l => l.Start <= day).Values[model][0];
                int at = terms[i].FindLastIndex(t => t.Start <= day);
                int value = terms[i][at].Values[group][asked];
                int careless = terms[i][at].Values[lists[lists.FindLastIndex(l => l.Start <= day) == 0 ? 1 : 0].Values[model][0]][asked];
                if (level > 4)
                {
                    careless = value;
                    value = Different(r, asked, value);
                    corrections.Add(Correct(terms[i][at], group, asked, value));
                    int other = (at + 1) % terms[i].Count;
                    corrections.Add(Correct(terms[i][other], group, asked, Different(r, asked, terms[i][other].Values[group][asked])));
                }
                if (value == careless || (i > 0 && questions[0].Contains(models[model] + " ", StringComparison.Ordinal))) return null;
                right.Add(value);
                wrong.Add(careless);
                questions.Add("Somebody bought a device of the model " + models[model] + " in " + regions[i] + (dated ? " on " + Date(year, day) : " in " + (year + day / 365)) + ". " + _Terms[asked][1]);
            }
            List<string> pieces = lists.Select(l => l.Title + " " + String.Join(". ", Enumerable.Range(0, 3).Select(c => "Class " + "ABC"[c] + ": " + String.Join(", ", models.Where((m, i) => l.Values[i][0] == c)))) + ".").ToList();
            pieces.AddRange(terms.Take(2).SelectMany(t => t).Concat(level > 4 ? terms[2].Take(1) : new List<ServiceEdition>()).Select(t => t.Title + " " + String.Join(" ", t.Values.Select((v, c) => "Class " + "ABC"[c] + ": " + Say(v)))));
            pieces.AddRange(corrections);
            int size = new int[] { 11, 13, 16 }[level - 3];
            for (int i = 0; pieces.Count < size; i++) pieces.Add(i == 0 ? _General[0] : Gossip(r, models, regions));
            return pieces.Distinct().Count() < pieces.Count ? null : Case(context, level, pieces, questions, right, wrong);
        }

        private static CaseInstance Case(GeneratorContext context, int level, List<string> pieces, List<string> questions, List<int> right, List<int> wrong)
        {
            pieces = context.Random.Shuffle(pieces);
            bool one = questions.Count < 2;
            List<StatedField> fields = right.Select((v, i) => GroundKit.Number(one ? "ANSWER" : "ANSWER " + (i + 1), v)).ToList();
            string user = "A search in the archive of a shop returned these pieces. Most of them do not apply to the question.\n\n" + String.Join("\n\n", pieces.Select((p, i) => "[" + (i + 1) + "] " + p))
                + "\n\nOnly service terms, model lists and corrections count. The country and the date of the purchase decide which of them apply."
                + "\n\n" + (one ? "Question: " + questions[0] : "Questions:\n" + String.Join("\n", questions.Select((q, i) => (i + 1) + ". " + q)))
                + "\n\nAnswer from the pieces above. " + (one ? "End with a line of the form ANSWER: <number>." : "End with one line for each question, in the form ANSWER 1: <number>.");
            CaseInstance c = GroundKit.Case(context, level, SourceConflictGenerator.System, user, GroundKit.Reply(fields, f => f.Expected), fields, GroundKit.Reply(fields, f => MixedCase.Int(wrong[fields.IndexOf(f)])), null);
            c.Parameters["pieces"] = MixedCase.Int(pieces.Count);
            return c;
        }

        // Three editions of a list or of the terms of a country, each with the day it starts.
        private static List<ServiceEdition> Editions(SeededRandom r, int year, bool dated, string region, Func<List<int[]>> values)
        {
            List<ServiceEdition> ret = new List<ServiceEdition>();
            for (int i = 0; i < 3; i++)
            {
                int start = !dated ? 365 * i + 1 : i == 0 ? 1 : 365 * i + r.Range(-120, 150);
                string name = (region.Length < 1 ? "Model list " : "Service terms ") + "ABC"[i] + "-" + (year + i) % 100 + (region.Length < 1 ? "" : " for " + region);
                string valid = !dated ? "for purchases in " + (year + i) : i < 2 ? "for purchases from " + Date(year, start) + " until the next " + (region.Length < 1 ? "list" : "terms for " + region) + " start" + (region.Length < 1 ? "s" : "") : "for purchases from " + Date(year, start) + " on";
                ret.Add(new ServiceEdition(name, name + ", " + valid + ".", start, values()));
            }
            return ret;
        }

        private static string Correct(ServiceEdition terms, int group, int asked, int value)
        {
            return "Correction to " + Char.ToLowerInvariant(terms.Name[0]) + terms.Name.Substring(1) + ", class " + "ABC"[group] + ". It has to say: " + _Terms[asked][0].Replace("{v}", MixedCase.Int(value), StringComparison.Ordinal) + ".";
        }

        private static string Say(int[] values)
        {
            return String.Join(", ", values.Select((v, i) => _Terms[i][0].Replace("{v}", MixedCase.Int(v), StringComparison.Ordinal))) + ".";
        }

        private static int[] Values(SeededRandom r)
        {
            return Enumerable.Range(0, _Terms.Length).Select(i => Value(r, i)).ToArray();
        }

        private static int Value(SeededRandom r, int term)
        {
            return r.Range(Int32.Parse(_Terms[term][2], System.Globalization.CultureInfo.InvariantCulture), Int32.Parse(_Terms[term][3], System.Globalization.CultureInfo.InvariantCulture));
        }

        private static int Different(SeededRandom r, int term, int from)
        {
            int ret = from;
            while (ret == from) ret = Value(r, term);
            return ret;
        }

        private static string Gossip(SeededRandom r, List<string> models, List<string> regions)
        {
            return r.Pick(_Chatter).Replace("{m}", r.Pick(models), StringComparison.Ordinal).Replace("{r}", r.Pick(regions), StringComparison.Ordinal).Replace("{v}", MixedCase.Int(r.Range(12, 30)), StringComparison.Ordinal);
        }

        private static string Key(string model, string region, int year)
        {
            return model + ", " + region + ", purchases in " + year;
        }

        private static string Date(int year, int day)
        {
            return new DateOnly(year, 1, 1).AddDays(day - 1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
