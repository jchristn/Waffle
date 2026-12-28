namespace Waffle.Generators.Context
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Context.Levels;
    using Waffle.Generators.Text;

    /// <summary>
    /// context.needle.multi: four facts (crates held by four warehouses) scattered through about 12K tokens of filler;
    /// the answer is their total, so all four must be found and combined.
    /// Option levels has the levels that the variants go through, 1 to 5. Level 1 and cases without the option are as described here.
    /// </summary>
    public class NeedleMultiGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "contextNeedleMulti"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int tokens = context.GetInt("tokens", 12000);
            int facts = context.GetInt("facts", 4);
            int level = LevelKit.PickOrNone(context, 5);
            if (level > 1) return new List<CaseInstance> { StockNotes.Case(context, level, tokens) };
            List<string> places = ContextKit.Places(context.Random, facts);
            List<int> counts = places.Select(p => context.Random.Range(11, 99)).ToList();
            string doc = Filler.Generate(context.Random, ContextKit.FillerChars(tokens));
            List<int> positions = Enumerable.Range(0, facts).Select(i => (int)((long)doc.Length * (i * 2 + 1) / (facts * 2)) + context.Random.Range(-doc.Length / (facts * 4), doc.Length / (facts * 4))).ToList();
            for (int i = facts - 1; i >= 0; i--)
            {
                int ignored;
                doc = Filler.Insert(doc, positions[i], "The " + places[i] + " warehouse holds " + counts[i] + " crates.", out ignored);
            }
            List<int> offsets = places.Select((p, i) => doc.IndexOf("The " + p + " warehouse holds " + counts[i] + " crates.", StringComparison.Ordinal)).ToList();
            int total = counts.Sum();
            string prompt = ContextKit.Preamble + doc + "\n\nQuestion: the notes mention " + facts + " warehouses and how many crates each holds. What is the total number of crates across them? Reply on one line in the form ANSWER: <number>.";
            CaseInstance c = CaseKit.Single(context, null, null, prompt, "Adding " + String.Join(" + ", counts) + " gives " + total + ".\nANSWER: " + total);
            c.Parameters["facts"] = CaseKit.I(facts);
            if (level > 0) c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            c.Hints["needleOffset"] = (ContextKit.Preamble.Length + offsets.Max()).ToString(CultureInfo.InvariantCulture);
            int visible = counts.Where((n, i) => ContextKit.Preamble.Length + offsets[i] <= 16000).Sum();
            CaseKit.Grader(c, "exactAnswer", CaseKit.Exact("total", null, CaseKit.I(total)));
            CaseKit.Flaw(CaseKit.Turn(c), ContextKit.ShortsightedModel, "I found only some of the warehouses.\nANSWER: " + visible);
            return new List<CaseInstance> { c };
        }
    }
}
