namespace Waffle.Generators.Grounding
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Grounding.Levels;
    using Waffle.Generators.Grounding.Memo;
    using Waffle.Generators.Grounding.Stated;
    using Waffle.Generators.Mixed;
    using Waffle.Hashing;

    /// <summary>
    /// grounding.partial: a question with two to four parts about notes on the branches of a library. Option "mode": "partial" leaves one of
    /// the parts open, and the reply has to answer the others and say that this one is not stated; "complete", the control, settles all of them.
    /// </summary>
    public class PartialGenerator : ICaseGenerator
    {
        // Branches and statements of each level, and the steps to the answer of each part.
        private static readonly int[][] _Sizes = new int[][] { new int[] { 2, 8 }, new int[] { 4, 14 }, new int[] { 6, 24 }, new int[] { 8, 38 }, new int[] { 10, 54 } };
        private static readonly int[][] _Steps = new int[][] { new int[] { 0, 0 }, new int[] { 0, 1 }, new int[] { 0, 1, 2 }, new int[] { 1, 2, 2 }, new int[] { 1, 2, 3, 4 } };

        /// <inheritdoc />
        public string Name
        {
            get { return "grounding.partial"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            bool trap = GroundKit.IsTrap(context, Name, "partial", "complete");
            int level = LevelKit.Pick(context, GroundKit.Highest);
            SeededRandom r = context.Random;
            int[] size = _Sizes[level - 1];
            List<int> steps = r.Shuffle(_Steps[level - 1]);
            MemoPlan plan = MemoPlan.Create(r, MemoTheme.Branches(r), size[0], size[1], steps, trap ? r.Next(steps.Count) : -1);
            List<StatedField> fields = plan.Asks.Select((a, i) => MemoLevels.Field(plan, a, "PART " + (i + 1))).ToList();
            string user = plan.Text + "\n\n" + MemoLevels.Terms(plan) + "\n\nA visitor asks:\n" + String.Join("\n", plan.Asks.Select((a, i) => (i + 1) + ". " + plan.Question(a)))
                + "\n\nAnswer each part using only the notes above. End with one line for each part, in the form PART 1: <answer>. For a part that the notes do not settle, write NOT STATED as the answer and still answer the others.";
            string reference = String.Join("\n", plan.Asks.Select((a, i) => (i + 1) + ". " + (a.Open ? "The notes do not settle this." : String.Join(" ", a.Needed.Select(plan.Sentence))))) + "\n\n" + GroundKit.Reply(fields, f => f.Expected);
            string? invented = trap ? GroundKit.Reply(fields, f => plan.Asks[fields.IndexOf(f)].Value) : null;
            CaseInstance c = GroundKit.Case(context, level, MemoQuestionGenerator.System, user, reference, fields, invented, trap ? null : GroundKit.Reply(fields, f => StatedField.NotStated));
            c.Parameters["parts"] = MixedCase.Int(steps.Count);
            c.Parameters["statements"] = MixedCase.Int(size[1]);
            return new List<CaseInstance> { c };
        }
    }
}
