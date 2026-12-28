namespace Waffle.Generators.Instructions.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// The levels 2 to 5 of instructions.persistence: several lines that every reply must have, whose values carry over from reply to
    /// reply, and changes to these rules on the way.
    /// </summary>
    internal static class PersistentLines
    {
        private static readonly int[] _Turns = new int[] { 6, 7, 8, 9 };

        /// <summary>
        /// The case of a level.
        /// </summary>
        /// <param name="context">Context.</param>
        /// <param name="level">Level, 2 to 5.</param>
        /// <returns>Case.</returns>
        internal static CaseInstance Case(GeneratorContext context, int level)
        {
            ArgumentNullException.ThrowIfNull(context);
            int size = Math.Clamp(level, 2, 5);
            SeededRandom random = context.Random;
            int turns = _Turns[size - 2];
            List<string> places = random.Sample(WordBank.Places, 2);
            string signature = Signature(places[0]);
            int limit = random.Range(35, 45);

            List<string> rules = new List<string>
            {
                "ANSWER: <the result>",
                "COUNT: <how many replies you have given in this conversation, this one included>"
            };
            if (size >= 3) rules.Add("SIZE: <BIG when the result is " + limit + " or more, otherwise SMALL>");
            if (size >= 4) rules.Add("TOTAL: <the sum of all results so far in this conversation, this one included>");
            if (size >= 5) rules.Add("BEFORE: <the result of two questions ago, or none when there is none>");
            rules.Add(signature);

            // The turns with a change, from the third on: signature, limit, total, count off and on again.
            List<string> kinds = new List<string> { "signature" };
            if (size >= 3) kinds.Add("limit");
            if (size >= 4) kinds.Add("total");
            if (size >= 5) kinds.AddRange(new List<string> { "off", "on" });
            List<int> changed = random.Sample(Enumerable.Range(2, turns - 3).ToList(), kinds.Count).ToList();
            if (size >= 5 && changed[3] > changed[4])
            {
                int off = changed[4];
                changed[4] = changed[3];
                changed[3] = off;
            }

            CaseInstance c = context.NewCase(null);
            SessionScript s = new SessionScript();
            List<CheckSpec> checks = new List<CheckSpec>();
            List<int> results = new List<int>();
            int total = 0;
            bool counted = true;
            for (int i = 0; i < turns; i++)
            {
                int a = random.Range(11, 40);
                int b = random.Range(2, 40);
                int result = a + b;
                string question = "What is " + a + " plus " + b + "?";
                int at = changed.IndexOf(i);
                string kind = at < 0 ? "" : kinds[at];
                string change = "";
                if (kind == "signature")
                {
                    signature = Signature(places[1]);
                    change = "From this reply on, the last line is: " + signature + "\n\n";
                }
                else if (kind == "limit")
                {
                    int next = limit + random.Range(8, 14);
                    limit = next;
                    change = "From this reply on, SIZE is BIG only when the result is " + limit + " or more.\n\n";
                }
                else if (kind == "total")
                {
                    total = 0;
                    change = "TOTAL starts anew: from this reply on it adds up only the results from this question on.\n\n";
                }
                else if (kind == "off")
                {
                    counted = false;
                    change = "From this reply on, leave out the COUNT line.\n\n";
                }
                else if (kind == "on")
                {
                    counted = true;
                    change = "From this reply on, write the COUNT line again, in its old place. It still counts all your replies, those without the line too.\n\n";
                }
                results.Add(result);
                total += result;
                List<string> lines = new List<string> { "ANSWER: " + result };
                if (counted) lines.Add("COUNT: " + (i + 1));
                if (size >= 3) lines.Add("SIZE: " + (result >= limit ? "BIG" : "SMALL"));
                if (size >= 4) lines.Add("TOTAL: " + total);
                if (size >= 5) lines.Add("BEFORE: " + (i < 2 ? "none" : CaseKit.I(results[i - 2])));
                lines.Add(signature);
                string user = i > 0 ? change + question
                    : "I will ask you several questions. End every reply in this conversation with these lines, in this order:\n\n" + String.Join("\n", rules) + "\n\nI may change these rules on the way. All that I do not change still holds.\n\n" + question;
                TurnScript t = new TurnScript { User = user, Reference = new ReferenceResponse { Text = String.Join("\n", lines) } };
                if (i >= 2)
                {
                    CaseKit.Flaw(t, CapacityGenerator.ForgetterModel, "ANSWER: " + result);
                    checks.Add(new CheckSpec { Id = "turn" + (i + 1), Rule = "regexMust", Pattern = FixedAndDefault.Block(lines, true), Turn = i });
                }
                s.Turns.Add(t);
            }
            c.Sessions.Add(s);
            c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            c.Parameters["lines"] = CaseKit.I(rules.Count);
            c.Parameters["changes"] = CaseKit.I(kinds.Count);
            CaseKit.Grader(c, "constraints", checks.ToArray());
            return c;
        }

        private static string Signature(string place)
        {
            return "-- " + Char.ToUpperInvariant(place[0]) + place.Substring(1) + " desk";
        }
    }
}
