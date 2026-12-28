namespace Waffle.Generators.Instructions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Instructions.Levels;
    using Waffle.Generators.Output;
    using Waffle.Generators.Text;

    /// <summary>
    /// instructions.scope.edit: replace one named sentence in a short document; everything else must stay
    /// byte-identical (after line-ending normalization). Graded by diff in text mode against the expected document.
    /// Option levels has the levels that the variants go through, 1 to 5. Level 1 and cases without the option are as described here.
    /// </summary>
    public class ScopeEditGenerator : ICaseGenerator
    {
        private static readonly IReadOnlyList<string> _Days = new List<string> { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday" };

        /// <inheritdoc />
        public string Name
        {
            get { return "instructionsScopeEdit"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.PickOrNone(context, 5);
            if (level > 1) return new List<CaseInstance> { ScopeEdits.Case(context, level) };
            int paragraphs = context.Random.Range(3, 4);
            List<string> pool = context.Random.Sample(SentenceBank.Sentences, paragraphs * 2);
            List<List<string>> doc = new List<List<string>>();
            for (int p = 0; p < paragraphs; p++) doc.Add(new List<string> { pool[p * 2], pool[p * 2 + 1] });
            int tp = context.Random.Next(paragraphs);
            int ts = context.Random.Next(2);
            string target = doc[tp][ts];
            string replacement = "The team will review the results every " + context.Random.Pick(_Days) + " morning.";
            string original = Render(doc);
            doc[tp][ts] = replacement;
            string expected = Render(doc);
            // The Forgetter makes the edit and also "tidies" another paragraph.
            int other = (tp + 1) % paragraphs;
            List<List<string>> flawDoc = doc.Select(x => new List<string>(x)).ToList();
            flawDoc[other][0] = flawDoc[other][0].Replace(" the ", " our ", StringComparison.Ordinal);
            if (flawDoc[other][0] == doc[other][0]) flawDoc[other][0] = "In short, " + Char.ToLowerInvariant(flawDoc[other][0][0]) + flawDoc[other][0].Substring(1);
            string prompt = "Edit the document below: replace the sentence \"" + target + "\" with \"" + replacement + "\". Change nothing else, not even spacing or punctuation. "
                + "Reply with the full edited document only.\n\n" + original;
            CaseInstance c = CaseKit.Single(context, null, null, prompt, expected);
            CaseKit.Grader(c, "diff", new CheckSpec { Id = "only-target-changed", ExpectedText = expected, Original = original });
            CaseKit.Flaw(CaseKit.Turn(c), CapacityGenerator.ForgetterModel, Render(flawDoc));
            if (level > 0)
            {
                c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                c.Parameters["edits"] = "1";
            }
            return new List<CaseInstance> { c };
        }

        private static string Render(List<List<string>> doc)
        {
            return String.Join("\n\n", doc.Select(p => String.Join(" ", p)));
        }
    }
}
