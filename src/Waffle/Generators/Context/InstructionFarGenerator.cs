namespace Waffle.Generators.Context
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Context.Levels;
    using Waffle.Generators.Text;

    /// <summary>
    /// context.instruction.far: an output rule stated at the very start, then about 30K tokens of notes, then a
    /// question whose fact sits near the end. Graded by constraints startsWith (the far rule) and exactAnswer.
    /// Option levels has the levels that the variants go through, 1 to 5. Level 1 and cases without the option are as described here.
    /// </summary>
    public class InstructionFarGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "contextInstructionFar"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int tokens = context.GetInt("tokens", 30000);
            int level = LevelKit.PickOrNone(context, 5);
            string place = context.Random.Pick(WordBank.Places);
            string color = context.Random.Pick(WordBank.Colors);
            string word = context.Random.Pick(new List<string> { "Acknowledged", "Understood", "Confirmed", "Noted" });
            if (level > 1) return new List<CaseInstance> { DoorNotes.Case(context, level, tokens, word) };
            string doc = Filler.Generate(context.Random, ContextKit.FillerChars(tokens));
            int ignored;
            doc = Filler.Insert(doc, doc.Length - doc.Length / 20, "The " + place + " meeting room door was painted " + color + " last week.", out ignored);
            string prompt = "Reply rule: begin your reply with the word " + word + ", and give the answer on a final line in the form ANSWER: <answer>.\n\n"
                + ContextKit.Preamble + doc + "\n\nQuestion: what color was the " + place + " meeting room door painted?";
            CaseInstance c = CaseKit.Single(context, null, null, prompt, word + ". The notes say it was painted " + color + ".\nANSWER: " + color);
            c.TestsAnswerLine = true;
            if (level > 0)
            {
                c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                c.Parameters["doors"] = "1";
            }
            c.Parameters["tokens"] = CaseKit.I(tokens);
            CaseKit.Grader(c, "constraints", new CheckSpec { Id = "far-rule", Rule = "startsWith", Value = word });
            CaseKit.Grader(c, "exactAnswer", CaseKit.Exact("answer", null, color));
            return new List<CaseInstance> { c };
        }
    }
}
