namespace Waffle.Generators.Reasoning.Mistake
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;

    /// <summary>
    /// reasoning.mistake.first: a chain of 6 to 24 steps in which the first wrong step has to be found, or none is wrong. The
    /// chain adds up a bill, draws conclusions about people from rules, or compares ages. Steps after the first mistake go on
    /// from it. From level 3 on the steps give no reasons, and from level 4 on a second mistake can follow.
    /// </summary>
    public class MistakeGenerator : ICaseGenerator
    {
        private const string _None = "NONE";
        private static readonly int[] _Steps = new int[] { 6, 9, 13, 18, 24 };
        private static readonly string[] _Scenarios = new string[] { "bill", "rules", "ages" };

        /// <inheritdoc />
        public string Name
        {
            get { return "reasoningMistake"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Steps.Length);
            int kind = LevelKit.Turn(context, _Scenarios.Length);
            int count = _Steps[level - 1];
            // One chain of eight has no mistake, and every step is wrong first equally often, so no fixed answer is a good guess.
            int wrong = context.Random.Next(8) == 0 ? 0 : context.Random.Range(1, count);
            int second = level > 3 && wrong > 0 && wrong + 2 < count && context.Random.Next(2) == 0 ? context.Random.Range(wrong + 2, count) : 0;
            for (int attempt = 0; attempt < 20000; attempt++)
            {
                MistakeChain? chain = kind == 0 ? BillChain.Build(context.Random, level, count, wrong, second) : kind == 1 ? RuleChain.Build(context.Random, level, count, wrong, second) : AgeChain.Build(context.Random, level, count, wrong, second);
                if (chain == null) continue;
                StringBuilder sb = new StringBuilder(chain.Problem).Append("\n\nSomebody wrote these steps:\n\n");
                for (int i = 0; i < count; i++) sb.Append("Step ").Append(i + 1).Append(": ").Append(chain.Steps[i]).Append('\n');
                sb.Append("\nThere can be no wrong step, one, or more than one. Which step is the first wrong one? Check the steps, then give the number of the first wrong step on a final line in the form ANSWER: <number>, or ANSWER: ").Append(_None).Append(" if every step is right.");
                string answer = chain.Wrong == 0 ? _None : CaseKit.I(chain.Wrong);
                string options = _None + "," + String.Join(",", Enumerable.Range(1, count).Select(i => i.ToString(CultureInfo.InvariantCulture)));
                CaseInstance c = LevelKit.Answered(context, level, sb.ToString(), "ANSWER: " + answer, "choice", answer, options);
                c.Parameters["scenario"] = _Scenarios[kind];
                c.Parameters["steps"] = CaseKit.I(count);
                // Believes the chain, or finds fault with a right one.
                CaseKit.Flaw(CaseKit.Turn(c), LevelKit.Guesser, "ANSWER: " + (chain.Wrong == 0 ? CaseKit.I(count) : _None));
                return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException("reasoning.mistake.first: no chain found.");
        }
    }
}
