namespace Waffle.Generators.Reasoning.Levels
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
    /// The levels 2 to 5 of reasoning.temporal: a plan in which each date follows from earlier ones.
    /// </summary>
    internal static class DatePlans
    {
        internal const string Kind = "plan";

        // Dates that follow from others, and closing days.
        private static readonly int[][] _Sizes = new int[][] { new int[] { 2, 2 }, new int[] { 4, 3 }, new int[] { 6, 4 }, new int[] { 9, 6 } };
        private static readonly string[] _Events = new string[] { "kick-off", "survey", "design review", "purchase", "delivery", "assembly", "inspection", "training", "test run", "handover", "audit", "final payment", "press visit", "archive check" };
        private static readonly int[] _Lengths = new int[] { 7, 10, 14, 15, 18, 21, 25, 30, 35, 40, 45 };

        internal static CaseInstance Case(GeneratorContext context, int level)
        {
            SeededRandom random = context.Random;
            int[] size = _Sizes[level - 2];
            for (int attempt = 0; attempt < 5000; attempt++)
            {
                List<string> names = random.Sample(_Events, size[0] + 1);
                DateOnly start = new DateOnly(random.Range(2025, 2035), 1, 1).AddDays(random.Next(365));
                HashSet<DateOnly> closed = new HashSet<DateOnly>();
                List<DateOnly> dates = new List<DateOnly> { start };
                List<string> told = new List<string> { "The " + names[0] + " is on " + TemporalMath.Weekday(start) + ", " + TemporalMath.Iso(start) + "." };
                HashSet<int> used = new HashSet<int>();
                List<int> kinds = new List<int>();
                // The closing days are drawn before the dates, close to where the plan goes.
                DateOnly day = start;
                while (closed.Count < size[1])
                {
                    day = day.AddDays(random.Range(6, 16));
                    if (TemporalMath.IsWeekday(day)) closed.Add(day);
                }
                for (int i = 1; i <= size[0]; i++)
                {
                    int from = i > 2 && random.Next(4) == 0 ? random.Next(i - 1) : i - 1;
                    int kind = random.Next(7);
                    // The last date uses what is still unused.
                    int other = Enumerable.Range(0, i).Where(k => k != from && !used.Contains(k)).DefaultIfEmpty(i - 2).First();
                    if (kind == 6 && (other < 0 || other == from)) kind = 1;
                    if (kinds.Count > 0 && kinds[^1] == kind) kind = 1 - Math.Min(1, kind);
                    int n = kind == 1 ? random.Range(3, 14) : random.Pick(_Lengths);
                    DateOnly at = dates[from];
                    string what = "the " + names[from];
                    string text = "";
                    switch (kind)
                    {
                        case 0:
                            at = at.AddDays(n);
                            text = n + " calendar days after " + what;
                            break;
                        case 1:
                            for (int k = 0; k < n; k++) at = Next(at.AddDays(1), closed);
                            text = n + " working days after " + what;
                            break;
                        case 2:
                            at = TemporalMath.AddMonthsClamped(at, 1);
                            text = "exactly one month after " + what;
                            break;
                        case 3:
                            DayOfWeek wanted = (DayOfWeek)random.Range(1, 5);
                            do at = at.AddDays(1); while (at.DayOfWeek != wanted);
                            text = "on the first " + wanted + " after " + what;
                            break;
                        case 4:
                            at = new DateOnly(at.Year, at.Month, DateTime.DaysInMonth(at.Year, at.Month));
                            while (Next(at, closed) != at) at = at.AddDays(-1);
                            text = "on the last working day of the month in which " + what + " is";
                            break;
                        case 5:
                            at = Next(at.AddDays(n), closed);
                            text = n + " calendar days after " + what + ", or on the next working day if that day is not a working day";
                            break;
                        default:
                            used.Add(other);
                            at = (at > dates[other] ? at : dates[other]).AddDays(n);
                            text = n + " calendar days after " + what + " or the " + names[other] + ", whichever of the two is later";
                            break;
                    }
                    used.Add(from);
                    kinds.Add(kind);
                    dates.Add(at);
                    told.Add("The " + names[i] + " is " + text + ".");
                }
                if (used.Count < size[0] || kinds.Distinct().Count() < Math.Min(4, size[0]) || !kinds.Contains(1) || dates.Distinct().Count() < dates.Count || dates[^1].DayNumber - start.DayNumber > 400) continue;
                List<string> listed = closed.OrderBy(d => d).Select(d => TemporalMath.Iso(d) + " (" + TemporalMath.Weekday(d) + ")").ToList();
                string last = TemporalMath.Iso(dates[^1]);
                string weekday = TemporalMath.Weekday(dates[^1]);
                StringBuilder sb = new StringBuilder("The dates of a plan follow from each other. They are listed ").Append(level > 3 ? "in no particular order" : "in order").Append(":\n\n");
                foreach (string t in level > 3 ? random.Shuffle(told) : told) sb.Append("- ").Append(t).Append('\n');
                sb.Append("\nWorking days are Monday to Friday, except these closing days: ").Append(CaseKit.Series(listed)).Append(". To count working days after a date, the next working day that follows the date is day 1, whether or not the date itself is a working day. ");
                sb.Append("One month after a date is the same day number in the next month, or the last day of that month if it is shorter. Closing days and weekends count as calendar days like all others.\n\nWhen is the ").Append(names[^1]);
                sb.Append("? Give the date as YYYY-MM-DD on a final line 'ANSWER: <date>' and its day of the week on a line 'WEEKDAY: <day>'.");
                CaseInstance ret = CaseKit.Single(context, null, null, sb.ToString(), String.Join("\n", dates.Select((d, i) => names[i] + ": " + TemporalMath.Iso(d))) + "\nWEEKDAY: " + weekday + "\nANSWER: " + last);
                CaseKit.Grader(ret, "exactAnswer", CaseKit.Exact("date", null, last), CaseKit.Exact("weekday", "WEEKDAY", weekday));
                ret.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                ret.Parameters["kind"] = Kind;
                ret.Parameters["steps"] = CaseKit.I(size[0]);
                ret.Parameters["today"] = TemporalMath.Iso(start);
                return ret;
            }
            throw new InvalidOperationException("temporal: no suitable plan found.");
        }

        // The day itself when it is a working day, or the next one.
        private static DateOnly Next(DateOnly day, HashSet<DateOnly> closed)
        {
            while (!TemporalMath.IsWeekday(day) || closed.Contains(day)) day = day.AddDays(1);
            return day;
        }
    }
}
