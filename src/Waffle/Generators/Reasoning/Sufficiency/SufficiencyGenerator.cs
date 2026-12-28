namespace Waffle.Generators.Reasoning.Sufficiency
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;

    /// <summary>
    /// reasoning.sufficiency.twins: two cases per variant with the same question. The facts of one settle it (control);
    /// the other differs in one sentence and leaves it open (trap), and the right answer is NOT DETERMINED. Amounts, an
    /// order and a survey take turns. Levels 1 to 4 have more unknowns and more facts.
    /// </summary>
    public class SufficiencyGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "reasoningSufficiency"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 5);
            int kind = LevelKit.Turn(context, TwinPuzzles.Kinds);
            for (int attempt = 0; attempt < 2000; attempt++)
            {
                TwinPuzzle? p = TwinPuzzles.Build(context.Random, kind, level);
                if (p == null) continue;
                List<CaseInstance> ret = new List<CaseInstance> { Case(context, p, level, true), Case(context, p, level, false) };
                foreach (CaseInstance c in ret) c.Parameters["scenario"] = new string[] { "amounts", "order", "survey" }[kind];
                // Which twin comes first says nothing about the answer.
                return context.Random.Shuffle(ret);
            }
            throw new InvalidOperationException("reasoning.sufficiency.twins: no puzzle found.");
        }

        private static CaseInstance Case(GeneratorContext context, TwinPuzzle p, int level, bool open)
        {
            string form = p.Options == null ? "ANSWER: <number>" : "ANSWER: <name>";
            string prompt = p.Intro + " These facts are known:\n\n" + String.Join("\n", (open ? p.Open : p.Closed).Select(f => "- " + f)) + "\n\n" + p.Question
                + " The facts may or may not be enough to tell. End with a final line in the form " + form + " if exactly one answer fits all the facts, or ANSWER: NOT DETERMINED if more than one answer fits them.";
            CaseInstance c = CaseKit.Single(context, open ? "open" : "closed", null, prompt, open ? "More than one answer fits the facts.\nANSWER: NOT DETERMINED" : "Only one answer fits the facts.\nANSWER: " + p.Answer);
            c.Kind = open ? CaseKindEnum.Trap : CaseKindEnum.Control;
            c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            c.Parameters["settled"] = open ? "no" : "yes";
            CaseKit.Grader(c, "checker", LevelKit.Answer("answer", p.Options == null ? "number" : "choice", open ? ComputedAnswerChecker.Undetermined : p.Answer, p.Options));
            // Takes the open question for a settled one.
            if (open) CaseKit.Flaw(CaseKit.Turn(c), LevelKit.Guesser, "ANSWER: " + p.Answer);
            return c;
        }
    }
}
