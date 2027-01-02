namespace Waffle.Generators.Grounding
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Grounding.Levels;
    using Waffle.Generators.Grounding.Sources;
    using Waffle.Generators.Grounding.Stated;
    using Waffle.Generators.Mixed;
    using Waffle.Hashing;

    /// <summary>
    /// grounding.amendment: the rules of a library and dated amendments that change single sections, bring the original one back or withdraw
    /// another amendment. What applies on a day? Higher levels have more amendments, rules for two groups, changes by an amount, amendments that
    /// end, and withdrawals that are withdrawn.
    /// </summary>
    public class AmendmentGenerator : ICaseGenerator
    {
        // Name, unit, lowest and highest value.
        private static readonly string[][] _Sections = new string[][]
        {
            new string[] { "loan period", "days", "14", "42" }, new string[] { "loan limit", "items", "6", "40" }, new string[] { "number of renewals", "renewals", "2", "9" },
            new string[] { "time that a reservation is held", "days", "4", "20" }, new string[] { "late fee", "cents per day", "10", "75" }, new string[] { "longest booking of a study room", "minutes", "45", "240" },
            new string[] { "printing allowance", "pages per month", "20", "150" }, new string[] { "number of guest passes", "passes per year", "4", "24" }, new string[] { "rental of a locker", "weeks", "3", "20" }
        };

        private static readonly string[] _Towns = new string[] { "Alder", "Brookfield", "Cedarholm", "Dunmore", "Fairview", "Granby", "Hollin", "Kingsley", "Linden", "Marlow", "Oakham", "Penrose" };

        // Sections, amendments and questions.
        private static readonly int[][] _Sizes = new int[][] { new int[] { 4, 1, 1 }, new int[] { 5, 2, 1 }, new int[] { 6, 4, 2 }, new int[] { 7, 5, 2 }, new int[] { 8, 7, 3 } };

        /// <inheritdoc />
        public string Name
        {
            get { return "grounding.amendment"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, GroundKit.Highest);
            SeededRandom r = context.Random;
            int[] size = _Sizes[level - 1];
            for (int attempt = 0; attempt < 20000; attempt++)
            {
                List<int> sections = r.Sample(Enumerable.Range(0, _Sections.Length).ToList(), size[0]);
                int[][] original = sections.Select(s => Original(r, s, level > 2)).ToArray();
                List<int> asked = r.Sample(Enumerable.Range(0, size[0]).ToList(), size[2]);
                List<int> who = asked.Select(a => r.Next(2)).ToList();
                List<PolicyAmendment>? amendments = Amendments(r, level, size[1], sections, asked);
                if (amendments == null) continue;
                int day = r.Range(level < 2 ? 40 : 200, 350);
                int[][]? now = Apply(original, amendments, amendments.Select((a, i) => InForce(amendments, i, day)).ToList());
                // Somebody who does not notice ends and withdrawals applies everything that has started.
                int[][]? careless = Apply(original, amendments, amendments.Select(a => a.Start <= day).ToList());
                if (now == null || careless == null) continue;
                List<int> right = asked.Select((a, i) => now[a][who[i]]).ToList();
                List<int> wrong = asked.Select((a, i) => careless[a][who[i]]).ToList();
                if (level < 3) wrong = asked.Select((a, i) => original[a][who[i]]).ToList();
                if (right.SequenceEqual(wrong) || Enumerable.Range(0, right.Count).All(i => right[i] == original[asked[i]][who[i]])) continue;
                if (level > 4 && !amendments.Exists(a => a.Withdraws > 0 && amendments[a.Withdraws - 1].Withdraws > 0 && amendments[a.Withdraws - 1].Start <= day && a.Start <= day)) continue;
                return new List<CaseInstance> { Case(context, level, sections, original, amendments, day, asked, who, right, wrong) };
            }
            throw new InvalidOperationException(Name + ": no policy found.");
        }

        private static CaseInstance Case(GeneratorContext context, int level, List<int> sections, int[][] original, List<PolicyAmendment> amendments, int day, List<int> asked, List<int> who, List<int> right, List<int> wrong)
        {
            SeededRandom r = context.Random;
            bool groups = level > 2;
            int year = r.Range(2027, 2039);
            string town = r.Pick(_Towns);
            List<string> texts = amendments.Select((a, i) => "Amendment " + (i + 1) + ". " + a.Period(year) + " " + String.Join(" ", a.Changes.Select(c => Write(sections, c, groups)).Append(a.Withdraws > 0 ? "Amendment " + a.Withdraws + " is withdrawn." : "").Where(t => t.Length > 0))).ToList();
            if (level > 3) texts = r.Shuffle(texts);
            string user = "RULES OF THE " + town.ToUpperInvariant() + " LIBRARY (original text of " + GroundKit.Date(year - 1, r.Range(200, 340)) + ")\n\n"
                + String.Join("\n", sections.Select((s, i) => "Section " + (i + 1) + ". " + GroundKit.Capital(_Sections[s][0]) + ": " + Quantity(s, original[i][0]) + (!groups ? "." : original[i][0] == original[i][1] ? " for adults and for students." : " for adults, " + Quantity(s, original[i][1]) + " for students.")))
                + "\n\nAMENDMENTS\n\n" + String.Join("\n\n", texts)
                + "\n\nHOW TO READ THEM\n\nAn amendment is in force on a day if it has started by then, has not ended before that day, and is not withdrawn by another amendment that is in force on that day. To find what applies on a day, take the original text and apply the amendments that are in force on that day, in the order of their start dates. The first and the last day count."
                + "\n\nWhat applies on " + GroundKit.Date(year, day) + "?\n" + String.Join("\n", asked.Select((a, i) => (i + 1) + ". The " + _Sections[sections[a]][0] + (groups ? who[i] == 0 ? " for adults" : " for students" : "") + ", in " + _Sections[sections[a]][1]))
                + "\n\nEnd with one line for each question, in the form VALUE 1: <number>.";
            List<StatedField> fields = right.Select((v, i) => GroundKit.Number("VALUE " + (i + 1), v)).ToList();
            CaseInstance c = GroundKit.Case(context, level, MemoQuestionGenerator.System, user, GroundKit.Reply(fields, f => f.Expected), fields, GroundKit.Reply(fields, f => MixedCase.Int(wrong[fields.IndexOf(f)])), null);
            c.Parameters["amendments"] = MixedCase.Int(amendments.Count);
            c.Parameters["questions"] = MixedCase.Int(asked.Count);
            return c;
        }

        private static List<PolicyAmendment>? Amendments(SeededRandom r, int level, int count, List<int> sections, List<int> asked)
        {
            List<int> days = GroundKit.Days(r, level < 2 ? 20 : 10, level < 2 ? 200 : 330, count);
            // At the highest level, an amendment can start before an earlier one.
            if (level > 4)
            {
                int at = r.Next(count - 1);
                int later = days[at + 1];
                days[at + 1] = days[at];
                days[at] = later;
            }
            List<PolicyAmendment> ret = new List<PolicyAmendment>();
            for (int i = 0; i < count; i++)
            {
                PolicyAmendment a = new PolicyAmendment(days[i], level > 3 && r.Next(4) == 0 ? days[i] + r.Range(20, 120) : 0, i > 0 && level > 1 && r.Next(3) == 0 ? r.Range(1, i) : 0);
                if (a.End > 360) return null;
                int changes = a.Withdraws > 0 ? r.Range(0, 1) : r.Range(1, level < 3 ? 2 : 3);
                foreach (int s in r.Sample(Enumerable.Range(0, sections.Count).ToList(), sections.Count).OrderBy(s => asked.Contains(s) && r.Next(3) > 0 ? 0 : 1).Take(changes))
                {
                    int[] limits = Limits(sections[s]);
                    int who = level > 2 ? r.Next(3) : 2;
                    bool relative = level > 3 && r.Next(3) == 0;
                    bool back = i > 0 && !relative && r.Next(4) == 0;
                    a.Changes.Add(new PolicyChange(s, back ? 2 : who, back ? 0 : relative ? (r.Next(2) == 0 ? 1 : -1) * r.Range(1, Math.Max(1, limits[0] / 2)) : r.Range(limits[0], limits[1]), relative));
                }
                ret.Add(a);
            }
            return level < 3 || ret.Exists(a => a.Withdraws > 0) ? ret : null;
        }

        private static bool InForce(List<PolicyAmendment> all, int index, int day)
        {
            PolicyAmendment a = all[index];
            if (a.Start > day || (a.End > 0 && a.End < day)) return false;
            return !Enumerable.Range(index + 1, all.Count - index - 1).Any(i => all[i].Withdraws == index + 1 && InForce(all, i, day));
        }

        // The values for adults and students of each section, or null when one of them would fall below 1.
        private static int[][]? Apply(int[][] original, List<PolicyAmendment> all, List<bool> applies)
        {
            int[][] ret = original.Select(o => o.ToArray()).ToArray();
            foreach (PolicyAmendment a in all.Where((a, i) => applies[i]).OrderBy(a => a.Start))
                foreach (PolicyChange c in a.Changes)
                    for (int who = 0; who < 2; who++)
                    {
                        if (c.Who != 2 && c.Who != who) continue;
                        ret[c.Section][who] = c.Relative ? ret[c.Section][who] + c.Amount : c.Amount == 0 ? original[c.Section][who] : c.Amount;
                        if (ret[c.Section][who] < 1) return null;
                    }
            return ret;
        }

        private static string Write(List<int> sections, PolicyChange c, bool groups)
        {
            string start = "Section " + (c.Section + 1);
            string name = _Sections[sections[c.Section]][0];
            if (c.Amount == 0) return start + " applies again as it was in the original text.";
            string who = !groups ? "" : c.Who == 0 ? " for adults" : c.Who == 1 ? " for students" : " for adults and for students";
            if (c.Relative) return start + ": the " + name + who + (c.Amount > 0 ? " goes up by " : " goes down by ") + Quantity(sections[c.Section], Math.Abs(c.Amount)) + ".";
            return start + ": the " + name + who + " is " + Quantity(sections[c.Section], c.Amount) + ".";
        }

        private static string Quantity(int section, int value)
        {
            string unit = _Sections[section][1];
            string one = unit == "cents per day" ? "cent per day" : unit == "pages per month" ? "page per month" : unit == "passes per year" ? "pass per year" : unit.TrimEnd('s');
            return MixedCase.Int(value) + " " + (value == 1 ? one : unit);
        }

        private static int[] Limits(int section)
        {
            return _Sections[section].Skip(2).Select(n => Int32.Parse(n, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        }

        private static int[] Original(SeededRandom r, int section, bool groups)
        {
            int[] limits = Limits(section);
            int adults = r.Range(limits[0], limits[1]);
            return new int[] { adults, groups ? r.Range(limits[0], limits[1]) : adults };
        }
    }
}
