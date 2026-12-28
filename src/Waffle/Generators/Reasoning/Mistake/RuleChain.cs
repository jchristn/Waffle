namespace Waffle.Generators.Reasoning.Mistake
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// Conclusions about people from facts and rules. A right step follows by one rule from the facts and the steps before it.
    /// A wrong one does not follow at all; most of the time one condition of its rule is missing.
    /// </summary>
    internal static class RuleChain
    {
        private static readonly string[] _Properties = new string[]
        {
            "wears a red badge", "works at night", "speaks Danish", "keeps a logbook", "lives on the island", "sings in the choir", "drives the van", "can open the store", "gets a locker", "knows the alarm code", "attends the briefing",
            "answers the phone", "trains newcomers", "checks the meters", "has a parking space", "may sign orders", "carries a radio", "joins the summer trip"
        };

        private static readonly int[] _People = new int[] { 4, 4, 6, 6, 8 };
        private static readonly int[] _Basic = new int[] { 4, 5, 6, 6, 7 };
        private static readonly int[] _Derived = new int[] { 4, 5, 6, 8, 10 };

        internal static MistakeChain? Build(SeededRandom random, int level, int count, int wrong, int second)
        {
            int people = _People[level - 1];
            int basic = _Basic[level - 1];
            int all = basic + _Derived[level - 1];
            List<string> names = random.Sample(WordBank.Names, people);
            List<string> properties = random.Sample(_Properties, all);
            // Partners are pairs: 0 and 1, 2 and 3.
            List<PersonRule> rules = new List<PersonRule>();
            for (int then = basic; then < all; then++)
                for (int i = 0; i < 2; i++)
                {
                    bool partner = level > 1 && random.Next(3) == 0;
                    List<int> own = random.Sample(Enumerable.Range(Math.Max(0, then - basic - 2), Math.Min(then, basic + 2)).ToList(), partner ? random.Range(1, 2) : random.Range(2, level > 3 ? 3 : 2));
                    PersonRule rule = new PersonRule(own, partner ? random.Next(then) : -1, then);
                    // A second rule that says no more than the first is confusing and adds nothing.
                    if (i == 1 && (Includes(rules[rules.Count - 1], rule) || Includes(rule, rules[rules.Count - 1]))) return null;
                    rules.Add(rule);
                }
            bool[,] known = new bool[people, all];
            List<string> facts = new List<string>();
            for (int p = 0; p < people; p++)
                for (int b = 0; b < all; b++)
                    if (random.Next(b < basic ? 2 : 12) == 0)
                    {
                        known[p, b] = true;
                        facts.Add(names[p] + " " + properties[b] + ".");
                    }
            bool[,] closure = Close(known, rules, people);
            List<string> steps = new List<string>();
            for (int step = 1; step <= count; step++)
            {
                bool slip = step == wrong || step == second;
                // Right steps as [person, property, rule]; wrong ones with the rule that they misuse.
                List<int[]> open = new List<int[]>();
                for (int p = 0; p < people; p++)
                    for (int r = 0; r < rules.Count; r++)
                    {
                        if (known[p, rules[r].Then]) continue;
                        int missing = rules[r].Missing(known, p, p ^ 1);
                        if (slip ? missing == 1 && !closure[p, rules[r].Then] : missing == 0) open.Add(new int[] { p, rules[r].Then, r });
                    }
                if (open.Count < 1) return null;
                int[] chosen = random.Pick(open);
                known[chosen[0], chosen[1]] = true;
                if (slip) closure = Close(known, rules, people);
                steps.Add(names[chosen[0]] + " " + properties[chosen[1]] + (level < 3 ? " (rule " + (chosen[2] + 1) + ")." : "."));
            }
            StringBuilder sb = new StringBuilder("These facts are known about ").Append(CaseKit.Series(names.Order(StringComparer.Ordinal).ToList())).Append(":\n\n");
            foreach (string f in random.Shuffle(facts)) sb.Append("- ").Append(f).Append('\n');
            for (int p = 0; p < people; p += 2) sb.Append("- ").Append(names[p]).Append(" and ").Append(names[p + 1]).Append(" are partners.\n");
            sb.Append("\nThese rules hold:\n\n");
            for (int r = 0; r < rules.Count; r++) sb.Append(r + 1).Append(". ").Append(Say(rules[r], properties)).Append('\n');
            sb.Append("\nEach step draws a conclusion. A step is right when it must be true if the facts, the rules and all steps before it are true. Otherwise it is wrong, also when it could be true. A step that follows from a wrong step before it is not wrong itself.");
            return new MistakeChain(sb.ToString(), steps, wrong);
        }

        // Whether every case of the narrow rule is a case of the wide one, which has the same conclusion.
        private static bool Includes(PersonRule wide, PersonRule narrow)
        {
            return wide.Own.All(o => narrow.Own.Contains(o)) && (wide.Partner < 0 || wide.Partner == narrow.Partner);
        }

        private static bool[,] Close(bool[,] known, List<PersonRule> rules, int people)
        {
            bool[,] ret = (bool[,])known.Clone();
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (PersonRule r in rules)
                    for (int p = 0; p < people; p++)
                    {
                        if (ret[p, r.Then] || r.Missing(ret, p, p ^ 1) > 0) continue;
                        ret[p, r.Then] = true;
                        changed = true;
                    }
            }
            return ret;
        }

        private static string Say(PersonRule rule, List<string> properties)
        {
            string who = CaseKit.Series(rule.Own.Select(o => properties[o]).ToList());
            return "Everybody who " + who + (rule.Partner >= 0 ? ", and whose partner " + properties[rule.Partner] + "," : "") + " " + Also(properties[rule.Then]) + ".";
        }

        // "can also open the store", but "also drives the van".
        private static string Also(string property)
        {
            string verb = property.Split(' ')[0];
            return verb == "can" || verb == "may" ? verb + " also" + property.Substring(verb.Length) : "also " + property;
        }
    }
}
