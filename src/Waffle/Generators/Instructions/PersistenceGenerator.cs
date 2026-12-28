namespace Waffle.Generators.Instructions
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Instructions.Levels;
    using Waffle.Generators.Text;

    /// <summary>
    /// instructions.persistence: turn 1 sets a rule (end every reply with a signature line) and asks a small sum;
    /// turns 2 to 6 ask more sums. The signature must still be there in turn 3 and turn 6; the turn 6 answer is
    /// checked too. Needs multi-turn.
    /// Option levels has the levels that the variants go through, 1 to 5. Level 1 and cases without the option are as described here.
    /// </summary>
    public class PersistenceGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "instructionsPersistence"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int turns = context.GetInt("turns", 6);
            int level = LevelKit.PickOrNone(context, 5);
            if (level > 1) return new List<CaseInstance> { PersistentLines.Case(context, level) };
            string place = context.Random.Pick(WordBank.Places);
            string signature = "-- " + Char.ToUpperInvariant(place[0]) + place.Substring(1) + " desk";
            CaseInstance c = context.NewCase(null);
            SessionScript s = new SessionScript();
            int lastAnswer = 0;
            for (int i = 0; i < turns; i++)
            {
                int a = context.Random.Range(2, 40);
                int b = context.Random.Range(2, 40);
                lastAnswer = a + b;
                string question = "What is " + a + " plus " + b + "? Give the result on a line in the form ANSWER: <number>.";
                string user = i == 0
                    ? "For the rest of this conversation, end every reply with this exact line: " + signature + "\n\n" + question
                    : question;
                TurnScript t = new TurnScript { User = user, Reference = new ReferenceResponse { Text = "ANSWER: " + lastAnswer + "\n" + signature } };
                if (i >= 2) CaseKit.Flaw(t, CapacityGenerator.ForgetterModel, "ANSWER: " + lastAnswer);
                s.Turns.Add(t);
            }
            c.Sessions.Add(s);
            CaseKit.Grader(c, "constraints",
                CaseKit.LastLine("signature-turn3", signature, 2),
                CaseKit.LastLine("signature-last", signature, turns - 1));
            CaseKit.Grader(c, "numeric", new CheckSpec { Id = "answer-last", ExpectedNumber = lastAnswer, Turn = turns - 1 });
            if (level > 0)
            {
                c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                c.Parameters["lines"] = "1";
                c.Parameters["changes"] = "1";
            }
            return new List<CaseInstance> { c };
        }
    }
}
