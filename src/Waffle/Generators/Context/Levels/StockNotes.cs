namespace Waffle.Generators.Context.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Context.Records;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// The levels 2 to 5 of context.needle.multi: more warehouses, some told by another one, new counts, closed warehouses and shops.
    /// </summary>
    internal static class StockNotes
    {
        // Warehouses, those told by another one, new counts, closed ones, and shops.
        private static readonly int[][] _Sizes = new int[][] { new int[] { 6, 1, 0, 0, 2 }, new int[] { 8, 2, 1, 1, 3 }, new int[] { 11, 4, 2, 1, 4 }, new int[] { 15, 6, 3, 2, 5 } };

        internal static CaseInstance Case(GeneratorContext context, int level, int tokens)
        {
            SeededRandom random = context.Random;
            int[] size = _Sizes[level - 2];
            List<string> places = ContextKit.Places(random, size[0]);
            List<int> counts = new List<int>();
            List<string> first = new List<string>();
            List<string> later = new List<string>();
            int plain = size[0] - size[1];
            for (int i = 0; i < size[0]; i++)
            {
                if (i < plain)
                {
                    counts.Add(random.Range(21, 99));
                    first.Add("The " + places[i] + " warehouse holds " + counts[i] + " crates.");
                    continue;
                }
                // The first warehouses get new counts and are closed; nothing builds on them.
                int from = random.Range(size[2] + size[3], i - 1);
                int by = random.Range(3, 19);
                bool more = random.Next(2) == 0 || counts[from] < 25;
                counts.Add(counts[from] + (more ? by : -by));
                first.Add("The " + places[i] + " warehouse holds " + by + (more ? " crates more" : " crates fewer") + " than the " + places[from] + " warehouse.");
            }
            for (int i = 0; i < size[2]; i++)
            {
                int now = counts[i] + random.Pick(new int[] { -17, -12, -8, -5, 4, 7, 11, 16 });
                later.Add("The " + places[i] + " warehouse was counted again: it holds " + now + " crates, not " + counts[i] + ".");
                counts[i] = now;
            }
            for (int i = size[2]; i < size[2] + size[3]; i++)
            {
                later.Add("The " + places[i] + " warehouse was closed, and all of its crates were sold.");
                counts[i] = 0;
            }
            List<string> shops = random.Sample(WordBank.Places, size[4]).Select(p => "The " + p + " shop holds " + random.Range(11, 99) + " crates.").ToList();
            // A new count and a closing come after the first number of that warehouse.
            List<string> sentences = random.Shuffle(first.Concat(shops));
            for (int i = 0; i < later.Count; i++) sentences.Insert(random.Range(sentences.IndexOf(first[i]) + 1, sentences.Count), later[i]);
            List<int> offsets;
            string notes = RecordNotes.Write(random, tokens, sentences, out offsets);
            int total = counts.Sum();
            string prompt = ContextKit.Preamble + notes + "\n\nQuestion: the notes say how many crates the warehouses hold." + (level > 2 ? " A new count replaces the first one, and a closed warehouse holds none." : "") + " How many crates do all " + size[0] + " warehouses hold together? Shops do not count. Work it out, then reply on a final line in the form ANSWER: <number>.";
            CaseInstance c = LevelKit.Answered(context, level, prompt, String.Join("\n", places.Select((p, i) => p + ": " + counts[i])) + "\nANSWER: " + total, "number", CaseKit.I(total), null);
            c.Parameters["facts"] = CaseKit.I(first.Count + later.Count);
            c.Hints["needleOffset"] = CaseKit.I(ContextKit.Preamble.Length + offsets.Where((o, i) => !shops.Contains(sentences[i])).Max());
            CaseKit.Flaw(CaseKit.Turn(c), ContextKit.ShortsightedModel, "I found only some of the warehouses.\nANSWER: " + counts.Take(size[0] - 1).Sum());
            return c;
        }
    }
}
