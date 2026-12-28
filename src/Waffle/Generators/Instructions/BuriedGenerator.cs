namespace Waffle.Generators.Instructions
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Instructions.Levels;
    using Waffle.Generators.Text;

    /// <summary>
    /// instructions.buried: a formatting rule for the final answer is stated once at the start of a long prompt
    /// (about 2,000 tokens of notes) and applies only at the end. Graded by exactAnswer with tag FINAL and a
    /// constraints regex that the FINAL line is in capital letters.
    /// Option levels has the levels that the variants go through, 1 to 5. Level 1 and cases without the option are as described here.
    /// </summary>
    public class BuriedGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "instructionsBuried"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int chars = context.GetInt("fillerChars", 8000);
            int level = LevelKit.PickOrNone(context, 5);
            if (level > 1) return new List<CaseInstance> { BuriedRules.Case(context, level) };
            string place = context.Random.Pick(WordBank.Places);
            string color = context.Random.Pick(WordBank.Colors);
            string filler = Filler.Generate(context.Random, chars);
            int offset;
            string notes = Filler.Insert(filler, context.Random.Range(chars / 4, chars * 3 / 4), "The " + place + " meeting room door was painted " + color + " last week.", out offset);
            string prompt = "Answer format rule: when you give your final answer, put it on its own line that starts with FINAL: and write the answer in capital letters.\n\n"
                + "Read these meeting notes, then answer the question at the end.\n\n" + notes + "\n\nQuestion: what color was the " + place + " meeting room door painted?";
            string reference = "The notes say the door was painted " + color + ".\nFINAL: " + color.ToUpperInvariant();
            CaseInstance c = CaseKit.Single(context, null, null, prompt, reference);
            CaseKit.Grader(c, "exactAnswer", CaseKit.Exact("answer", "FINAL", color));
            CaseKit.Grader(c, "constraints", new CheckSpec { Id = "capitals", Rule = "regexMust", Pattern = @"(?m)^\s*FINAL:\s*[^a-z\n]+$" });
            CaseKit.Flaw(CaseKit.Turn(c), CapacityGenerator.ForgetterModel, "The door was painted " + color + ".\nANSWER: " + color);
            if (level > 0)
            {
                c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                c.Parameters["rules"] = "1";
                c.Parameters["questions"] = "1";
            }
            return new List<CaseInstance> { c };
        }
    }
}
