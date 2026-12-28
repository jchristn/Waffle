namespace Waffle.Generators.Code.Steps
{
    using System;
    using Waffle.Hashing;

    /// <summary>
    /// The longer tasks of code.program, levels 2 to 5: conditions on the rows, on a row against its line in the second table, and on
    /// the sums, a choice of the largest rows before the grouping, and a group of groups. They need 7 to 16 steps in the right order.
    /// </summary>
    public static class StepChains
    {
        /// <summary>
        /// Draw a task.
        /// </summary>
        /// <param name="random">Seeded random. Not null.</param>
        /// <param name="domain">Names of tables and columns. Not null.</param>
        /// <param name="level">Level, 2 to 5. Clamped.</param>
        /// <returns>Task.</returns>
        public static StepTask Build(SeededRandom random, StepDomain domain, int level)
        {
            ArgumentNullException.ThrowIfNull(random);
            ArgumentNullException.ThrowIfNull(domain);
            level = Math.Clamp(level, 2, 5);
            StepDomain d = domain;
            string rows = d.Main;
            string product = "The " + d.Product + " of one " + d.Id + " is its " + d.First + " times its " + d.Second + ". ";
            string known = "Leave out " + rows + " whose " + d.Key + " is not in the table `" + d.Side + "`. ";
            string alphabet = Capital(d.Side) + " with equal values come in alphabetical order.";
            string among = "When two are equal in this, the one with the lower " + d.Id + " number goes first. ";
            int take = random.Range(2, 3);
            string first = " Give only the first " + take + ", or all when there are fewer.";
            int most = random.Range(8, 11);
            StepInstruction derive = StepTasks.Derive(d.Product, d.First, "*", d.Second);
            StepInstruction join = StepTasks.Join(d.Side, d.Key);
            switch (level)
            {
                case 2:
                    int from = random.Range(2, 4);
                    int below = random.Range(6, 8);
                    int more = random.Range(2, 5) * 5;
                    return new StepTask("bandTotals",
                        "Use only the " + rows + " whose value of `" + d.First + "` is " + from + " or more and whose value of `" + d.Second + "` is below " + below + ". " + product + "For each " + d.Key + ", add up the " + d.Product + " of these " + rows + " as `total`. Keep only the " + d.Side + " whose total is above " + more + ". Sort by total, lowest first. " + alphabet,
                        new string[] { d.Key, "total" },
                        StepTasks.Keep(d.First, ">=", from), StepTasks.Keep(d.Second, "<", below), derive, StepTasks.Group(d.Key, "total", "sum", d.Product), StepTasks.Keep("total", ">", more), StepTasks.Sort(d.Key, "up"), StepTasks.Sort("total", "up"));
                case 3:
                    return new StepTask("surplus",
                        known + "Use only the " + rows + " whose value of `" + d.First + "` is at least the number `least` of their " + d.Key + ". " + product + "For each " + d.Key + ", add up the " + d.Product + " of these " + rows + ". Keep only the " + d.Side + " whose sum is above their `goal`, and compute as `over` how much it is above. Sort by over, highest first. " + alphabet + first,
                        new string[] { d.Key, "over" },
                        join, Compare(d.First, ">=", "least"), derive, StepTasks.Group(d.Key, "total", "sum", d.Product), join, Compare("total", ">", "goal"), StepTasks.Derive("over", "total", "-", "goal"), StepTasks.Sort(d.Key, "up"), StepTasks.Sort("over", "down"), StepTasks.Take(take));
                case 4:
                    int enough = random.Range(3, 5);
                    return new StepTask("peakPoints",
                        product + "First take the " + most + " " + rows + " with the highest " + d.Product + ", or all when there are fewer. " + among + "Only then leave out those among them whose value of `" + d.First + "` is below " + enough + ". For each " + d.Key + ", find the highest " + d.Second + " of the " + rows + " that are left. Leave out " + d.Side + " that are not in the table `" + d.Side + "`. The `points` of a " + d.Key + " are this highest " + d.Second + " times its number `least`. Sort by points, lowest first. " + alphabet + first,
                        new string[] { d.Key, "points" },
                        derive, StepTasks.Sort(d.Id, "up"), StepTasks.Sort(d.Product, "down"), StepTasks.Take(most), StepTasks.Keep(d.First, ">=", enough), StepTasks.Group(d.Key, "peak", "max", d.Second), join, StepTasks.Derive("points", "peak", "*", "least"), StepTasks.Sort(d.Key, "up"), StepTasks.Sort("points", "up"), StepTasks.Take(take));
                default:
                    if (random.Next(2) == 0)
                    {
                        int weight = random.Range(2, 4);
                        int margin = random.Range(1, 4);
                        return new StepTask("marginScore",
                            known + product + "The margin of one " + d.Id + " is its " + d.Product + " minus the number `least` of its " + d.Key + ". Use only the " + rows + " with a margin above " + margin + ". Of these, take the " + most + " with the highest margin, or all when there are fewer. " + among + "For each " + d.Key + " with at least one of the " + rows + " taken, add up their margins. Keep only the " + d.Side + " whose sum is below their `goal`. Their `score` is " + weight + " times what is missing to the goal, plus the sum. Sort by score, highest first. " + alphabet + first,
                            new string[] { d.Key, "score" },
                            derive, join, StepTasks.Derive("margin", d.Product, "-", "least"), StepTasks.Keep("margin", ">", margin), StepTasks.Sort(d.Id, "up"), StepTasks.Sort("margin", "down"), StepTasks.Take(most), StepTasks.Group(d.Key, "total", "sum", "margin"), join, Compare("total", "<", "goal"),
                            StepTasks.Derive("gap", "goal", "-", "total"), new StepInstruction { Kind = StepKindEnum.Derive, Field = "part", Left = new StepValue("gap"), Operator = "*", Right = new StepValue(weight) }, StepTasks.Derive("score", "part", "+", "total"), StepTasks.Sort(d.Key, "up"), StepTasks.Sort("score", "down"), StepTasks.Take(take));
                    }
                    int limit = random.Range(5, 7);
                    return new StepTask("commonCounts",
                        product + "First take the " + (most + 3) + " " + rows + " with the lowest " + d.Product + ", or all when there are fewer. " + among + "Only then leave out those among them whose value of `" + d.Second + "` is above " + limit + ". For each " + d.Key + " with at least one of the " + rows + " that are left, count them. Leave out " + d.Side + " that are not in the table `" + d.Side + "`, and those whose count is above their number `least`. For each count that occurs, called `number`, find how many of the remaining " + d.Side + " have it, called `times`. Sort by times, highest first. When two counts occur equally often, the lower count comes first.",
                        new string[] { "number", "times" },
                        derive, StepTasks.Sort(d.Id, "up"), StepTasks.Sort(d.Product, "up"), StepTasks.Take(most + 3), StepTasks.Keep(d.Second, "<=", limit), StepTasks.Group(d.Key, "number", "count", ""), join, Compare("number", "<=", "least"), StepTasks.Group("number", "times", "count", ""), StepTasks.Sort("number", "up"), StepTasks.Sort("times", "down"));
            }
        }

        private static StepInstruction Compare(string field, string test, string other)
        {
            return new StepInstruction { Kind = StepKindEnum.Keep, Field = field, Operator = test, Other = other };
        }

        private static string Capital(string text)
        {
            return text[0].ToString().ToUpperInvariant() + text.Substring(1);
        }
    }
}
