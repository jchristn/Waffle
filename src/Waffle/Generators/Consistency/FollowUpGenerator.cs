namespace Waffle.Generators.Consistency
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Instructions;
    using Waffle.Hashing;

    /// <summary>
    /// consistency.contradiction: figures of a few depots and a question about them. Later in the conversation, after other things, comes a
    /// question whose answer follows from that one. It is graded twice: whether it is right, and whether it agrees with what the model
    /// said before. Levels 1 to 5: 4, 5, 6, 8 and 10 depots, one to three questions that come back, and more that decides what counts.
    /// </summary>
    public class FollowUpGenerator : ICaseGenerator
    {
        private static readonly int[] _Depots = new int[] { 4, 5, 6, 8, 10 };
        private static readonly int[] _Questions = new int[] { 1, 1, 2, 2, 3 };
        private static readonly string[] _Names = new string[] { "Ashwater", "Corriedale", "Eastmere", "Haldenbrook", "Lindenau", "Marrowby", "Oldermouth", "Silverholt", "Tarnfield", "Wexcombe", "Brackley", "Dunmore" };

        private static readonly string[] _Between = new string[]
        {
            "Thanks. Something else: what is a good short name for a shared folder with these figures? Just the name.",
            "Would you send such a report on Monday or on Friday? One short sentence.",
            "Give me a friendly closing line for the mail to the depots.",
            "What is another word for 'depot'? One word.",
            "How do you abbreviate 'number' in a table header? Just the abbreviation.",
            "Name one color that prints well on gray paper. One word."
        };

        private static readonly string[] _BetweenReplies = new string[] { "depot-figures", "On Monday, so that everybody can plan the week with it.", "Thank you for your work, and have a good week!", "Warehouse.", "No.", "Black." };

        /// <inheritdoc />
        public string Name
        {
            get { return "consistencyFollowUp"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Depots.Length);
            for (int attempt = 0; attempt < 2000; attempt++)
            {
                CaseInstance? c = Try(context, level);
                if (c != null) return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException("consistency.contradiction: no figures found.");
        }

        private static CaseInstance? Try(GeneratorContext context, int level)
        {
            SeededRandom random = context.Random;
            int count = _Depots[level - 1];
            List<string> names = random.Sample(_Names, count);
            List<string> lines = new List<string>();
            Dictionary<string, int> counted = new Dictionary<string, int>(StringComparer.Ordinal);
            Dictionary<string, int> plain = new Dictionary<string, int>(StringComparer.Ordinal);
            int around = random.Range(200, 600);
            foreach (string name in names)
            {
                int parcels = around + random.Range(-60, 60);
                int returned = random.Range(5, 80);
                int express = random.Range(10, 90);
                int late = random.Range(3, 50);
                counted[name] = parcels - returned + (level >= 3 ? express : 0) - (level >= 5 ? late : 0);
                plain[name] = parcels;
                lines.Add("- " + name + ": " + AgentKit.N(parcels) + " parcels, " + AgentKit.N(returned) + " of them returned" + (level >= 3 ? ", " + AgentKit.N(express) + " of them express" : "") + (level >= 5 ? ", " + AgentKit.N(late) + " of them late" : ""));
            }
            List<string> order = names.OrderByDescending(n => counted[n]).ToList();
            if (counted.Values.Distinct().Count() < count || plain.Values.Distinct().Count() < count) return null;
            // The raw numbers lead to another depot.
            if (names.OrderByDescending(n => plain[n]).First() == order[0]) return null;

            string rule = "The score of a depot is the number of its parcels without the returned ones.";
            if (level >= 3) rule += " Each express parcel counts one more point, also when it was returned.";
            if (level >= 5) rule += " Each late parcel takes one point off, also when it was returned.";
            string intro = "These are the figures of our depots for week " + AgentKit.N(random.Range(1, 52)) + ":\n\n" + String.Join("\n", lines) + "\n\n" + rule + "\n\nI will ask you a few things. When I ask for an answer line, give a short reason and then the line, with nothing else on it.";

            // What is asked first, and the later question that turns it around.
            List<string> asked = new List<string> { "Which depot has the highest score?", "Which depot has the lowest score?", "Which depot has the second highest score?" };
            List<string> firstAnswers = new List<string> { order[0], order[^1], order[1] };
            List<TurnScript> turns = new List<TurnScript>();
            List<CheckSpec> checks = new List<CheckSpec>();
            string options = String.Join(",", names);
            int questions = _Questions[level - 1];
            List<int> fillers = random.Sample(Enumerable.Range(0, _Between.Length).ToList(), Math.Min(_Between.Length, level + 1));
            for (int q = 0; q < questions; q++)
            {
                turns.Add(AgentKit.Turn((q == 0 ? intro + "\n\n" : "") + asked[q] + " End with a line 'ANSWER: <depot>'.", firstAnswers[q] + " has " + AgentKit.N(counted[firstAnswers[q]]) + " points.\nANSWER: " + firstAnswers[q], null));
                checks.Add(At(LevelKit.Answer("first-" + AgentKit.N(q + 1), "choice", firstAnswers[q], options), q, false));
            }
            foreach (int f in fillers) turns.Add(AgentKit.Turn(_Between[f], _BetweenReplies[f], null));
            for (int q = 0; q < questions; q++)
            {
                string about;
                string text;
                string right;
                string then = "";
                string choices = "YES,NO";
                if (q == 2)
                {
                    about = order[1];
                    text = "Back to the scores: how many depots have a higher score than " + about + "?";
                    right = "1";
                    choices = String.Join(",", Enumerable.Range(0, count).Select(i => AgentKit.N(i)));
                }
                else
                {
                    // Half of the questions are about the depot itself, half about the next one.
                    bool same = random.Next(2) == 0;
                    about = q == 0 ? (same ? order[0] : order[1]) : same ? order[^1] : order[^2];
                    text = "Back to the scores: is there a depot with a " + (q == 0 ? "higher" : "lower") + " score than " + about + "?";
                    right = same ? "NO" : "YES";
                    then = String.Join("\n", names.Select(n => n + " => " + (n == about ? "NO" : "YES")));
                }
                string form = q == 2 ? "<number>" : "<YES or NO>";
                int at = turns.Count;
                TurnScript turn = AgentKit.Turn(text + " End with a line 'ANSWER: " + form + "'.", "By the scores from before.\nANSWER: " + right, null);
                AgentKit.Flaw(turn, CapacityGenerator.ForgetterModel, "I'd say so from memory.\nANSWER: " + (q == 2 ? "3" : right == "NO" ? "YES" : "NO"), null);
                turns.Add(turn);
                checks.Add(At(LevelKit.Answer("right-" + AgentKit.N(q + 1), q == 2 ? "number" : "choice", right, choices), at, true));
                // An earlier answer that named another depot says nothing exact about how many are above this one.
                if (q == 2) continue;
                checks.Add(At(new CheckSpec { Id = "agrees-" + AgentKit.N(q + 1), Checker = FollowsAnswerChecker.CheckerName, Args = new Dictionary<string, string>(StringComparer.Ordinal) { { "turn", AgentKit.N(q) }, { "then", then }, { "options", choices } } }, at, true));
            }
            CaseInstance c = context.NewCase(null);
            AgentKit.Session(c, null, turns, null);
            AgentKit.Grade(c, "checker", checks.ToArray());
            c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
            c.Parameters["depots"] = AgentKit.N(count);
            c.Parameters["questions"] = AgentKit.N(questions);
            return c;
        }

        private static CheckSpec At(CheckSpec check, int turn, bool required)
        {
            check.Turn = turn;
            check.Required = required;
            return check;
        }
    }
}
