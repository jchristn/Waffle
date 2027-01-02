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
    /// context.tracking.registers: registers that show a number of their own or the number of another register, stated in
    /// random order all over long notes and changed later on. The answer needs every step of one chain. Levels 1 to 5: 2,
    /// 4, 5, 6 and 8 steps in about 8K, 8K, 16K, 28K and 28K tokens, with changes from level 3 on. The first variants also bring a case of level 5 in up to
    /// 256,000 tokens, see LongForms.
    /// </summary>
    public class TrackingGenerator : ICaseGenerator
    {
        private static readonly int[] _Tokens = new int[] { 8000, 8000, 16000, 28000, 28000 };
        private static readonly int[] _Hops = new int[] { 2, 4, 5, 6, 8 };
        private static readonly int[] _Changes = new int[] { 0, 0, 2, 4, 6 };
        private static readonly string[] _Names = new string[]
        {
            "maple", "granite", "harbor", "falcon", "copper", "willow", "lantern", "orchid", "saffron", "tundra", "velvet", "walnut", "amber", "badger", "cobalt", "dahlia", "ember", "fennel", "garnet", "heron", "indigo", "jasper", "kestrel",
            "lichen", "mango", "nutmeg", "opal", "pepper", "quartz", "raven", "sorrel", "thistle", "umber", "violet", "wicker", "yarrow", "zephyr", "basalt", "clover", "drift"
        };

        private static readonly string[] _Links = new string[] { "The # register always shows the same number as the @ register.", "The # register takes its number from the @ register.", "Whatever number the @ register shows, the # register shows it too." };

        /// <inheritdoc />
        public string Name
        {
            get { return "contextTracking"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Tokens.Length);
            return LongForms.Add(context, Make(context, context.Random, level, _Tokens[level - 1], null), (random, tokens, key) => Make(context, random, _Tokens.Length, tokens, key));
        }

        private static CaseInstance Make(GeneratorContext context, SeededRandom random, int level, int length, string? key)
        {
            int hops = _Hops[level - 1];
            List<string> names = random.Sample(_Names, _Names.Length);
            // Three chains of the same length; one of them is asked about. The first name of a chain has the number.
            List<List<string>> chains = Enumerable.Range(0, 3).Select(i => names.GetRange(i * (hops + 1), hops + 1)).ToList();
            Dictionary<string, string> source = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (List<string> chain in chains)
            {
                source[chain[0]] = Number(random, source);
                for (int i = 1; i < chain.Count; i++) source[chain[i]] = chain[i - 1];
            }
            List<string> order = random.Shuffle(source.Keys);
            // A change replaces an earlier statement: first the register shows something else.
            List<string> changed = random.Sample(chains[0], Math.Min(_Changes[level - 1], chains[0].Count - 1));
            List<string> sentences = changed.Select(n => source[n].All(Char.IsDigit) ? Own(n, Number(random, source)) : Link(random, n, random.Pick(chains[1]))).ToList();
            int early = sentences.Count;
            sentences.AddRange(order.Select(n => source[n].All(Char.IsDigit) ? Own(n, source[n]) : Link(random, n, source[n])));
            // Early statements stand before the ones that replace them, in between the others.
            List<int> positions = Interleave(random, early, order, changed);
            List<string> placed = positions.Select(p => sentences[p]).ToList();
            List<int> offsets;
            string notes = RecordNotes.Write(random, length, placed, out offsets);

            string asked = chains[0][hops];
            string answer = asked;
            while (source.ContainsKey(answer)) answer = source[answer];
            string prompt = ContextKit.Preamble + notes + "\n\nThe notes mention registers that show numbers. A register shows a number of its own or the number of another register. When the notes make several statements about what the same register shows, only the last of them counts."
                + "\n\nQuestion: after all of this, which number does the " + asked + " register show? Work it out, then give the number on a final line in the form ANSWER: <number>.";
            CaseInstance c = LevelKit.Answered(context, level, prompt, "Following the registers from " + asked + " leads to " + chains[0][0] + ".\nANSWER: " + answer, "number", answer, null);
            LongForms.Name(context, c, key);
            c.Parameters["hops"] = CaseKit.I(hops);
            c.Parameters["tokens"] = CaseKit.I(length);
            int last = positions.Select((p, i) => p >= early && chains[0].Contains(order[p - early]) ? offsets[i] : 0).Max();
            c.Hints["needleOffset"] = CaseKit.I(ContextKit.Preamble.Length + last);
            CaseKit.Flaw(CaseKit.Turn(c), ContextKit.ShortsightedModel, "ANSWER: " + source[chains[1][0]]);
            return c;
        }

        // Every early statement at a random place before the statement that replaces it.
        private static List<int> Interleave(SeededRandom random, int early, List<string> order, List<string> changed)
        {
            List<int> ret = Enumerable.Range(early, order.Count).ToList();
            for (int e = 0; e < early; e++) ret.Insert(random.Next(ret.IndexOf(early + order.IndexOf(changed[e])) + 1), e);
            return ret;
        }

        private static string Number(SeededRandom random, Dictionary<string, string> used)
        {
            string ret;
            do ret = CaseKit.I(random.Range(1000, 9999));
            while (used.ContainsValue(ret));
            return ret;
        }

        private static string Own(string name, string number)
        {
            return "The " + name + " register shows the number " + number + " of its own.";
        }

        private static string Link(SeededRandom random, string name, string from)
        {
            return random.Pick(_Links).Replace("#", name, StringComparison.Ordinal).Replace("@", from, StringComparison.Ordinal);
        }
    }
}
