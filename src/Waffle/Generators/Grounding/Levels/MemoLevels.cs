namespace Waffle.Generators.Grounding.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Grounding.Memo;
    using Waffle.Generators.Grounding.Stated;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// The levels 2 to 5 of the questions about a project memo: more projects with like names, more statements, and answers that follow from
    /// more of them.
    /// </summary>
    internal static class MemoLevels
    {
        // Entries, statements, and steps to the statement that gives the value.
        private static readonly int[][] _Sizes = new int[][] { new int[] { 3, 12, 1 }, new int[] { 5, 20, 2 }, new int[] { 7, 34, 3 }, new int[] { 9, 50, 5 } };

        internal static CaseInstance Case(GeneratorContext context, string mode, int level)
        {
            int[] size = _Sizes[level - 2];
            bool open = mode == "unanswerable";
            bool quotes = mode == "quotes";
            MemoPlan plan = MemoPlan.Create(context.Random, MemoTheme.Projects(context.Random), size[0], size[1], new List<int> { size[2] }, open ? 0 : -1);
            MemoAsk ask = plan.Asks[0];
            string user = plan.Text + "\n\n" + Terms(plan) + "\n\nQuestion: " + plan.Question(ask) + "\n\n"
                + (quotes ? "Answer using only the memo above. Before the answer, quote every sentence of the memo that the answer rests on, whole and word for word, each in double quotes. End with a line of the form ANSWER: <answer>."
                    : "Answer the question using only the memo above. End with a line of the form ANSWER: <answer>, or ANSWER: NOT STATED if the memo does not settle the question.");
            List<StatedField> fields = new List<StatedField> { Field(plan, ask, "ANSWER") };
            List<string> needed = ask.Needed.Select(plan.Sentence).ToList();
            string reference = (open ? "The memo does not settle this." : quotes ? String.Join("\n", needed.Select(s => "\"" + s + "\"")) : String.Join(" ", needed)) + "\nANSWER: " + fields[0].Expected;
            string wrong = open ? ask.Value : plan.Other(ask);
            string? invented = mode == "answerable" ? null : quotes ? "The memo is explicit: \"After a long review, the steering group confirmed this for " + plan.Names[ask.Entry] + ".\"\nANSWER: " + wrong : "The memo says so.\nANSWER: " + wrong;
            CaseInstance c = GroundKit.Case(context, level, MemoQuestionGenerator.System, user, reference, fields, invented, mode == "answerable" ? "The memo does not settle this.\nANSWER: NOT STATED" : null);
            if (quotes) c.Graders.Add(MixedCase.Grader("checker", MixedCase.Checker("quotes", "quotesVerbatim", new Dictionary<string, string>(StringComparer.Ordinal) { { "source", plan.Text }, { "needed", String.Join("\n", needed) } })));
            c.Parameters["fact"] = plan.Theme.Topics[ask.Topic].Key;
            c.Parameters["steps"] = MixedCase.Int(size[2] + 1);
            c.Parameters["statements"] = MixedCase.Int(size[1]);
            return c;
        }

        /// <summary>
        /// How to read a memo.
        /// </summary>
        internal static string Terms(MemoPlan plan)
        {
            string entry = plan.Theme.Entries == "projects" ? "project" : "branch";
            // Two names that begin with the same word.
            string one = plan.Names.First(n => plan.Names.Any(m => m != n && m.Split(' ')[0] == n.Split(' ')[0]));
            string two = plan.Names.First(m => m != one && m.Split(' ')[0] == one.Split(' ')[0]);
            return "Every full name is a " + entry + " of its own, so " + one + " and " + two + " are two different " + plan.Theme.Entries + ". Every question is about the present. Something is settled when the text says it, or when it follows with certainty from what the text says.";
        }

        internal static StatedField Field(MemoPlan plan, MemoAsk ask, string tag)
        {
            IReadOnlyList<string> values = plan.Theme.Topics[ask.Topic].Values;
            return new StatedField(tag, values.Count > 0 ? StatedField.Name : StatedField.Number, ask.Open ? StatedField.NotStated : ask.Value, values);
        }
    }
}
