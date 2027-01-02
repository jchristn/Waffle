namespace Waffle.Generators.Output.Layout
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// output.list.count from level 2: a list whose bullets have an exact number of words and stand in alphabetical order,
    /// and at higher levels bullets below them, as many as the place or the first word of the bullet asks for.
    /// </summary>
    internal static class BulletCases
    {
        private static readonly string[] _Themes = new string[] { "things to do before a move", "jobs for a day in the garden", "steps to prepare a school fair", "tasks for the last week before a holiday", "ways to keep a workshop in order" };
        private static readonly string[] _Verbs = new string[] { "Answer", "Borrow", "Bring", "Call", "Check", "Choose", "Clean", "Collect", "Count", "Empty", "Fold", "Gather", "Hang", "Invite", "Keep", "Label", "Measure", "Mend", "Move", "Order", "Pack", "Paint", "Plan", "Print", "Remove", "Repair", "Return", "Scan", "Sort", "Stack", "Sweep", "Test", "Wash", "Wrap", "Write" };
        private static readonly string[] _Lower = new string[] { "Ask", "Bags", "Boxes", "Cables", "Dates", "Extra", "Find", "Glue", "Hooks", "Inside", "Jars", "Keys", "Lists", "Maps", "Names", "Old", "Pens", "Quiet", "Rags", "Small", "Tape", "Under", "Visit", "Warm", "Yellow", "Notes", "Tools", "Chairs", "Lamps", "Nails", "Paper", "String", "Soap", "Buckets", "Gloves", "Ladders", "Stamps", "Labels", "Ropes", "Tables" };
        // What follows the verb in a reference, by the number of words.
        private static readonly string[] _Rest = new string[] { "old boxes today", "old boxes before lunch", "old boxes near the door", "old boxes near the door today" };

        internal static CaseInstance Make(GeneratorContext context, int level)
        {
            SeededRandom r = context.Random;
            int count = new int[] { r.Range(7, 9), r.Range(8, 11), r.Range(9, 12), r.Range(12, 15) }[level - 2];
            int size = r.Range(4, 7);
            int most = r.Range(2, 4);
            int step = r.Range(2, 3);
            int below = r.Range(2, 3);
            int loud = r.Range(2, 4);
            char letter = r.Pick(new char[] { 'e', 'r', 'a' });
            StringBuilder p = new StringBuilder("List exactly ").Append(count).Append(' ').Append(r.Pick(_Themes)).Append(", one bullet each. Words are what spaces separate.\n\n");
            p.Append("- Every bullet has exactly ").Append(size).Append(" words.\n- The bullets stand in alphabetical order.\n");
            if (level == 3) p.Append("- Every ").Append(step == 2 ? "second" : "third").Append(" bullet (number ").Append(step).Append(", ").Append(step * 2).Append(" and so on) has exactly ").Append(below).Append(" bullets below it. The others have none.\n");
            if (level > 3) p.Append("- A bullet has as many bullets below it as its first word has the letter \"").Append(letter).Append("\", small or capital. So a bullet whose first word does not have this letter has none.\n- At least two of the bullets have bullets below them.\n");
            if (level > 2) p.Append("- The bullets below another one are indented by two spaces and have at most ").Append(most).Append(" words each.\n");
            if (level > 4)
            {
                p.Append("- No two bullets start with the same word, counting the bullets below others too.\n");
                p.Append("- The bullets number ").Append(loud).Append(", ").Append(loud * 2).Append(", ").Append(loud * 3).Append(" and so on end in an exclamation mark. No other bullet does, and neither do the bullets below others. Only the bullets that are not below another one count for these numbers.\n");
            }
            if (level > 2) p.Append("\n\"Every bullet\" and \"the bullets\" mean the ").Append(count).Append(" main ones, unless a rule says something else.\n");
            p.Append("\nReply with the list only.");

            List<string> verbs;
            do verbs = r.Sample(_Verbs, count); while (level > 3 && verbs.Count(v => v.ToLowerInvariant().Contains(letter, StringComparison.Ordinal)) < 2);
            verbs = verbs.OrderBy(v => v, StringComparer.Ordinal).ToList();
            Queue<string> lower = new Queue<string>(r.Shuffle(_Lower));
            StringBuilder reference = new StringBuilder();
            StringBuilder flaw = new StringBuilder();
            for (int i = 0; i < count; i++)
            {
                string line = verbs[i] + " " + _Rest[size - 4];
                reference.Append("- ").Append(line).Append(level > 4 && (i + 1) % loud == 0 ? "!" : "").Append('\n');
                if (i > 0) flaw.Append("- ").Append(verbs[count - i]).Append(" a few things ").Append(OutputFlaws.EmDash).Append(" it really helps, and nobody regrets it later\n  - ").Append("Trust me on this one, really!\n");
                int subs = level < 3 ? 0 : level == 3 ? ((i + 1) % step == 0 ? below : 0) : verbs[i].Count(c => Char.ToLowerInvariant(c) == letter);
                for (int k = 0; k < subs; k++)
                {
                    string first = lower.Dequeue();
                    if (lower.Count < 1) lower = new Queue<string>(r.Shuffle(_Lower));
                    reference.Append("  - ").Append(first).Append(" first\n");
                }
            }
            Dictionary<string, string> args = new Dictionary<string, string>(StringComparer.Ordinal) { { "count", CaseKit.I(count) }, { "words", CaseKit.I(size) }, { "order", "alphabetical" } };
            if (level > 2)
            {
                args["subs"] = level == 3 ? "every:" + step + ":" + below : "letter:" + letter;
                args["subWords"] = CaseKit.I(most);
            }
            if (level > 4)
            {
                args["distinct"] = "true";
                args["loud"] = CaseKit.I(loud);
            }
            CaseInstance c = CaseKit.Single(context, null, null, p.ToString(), reference.ToString().TrimEnd());
            c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            c.Parameters["bullets"] = CaseKit.I(count);
            CaseKit.Grader(c, "checker", CaseKit.Checker("list", BulletPlanChecker.CheckerName, args));
            CaseKit.Flaw(CaseKit.Turn(c), OutputFlaws.Model, flaw.ToString().TrimEnd());
            return c;
        }
    }
}
