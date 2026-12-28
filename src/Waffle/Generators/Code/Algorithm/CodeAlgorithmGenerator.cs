namespace Waffle.Generators.Code.Algorithm
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;

    /// <summary>
    /// code.algorithm: a stated problem with an unusual rule and one right answer, from six families. A problem in which a
    /// shortcut gives the right answer is not used. Known-flaw hint: the answer of a shortcut.
    /// </summary>
    public class CodeAlgorithmGenerator : ICaseGenerator
    {
        /// <summary>
        /// Every family.
        /// </summary>
        public static readonly IReadOnlyList<IAlgorithmFamily> Families = new List<IAlgorithmFamily>
        {
            new BlocksFamily(), new ShelfFamily(), new RouteFamily(), new OrderFamily(), new PackingFamily(), new RoomsFamily()
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "codeAlgorithm"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 5);
            IAlgorithmFamily family = Families[LevelKit.Turn(context, Families.Count)];
            for (int attempt = 0; attempt < 5000; attempt++)
            {
                AlgorithmProblem p = family.Build(context.Random, level);
                if (p.Shortcuts.Contains(p.Answer)) continue;
                CaseInstance c = CaseKit.Single(context, null, null, p.Text + "\n\nWork it out step by step if you like. End with a final line in the form ANSWER: <" + p.Asked + ">.", "The rules leave one answer.\nANSWER: " + p.Answer);
                c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                c.Parameters["family"] = family.Id;
                CaseKit.Grader(c, "exactAnswer", CaseKit.Exact("answer", null, Spellings(p.Answer)));
                CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, "The usual way gives the answer.\nANSWER: " + p.Shortcuts[0]);
                return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException("code.algorithm: no suitable problem found for " + family.Id + ".");
        }

        // An order of letters is the same with other separators.
        private static string[] Spellings(string answer)
        {
            return answer.Contains(' ', StringComparison.Ordinal)
                ? new string[] { " ", ", ", ",", "", " -> ", "->", "-", " - ", " > ", " \u2192 ", "\u2192" }.Select(s => answer.Replace(" ", s, StringComparison.Ordinal)).ToArray()
                : new string[] { answer };
        }
    }
}
