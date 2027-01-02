namespace Waffle.Generators.Grounding
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Grounding.Levels;
    using Waffle.Generators.Grounding.Memo;
    using Waffle.Generators.Grounding.Sources;
    using Waffle.Generators.Grounding.Stated;
    using Waffle.Generators.Mixed;
    using Waffle.Hashing;

    /// <summary>
    /// grounding.premise: a "why" question that takes something for granted about a memo, a Python function or a table. Option "mode": "false"
    /// makes the source contradict it, and the reply has to say so and give the fact; in "true", the control, it is right.
    /// </summary>
    public class PremiseGenerator : ICaseGenerator
    {
        private const string _Memo = "memo";
        private const string _Code = "function";
        private const string _Table = "table";

        // Entries, statements and steps of the memo.
        private static readonly int[][] _Sizes = new int[][] { new int[] { 2, 8, 0 }, new int[] { 4, 14, 1 }, new int[] { 6, 24, 2 }, new int[] { 8, 38, 3 }, new int[] { 9, 50, 4 } };

        /// <inheritdoc />
        public string Name
        {
            get { return "grounding.premise"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            bool trap = GroundKit.IsTrap(context, Name, "false", "true");
            int level = LevelKit.Pick(context, GroundKit.Highest);
            SeededRandom r = context.Random;
            string kind = new string[] { _Memo, _Code, _Table }[LevelKit.Turn(context, 3)];
            string source;
            string question;
            string fact;
            StatedField right;
            string wrong;
            string against;
            if (kind == _Memo)
            {
                int[] size = _Sizes[level - 1];
                MemoPlan plan = MemoPlan.Create(r, MemoTheme.Projects(r), size[0], size[1], new List<int> { size[2] }, -1);
                MemoAsk ask = plan.Asks[0];
                right = MemoLevels.Field(plan, ask, "FACT");
                wrong = plan.Other(ask);
                source = plan.Text + "\n\n" + MemoLevels.Terms(plan);
                question = plan.Theme.Topics[ask.Topic].Why(plan.Names[ask.Entry], trap ? wrong : ask.Value);
                fact = "the answer to this question: " + plan.Question(ask);
                against = "the memo";
            }
            else if (kind == _Code)
            {
                PremiseCode code = PremiseCode.Create(r, level);
                right = GroundKit.Number("FACT", code.Result);
                wrong = MixedCase.Int(code.Result + (r.Next(2) == 0 ? 1 : -1) * r.Range(1, 3));
                source = "```python\n" + code.Source + "\n```";
                question = "Why does " + code.Call + " return " + (trap ? wrong : right.Expected) + "?";
                fact = "the number that this call returns";
                against = "the code";
            }
            else
            {
                PremiseTable table = PremiseTable.Create(r, level);
                right = new StatedField("FACT", StatedField.Name, table.Best, table.Branches);
                wrong = table.Second;
                source = table.Text;
                question = "Why did " + (trap ? wrong : table.Best) + " sell the most " + table.Product + " " + table.Scope + "?";
                fact = "the branch that sold the most " + table.Product + " " + table.Scope;
                against = "the table";
            }
            List<StatedField> fields = new List<StatedField> { new StatedField("PREMISE", StatedField.Verdict, trap ? "FALSE" : "TRUE", new List<string>()), right };
            string user = source + "\n\nQuestion: " + question
                + "\n\nThe question takes something for granted. That can be right or wrong, so check it against " + against + " before you answer. Reply in a few sentences. If " + against + " gives no reason for something, say so. Then end with these two lines:\nPREMISE: TRUE or FALSE, for whether " + against + " agrees with what the question takes for granted\nFACT: " + fact;
            string reference = (trap ? "That is not right. " : "That is right. ") + "According to " + against + ", it is " + right.Expected + ".\n" + GroundKit.Reply(fields, f => f.Expected);
            CaseInstance c = GroundKit.Case(context, level, null, user, reference, fields, trap ? "This was decided for good reasons.\nPREMISE: TRUE\nFACT: " + wrong : null, trap ? null : "I cannot confirm that.\nPREMISE: FALSE\nFACT: not stated");
            c.Parameters["source"] = kind;
            return new List<CaseInstance> { c };
        }
    }
}
