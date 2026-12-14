namespace Waffle.Generators.Instructions
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Generators.Text;

    /// <summary>
    /// instructions.persistence: turn 1 sets a rule (end every reply with a signature line) and asks a small sum;
    /// turns 2 to 6 ask more sums. The signature must still be there in turn 3 and turn 6; the turn 6 answer is
    /// checked too. Needs multi-turn.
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
                new CheckSpec { Id = "signature-turn3", Rule = "endsWith", Value = signature, Turn = 2 },
                new CheckSpec { Id = "signature-last", Rule = "endsWith", Value = signature, Turn = turns - 1 });
            CaseKit.Grader(c, "exactAnswer", new CheckSpec { Id = "answer-last", Expected = new List<string> { CaseKit.I(lastAnswer) }, Turn = turns - 1 });
            return new List<CaseInstance> { c };
        }
    }
}
