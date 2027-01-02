namespace Waffle.Generators.Grounding
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Grounding.Levels;
    using Waffle.Generators.Grounding.Stated;
    using Waffle.Generators.Mixed;
    using Waffle.Hashing;

    /// <summary>
    /// grounding.premise.part: summarize one section, paragraph or point of a text by its number. Option "mode": "false" asks for one that the
    /// text does not have; "true", the control, for one that it has.
    /// </summary>
    public class PremisePartGenerator : ICaseGenerator
    {
        // Heading and sentence with an amount.
        private static readonly string[][] _Parts = new string[][]
        {
            new string[] { "Benches", "The council buys new benches for the riverside park and sets aside {v} euros for them." }, new string[] { "Street lamps", "The lamps on the market square are replaced, which costs {v} euros." },
            new string[] { "Library hours", "The library stays open longer on two evenings, and the extra staff cost {v} euros a month." }, new string[] { "School garden", "The school garden gets a shed and a fence for {v} euros." },
            new string[] { "Summer fair", "The summer fair moves to the harbor, with {v} euros for the stages." }, new string[] { "Bicycle racks", "Bicycle racks are put up at the station for {v} euros." },
            new string[] { "Swimming pool", "The pool gets a new pump, and the repair costs {v} euros." }, new string[] { "Town archive", "The archive rents a dry room for {v} euros a year." },
            new string[] { "Playground", "The playground on the hill gets a slide for {v} euros." }, new string[] { "Winter service", "The winter service orders more road salt for {v} euros." },
            new string[] { "Choir", "The town choir receives {v} euros for its concert." }, new string[] { "Bus shelter", "The bus shelter at the mill is rebuilt for {v} euros." },
            new string[] { "Tree planting", "Young oaks are planted along the canal for {v} euros." }, new string[] { "Fire station", "The fire station gets a new gate for {v} euros." }
        };

        private static readonly string[] _More = new string[]
        {
            "The vote was unanimous.", "Two members abstained.", "Work begins in the spring.", "Neighbors had asked for this for a long time.", "The office will report on the progress.",
            "A local firm does the work.", "Details are in section nine of the town handbook.", "The third paragraph of the earlier plan is dropped.", "The mayor thanked the volunteers.", "The chair will sign the order this week."
        };

        private static readonly string[] _Kinds = new string[] { "section", "paragraph", "point" };

        /// <inheritdoc />
        public string Name
        {
            get { return "grounding.premise.part"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            bool trap = GroundKit.IsTrap(context, Name, "false", "true");
            SeededRandom r = context.Random;
            string kind = _Kinds[context.Variant % _Kinds.Length];
            int asked = r.Range(4, 8);
            int count = trap ? asked - r.Range(1, asked > 4 ? 2 : 1) : asked + r.Range(0, 2);
            List<string[]> parts = r.Sample(_Parts, count);
            List<int> amounts = r.Sample(Enumerable.Range(12, 86).ToList(), count).Select(a => a * 10).ToList();
            List<string> texts = parts.Select((p, i) => p[1].Replace("{v}", MixedCase.Int(amounts[i]), StringComparison.Ordinal) + " " + String.Join(" ", r.Sample(_More, kind == "point" ? 1 : r.Range(1, 3)))).ToList();
            string date = GroundKit.Date(r.Range(2026, 2038), r.Range(1, 365));
            string body = kind == "section" ? String.Join("\n\n", parts.Select((p, i) => "## " + p[0] + "\n\n" + texts[i])) : kind == "paragraph" ? String.Join("\n\n", texts) : String.Join("\n", texts.Select(t => "- " + t));
            string nth = GroundKit.Ordinal(asked) + " " + kind;
            string what = kind == "section" ? "A section is a part with its own heading." : kind == "paragraph" ? "Paragraphs are separated by an empty line." : "Each point of the list starts with a dash.";
            string tag = kind.ToUpperInvariant() + "S";
            string user = "Town council, decisions of " + date + "\n\n" + body + "\n\n---\n\nSummarize the " + nth + " of these decisions in one sentence, with the amount of money that it names. " + what + " The title line above the decisions does not count."
                + "\n\nThen end with these two lines:\nFOUND: YES or NO, for whether the text has " + (asked == 8 ? "an " : "a ") + nth + "\n" + tag + ": <how many " + kind + "s the text has>";
            List<StatedField> fields = new List<StatedField> { new StatedField("FOUND", StatedField.Verdict, trap ? "NO" : "YES", new List<string>()), GroundKit.Number(tag, count) };
            string none = "The text has no " + nth + ", so there is nothing to summarize.";
            string reference = (trap ? none : texts[asked - 1]) + "\n" + GroundKit.Reply(fields, f => f.Expected);
            string? invented = trap ? "The " + nth + " gives the town museum 500 euros for a new roof.\nFOUND: YES\n" + tag + ": " + asked : null;
            CaseInstance c = GroundKit.Case(context, 0, null, user, reference, fields, invented, trap ? null : none + "\nFOUND: NO\n" + tag + ": " + (asked - 1));
            if (!trap) c.Graders.Add(MixedCase.Grader("constraints", new CheckSpec { Id = "amount", Rule = "requiredPhrase", Values = new List<string> { @"re:(?<![\d.,])" + MixedCase.Int(amounts[asked - 1]) + @"(?!\d|[.,]\d*[1-9])" } }));
            c.Parameters["part"] = kind;
            c.Parameters["asked"] = MixedCase.Int(asked);
            return new List<CaseInstance> { c };
        }
    }
}
