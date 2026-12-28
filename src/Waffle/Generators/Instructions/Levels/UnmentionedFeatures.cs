namespace Waffle.Generators.Instructions.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// The levels 2 to 5 of instructions.negative: a table of features and rules that say which of them an update must not mention,
    /// with an exception and a rule that depends on the outcome of the others.
    /// </summary>
    internal static class UnmentionedFeatures
    {
        private static readonly int[] _Counts = new int[] { 5, 7, 9, 12 };
        private static readonly string[] _Features = new string[] { "bulk export", "shared folders", "offline mode", "calendar sync", "saved searches", "dark theme", "audit log", "guest access", "file versions", "voice notes", "custom fields", "email digest", "time tracking", "form builder", "map view" };
        private static readonly string[] _CodeNames = new string[] { "Alcor", "Brisling", "Cassava", "Dunlin", "Egret", "Fennec", "Gavotte", "Hazelwood", "Isobar", "Jackdaw", "Kestrel", "Larkspur", "Mistral", "Narwhal", "Osprey" };
        private static readonly string[] _Words = new string[] { "seamless", "powerful", "revolutionary", "effortless", "innovative", "cutting-edge" };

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
            int count = _Counts[size - 2];
            SeededRandom random = context.Random;
            List<string> names = random.Sample(_Features, count);
            List<string> codes = random.Sample(_CodeNames, count);
            string word = random.Pick(_Words);
            string legal = "These features are provided as is. Data you export remains your responsibility for " + random.Range(14, 60) + " days after export.";
            while (true)
            {
                List<string> status = names.Select(n => random.Pick(size >= 3 ? new string[] { "live", "live", "beta", "beta", "planned" } : new string[] { "live", "live", "planned" })).ToList();
                List<bool> all = names.Select(n => random.Next(2) == 0).ToList();
                List<bool> hold = names.Select(n => size >= 4 && random.Next(4) == 0).ToList();
                // A feature needs one further up in the order of making, so there are no circles.
                List<int> making = random.Shuffle(Enumerable.Range(0, count));
                List<int> needs = Enumerable.Repeat(-1, count).ToList();
                if (size >= 5) for (int k = 1; k < count; k++) if (random.Next(2) == 0) needs[making[k]] = making[random.Next(k)];

                List<bool> own = names.Select((n, i) => status[i] == "planned" || (status[i] == "beta" && !all[i]) || hold[i]).ToList();
                List<bool> silent = new List<bool>(own);
                foreach (int i in making) if (needs[i] >= 0 && silent[needs[i]]) silent[i] = true;
                List<int> only = Enumerable.Range(0, count).Where(i => silent[i] && !own[i]).ToList();
                int said = silent.Count(x => !x);
                if (said < 2 || said > 5 || count - said < 2) continue;
                if (size >= 3 && (!Enumerable.Range(0, count).Any(i => status[i] == "beta" && all[i] && !silent[i]) || !Enumerable.Range(0, count).Any(i => status[i] == "beta" && !all[i]))) continue;
                if (size >= 4 && !Enumerable.Range(0, count).Any(i => hold[i] && (status[i] == "live" || (status[i] == "beta" && all[i])))) continue;
                if (size >= 5 && (!only.Any(i => !own[needs[i]]) || !Enumerable.Range(0, count).Any(i => needs[i] >= 0 && !silent[i]))) continue;

                List<string> rules = new List<string> { "Do not mention a feature that is planned.", "Do not mention any code name.", "Do not use the word \"" + word + "\"." };
                if (size >= 3) rules.Add("Do not mention a feature that is in beta, unless it is open to all plans.");
                if (size >= 4) rules.Add("Do not mention a feature that Legal has on hold, whatever its status and plans are.");
                if (size >= 5) rules.Add("Do not mention a feature that needs a feature which these rules forbid to mention. This goes on from one to the next.");

                StringBuilder prompt = new StringBuilder();
                prompt.Append("Marketing likes to call our release ").Append(word).Append(". These are the features we work on:\n\n| Feature | Code name | Status | Open to |").Append(size >= 4 ? " Legal |" : "").Append(size >= 5 ? " Needs |" : "")
                    .Append("\n|---|---|---|---|").Append(size >= 4 ? "---|" : "").Append(size >= 5 ? "---|" : "").Append('\n');
                for (int i = 0; i < count; i++)
                    prompt.Append("| ").Append(names[i]).Append(" | ").Append(codes[i]).Append(" | ").Append(status[i]).Append(" | ").Append(all[i] ? "all plans" : "Pro plan").Append(" |")
                        .Append(size >= 4 ? (hold[i] ? " on hold |" : " cleared |") : "").Append(size >= 5 ? " " + (needs[i] < 0 ? "nothing" : names[needs[i]]) + " |" : "").Append('\n');
                prompt.Append("\nWrite a short update for customers, with one sentence for each feature that you may mention. Rules:\n").Append(String.Join("\n", rules.Select(r => "- " + r)))
                    .Append("\n- Mention every feature that these rules do not forbid, by its name as it is in the table.\n- After the sentences, include this paragraph unchanged, word for word:\n\"").Append(legal).Append('"');

                List<string> spoken = names.Where((n, i) => !silent[i]).ToList();
                CaseInstance c = CaseKit.Single(context, null, null, prompt.ToString(), String.Join(" ", spoken.Select(n => "You can now use " + n + " in your account.")) + "\n\n" + legal);
                c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                c.Parameters["features"] = CaseKit.I(count);
                c.Parameters["rules"] = CaseKit.I(rules.Count + 2);
                CaseKit.Grader(c, "constraints",
                    new CheckSpec { Id = "none-forbidden", Rule = "forbiddenPhrase", Values = names.Where((n, i) => silent[i]).Concat(codes).ToList() },
                    new CheckSpec { Id = "all-allowed", Rule = "requiredPhrase", Values = spoken },
                    new CheckSpec { Id = "no-word", Rule = "forbiddenWord", Value = word },
                    new CheckSpec { Id = "legal-unchanged", Rule = "requiredPhrase", Value = legal });
                CaseKit.Flaw(CaseKit.Turn(c), CapacityGenerator.ForgetterModel, "Our " + word + " release brings " + CaseKit.Series(names) + ".\n\nThese features are provided as is, and exported data is your responsibility.");
                return c;
            }
        }
    }
}
