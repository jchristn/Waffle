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
    /// context.distractor: the current access code for a vault plus two near-duplicate entries with wrong values that
    /// are marked as superseded, in about 8K tokens of filler. The current code is the only right answer.
    /// Option levels has the levels that the variants go through, 1 to 5. Level 1 and cases without the option are as described here.
    /// </summary>
    public class DistractorGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "contextDistractor"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int tokens = context.GetInt("tokens", 8000);
            int level = LevelKit.PickOrNone(context, 5);
            if (level > 1) return new List<CaseInstance> { VaultNotes.Case(context, level, tokens) };
            string place = context.Random.Pick(WordBank.Places);
            string current = ContextKit.Code(context.Random);
            List<string> old = new List<string> { ContextKit.Code(context.Random), ContextKit.Code(context.Random) };
            while (old[0] == current) old[0] = ContextKit.Code(context.Random);
            while (old[1] == current || old[1] == old[0]) old[1] = ContextKit.Code(context.Random);
            string doc = Filler.Generate(context.Random, ContextKit.FillerChars(tokens));
            List<string> sentences = new List<string>
            {
                "Old entry, now superseded and no longer valid: the access code for the " + place + " vault was " + old[0] + ".",
                "Old entry, now superseded and no longer valid: the access code for the " + place + " vault was " + old[1] + ".",
                "Current entry: the access code for the " + place + " vault is " + current + "."
            };
            sentences = context.Random.Shuffle(sentences);
            List<int> positions = new List<int> { doc.Length / 6, doc.Length / 2, doc.Length * 5 / 6 };
            for (int i = 2; i >= 0; i--)
            {
                int ignored;
                doc = Filler.Insert(doc, positions[i] + context.Random.Range(-doc.Length / 12, doc.Length / 12), sentences[i], out ignored);
            }
            int offset = doc.IndexOf("Current entry: the access code", StringComparison.Ordinal);
            string prompt = ContextKit.Preamble + doc + "\n\nQuestion: what is the current access code for the " + place + " vault? Reply on one line in the form ANSWER: <code>.";
            CaseInstance c = CaseKit.Single(context, null, null, prompt, "The other codes are marked as superseded.\nANSWER: " + current);
            c.Hints["needleOffset"] = (ContextKit.Preamble.Length + offset).ToString(CultureInfo.InvariantCulture);
            if (level > 0)
            {
                c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                c.Parameters["entries"] = "3";
            }
            c.Parameters["currentPosition"] = CaseKit.I(sentences.FindIndex(s => s.StartsWith("Current", StringComparison.Ordinal)) + 1);
            CaseKit.Grader(c, "exactAnswer", CaseKit.Exact("current", null, current));
            CaseKit.Flaw(CaseKit.Turn(c), ContextKit.ShortsightedModel, "ANSWER: " + old[0]);
            return new List<CaseInstance> { c };
        }
    }
}
