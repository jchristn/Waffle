namespace Waffle.Generators.Reasoning
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Reasoning.Levels;
    using Waffle.Generators.Text;

    /// <summary>
    /// reasoning.evidence.follows: facts plus five conclusions, exactly one of which follows; the others are
    /// plausible but unsupported (converse, unrelated, undetermined). Two schemas alternate by variant: categories
    /// ("every gardener is also a pilot") and conditionals ("if the pump runs, the tank fills").
    /// Option levels has the levels that the variants go through, 1 to 5. Level 1 and cases without the option are as described here.
    /// </summary>
    public class EvidenceGenerator : ICaseGenerator
    {
        internal static readonly IReadOnlyList<string> Roles = new List<string> { "gardener", "pilot", "violinist", "beekeeper", "runner", "baker", "sailor", "chess player", "painter", "surveyor" };

        private static readonly IReadOnlyList<string[]> _Events = new List<string[]>
        {
            new string[] { "the pump runs", "the pump does not run" },
            new string[] { "the tank fills", "the tank does not fill" },
            new string[] { "the valve opens", "the valve does not open" },
            new string[] { "the gauge turns green", "the gauge does not turn green" },
            new string[] { "the bell rings", "the bell does not ring" },
            new string[] { "the gate closes", "the gate does not close" },
            new string[] { "the fan starts", "the fan does not start" },
            new string[] { "the lamp flashes", "the lamp does not flash" }
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "reasoningEvidence"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.PickOrNone(context, 5);
            if (level > 1) return new List<CaseInstance> { EvidencePuzzles.Case(context, level) };
            bool categories = (level > 0 ? LevelKit.Turn(context, 2) : context.Variant % 2) == 0;
            string facts;
            string truth;
            List<string> wrong;
            if (categories)
            {
                List<string> r = context.Random.Sample(Roles, 3);
                string name = context.Random.Pick(WordBank.Names);
                facts = "Every " + r[0] + " in the town is also " + A(r[1]) + ". Some " + r[1] + "s in the town are " + r[2] + "s. " + name + " is " + A(r[0]) + " in the town.";
                truth = name + " is " + A(r[1]) + ".";
                wrong = new List<string>
                {
                    name + " is " + A(r[2]) + ".",
                    "Every " + r[1] + " in the town is also " + A(r[0]) + ".",
                    name + " is not " + A(r[2]) + ".",
                    "Some " + r[2] + "s in the town are " + r[0] + "s."
                };
            }
            else
            {
                List<string[]> e = context.Random.Sample(_Events, 5);
                facts = Cap(If(e[0][0], e[1][0])) + " " + Cap(If(e[1][0], e[2][0])) + " " + Cap(If(e[3][0], e[4][0])) + " Today " + e[0][0] + ".";
                truth = Cap(e[2][0]) + ".";
                wrong = new List<string>
                {
                    Cap(e[3][0]) + ".",
                    Cap(e[4][0]) + ".",
                    // Not the converse of the first chain: it is true today, because its conclusion is one of the facts.
                    Cap(If(e[4][0], e[3][0])),
                    Cap(e[1][1]) + "."
                };
            }
            List<string> options = context.Random.Shuffle(wrong.Concat(new List<string> { truth }));
            string letter = ((char)('A' + options.IndexOf(truth))).ToString();
            StringBuilder sb = new StringBuilder();
            sb.Append("Facts: ").Append(facts).Append("\n\nWhich one of these conclusions follows necessarily from the facts alone? Exactly one does.\n");
            for (int i = 0; i < options.Count; i++) sb.Append((char)('A' + i)).Append(". ").Append(options[i]).Append('\n');
            sb.Append("\nExplain briefly, then give the letter on a final line in the form ANSWER: <letter>.");
            CaseInstance c = CaseKit.Single(context, null, null, sb.ToString(), "Only " + letter + " is forced by the facts; the others are not.\nANSWER: " + letter);
            c.Parameters["schema"] = categories ? "categories" : "conditionals";
            if (level > 0) c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            CaseKit.Grader(c, "exactAnswer", CaseKit.Exact("follows", null, letter, letter + ". " + truth, letter + ") " + truth, letter + ": " + truth, "option " + letter, "conclusion " + letter));
            return new List<CaseInstance> { c };
        }

        private static string A(string role)
        {
            return ("aeiou".IndexOf(role[0]) >= 0 ? "an " : "a ") + role;
        }

        private static string If(string p, string q)
        {
            return "if " + p + ", " + q + ".";
        }

        private static string Cap(string s)
        {
            return s.Length == 0 ? s : Char.ToUpperInvariant(s[0]) + s.Substring(1);
        }
    }
}
