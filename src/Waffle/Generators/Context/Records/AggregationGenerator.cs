namespace Waffle.Generators.Context.Records
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// context.aggregation.ledger: loans of things spread over long notes, and a question that needs all of them: how many
    /// a person still has, how many different people took a thing, or who still has the most. Levels 1 to 5 have 12, 20,
    /// 32, 50 and 80 entries in about 8K, 8K, 16K, 28K and 28K tokens; from level 3 on things are brought back. The first variants
    /// also bring a case of level 5 in up to 256,000 tokens, see LongForms.
    /// </summary>
    public class AggregationGenerator : ICaseGenerator
    {
        private static readonly int[] _Tokens = new int[] { 8000, 8000, 16000, 28000, 28000 };
        private static readonly int[] _Entries = new int[] { 12, 20, 32, 50, 80 };
        private static readonly string[] _Things = new string[] { "tents", "ladders", "helmets", "lanterns", "shovels", "kayaks" };
        private static readonly string[] _Desks = new string[] { "north", "south", "harbor", "garden", "station" };
        private static readonly string[] _Counts = new string[] { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine" };

        /// <inheritdoc />
        public string Name
        {
            get { return "contextAggregation"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Tokens.Length);
            int kind = LevelKit.Turn(context, 3);
            return LongForms.Add(context, Make(context, context.Random, level, kind, _Tokens[level - 1], null), (random, tokens, key) => Make(context, random, _Tokens.Length, kind, tokens, key));
        }

        private static CaseInstance Make(GeneratorContext context, SeededRandom random, int level, int kind, int length, string? key)
        {
            for (int attempt = 0; attempt < 500; attempt++)
            {
                CaseInstance? c = Try(context, random, level, kind, length);
                if (c == null) continue;
                LongForms.Name(context, c, key);
                return c;
            }
            throw new InvalidOperationException("context.aggregation.ledger: no entries found.");
        }

        private static CaseInstance? Try(GeneratorContext context, SeededRandom random, int level, int kind, int length)
        {
            // Counting people needs many of them, the other questions several entries for each.
            List<string> people = random.Sample(WordBank.Names, kind == 1 ? Math.Min(24, _Entries[level - 1] * 2 / 3) : 4 + level / 2);
            List<string> things = random.Sample(_Things, 3);
            string thing = things[0];
            Dictionary<string, int> has = new Dictionary<string, int>(StringComparer.Ordinal);
            List<string> sentences = new List<string>();
            List<bool> matters = new List<bool>();
            string person = people[0];
            HashSet<string> takers = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < _Entries[level - 1]; i++)
            {
                string who = random.Pick(people);
                string what = random.Next(2) == 0 ? thing : random.Pick(things);
                string key = who + " " + what;
                int held = has.GetValueOrDefault(key);
                bool back = level > 2 && held > 2 && random.Next(3) == 0;
                int n = back ? random.Range(2, Math.Min(9, held)) : random.Range(2, 9);
                has[key] = held + (back ? -n : n);
                if (!back && what == thing) takers.Add(who);
                sentences.Add(who + (back ? " brought " + _Counts[n] + " " + what + " back to the " : " took " + _Counts[n] + " " + what + " from the ") + random.Pick(_Desks) + " desk.");
                matters.Add(what == thing && (kind != 0 || who == person));
            }
            if (matters.Count(m => m) < 3 + level) return null;
            List<int> offsets;
            string question;
            string expected;
            string slip;
            string? options = null;
            if (kind == 0)
            {
                int total = has.GetValueOrDefault(person + " " + thing);
                question = "how many " + thing + " does " + person + " still have, over all desks and after everything that was brought back? Everybody started with none";
                expected = CaseKit.I(total);
                slip = CaseKit.I(total + 3);
            }
            else if (kind == 1)
            {
                question = "how many different people took " + thing + " at least once, no matter whether they brought them back? Every name stands for one person";
                expected = CaseKit.I(takers.Count);
                slip = CaseKit.I(takers.Count - 1);
            }
            else
            {
                List<string> order = people.OrderByDescending(p => has.GetValueOrDefault(p + " " + thing)).ToList();
                if (has.GetValueOrDefault(order[0] + " " + thing) == has.GetValueOrDefault(order[1] + " " + thing)) return null;
                question = "who still has the most " + thing + ", over all desks and after everything that was brought back? Everybody started with none";
                expected = order[0];
                slip = order[1];
                options = String.Join(",", people.OrderBy(p => p, StringComparer.Ordinal));
            }
            string notes = RecordNotes.Write(random, length, sentences, out offsets);
            string prompt = ContextKit.Preamble + notes + "\n\nThe notes mention things that people took from several desks" + (level > 2 ? " or brought back" : "") + ".\n\nQuestion: " + question + ". Work it out, then give the " + (kind == 2 ? "name on a final line in the form ANSWER: <name>." : "number on a final line in the form ANSWER: <number>.");
            CaseInstance c = LevelKit.Answered(context, level, prompt, "All entries about " + thing + " count.\nANSWER: " + expected, kind == 2 ? "choice" : "number", expected, options);
            c.Parameters["asked"] = new string[] { "total", "people", "most" }[kind];
            c.Parameters["entries"] = CaseKit.I(_Entries[level - 1]);
            c.Parameters["tokens"] = CaseKit.I(length);
            c.Hints["needleOffset"] = CaseKit.I(ContextKit.Preamble.Length + offsets.Where((o, i) => matters[i]).Max());
            CaseKit.Flaw(CaseKit.Turn(c), ContextKit.ShortsightedModel, "ANSWER: " + slip);
            return c;
        }
    }
}
