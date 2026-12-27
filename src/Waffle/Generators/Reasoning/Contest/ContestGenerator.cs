namespace Waffle.Generators.Reasoning.Contest
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;

    /// <summary>
    /// reasoning.contest.math: competition-style problems from 16 families in number theory, counting, probability,
    /// sequences, algebra and geometry. The answer is a whole number or a fraction. Levels 1 to 4 make the problem of a
    /// family harder in kind, not only in size; level 5 joins the answers of three problems of levels 3 and 4.
    /// </summary>
    public class ContestGenerator : ICaseGenerator
    {
        private static readonly IReadOnlyList<IContestFamily> _Families = new List<IContestFamily>
        {
            new RemainderFamily(), new ArrangementFamily(), new UrnFamily(), new ProgressionFamily(), new PolygonFamily(), new CongruenceFamily(), new PathFamily(), new DiceFamily(),
            new RecurrenceFamily(), new TriangleFamily(), new DivisorFamily(), new SolutionFamily(), new DiagonalFamily(), new DigitFamily(), new RootFamily(), new ColoringFamily()
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "reasoningContest"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 5);
            string end = "\n\nWork it out, then give the exact ";
            if (level < 5)
            {
                IContestFamily family = _Families[LevelKit.Turn(context, _Families.Count)];
                ContestProblem p = family.Build(context.Random, level);
                string form = p.Fraction ? "value as a fraction on a final line in the form ANSWER: <numerator>/<denominator>." : "number on a final line in the form ANSWER: <number>.";
                CaseInstance c = LevelKit.Answered(context, level, p.Text + end + form, "ANSWER: " + p.Answer, "number", p.Answer, null);
                c.Parameters["family"] = family.Name;
                CaseKit.Flaw(CaseKit.Turn(c), LevelKit.Guesser, "ANSWER: " + p.Slip);
                return new List<CaseInstance> { c };
            }
            List<IContestFamily> three = context.Random.Sample(_Families.Where(f => f.Name != "urn" && f.Name != "dice" && f.Name != "roots").ToList(), 3);
            List<ContestProblem> parts = three.Select((f, i) => f.Build(context.Random, i == 0 ? 4 : 3)).ToList();
            int modulus = context.Random.Pick(new int[] { 997, 991, 983, 977, 971 });
            long answer = Join(parts.Select(p => p.Top).ToList(), modulus);
            string prompt = String.Join("\n\n", parts.Select((p, i) => "Problem " + "ABC"[i] + ": " + p.Text)) + "\n\nLet A, B and C be the answers to the three problems. What is the remainder when A + 2 * B + 3 * C is divided by " + modulus + "?" + end + "number on a final line in the form ANSWER: <number>.";
            CaseInstance joined = LevelKit.Answered(context, level, prompt, "A = " + parts[0].Answer + ", B = " + parts[1].Answer + ", C = " + parts[2].Answer + ".\nANSWER: " + answer, "number", CaseKit.I(answer), null);
            joined.Parameters["family"] = String.Join("+", three.Select(f => f.Name));
            CaseKit.Flaw(CaseKit.Turn(joined), LevelKit.Guesser, "ANSWER: " + (answer + 1));
            return new List<CaseInstance> { joined };
        }

        private static long Join(List<long> parts, int modulus)
        {
            long sum = parts[0] + 2 * parts[1] + 3 * parts[2];
            return (sum % modulus + modulus) % modulus;
        }
    }
}
