namespace Waffle.Generators.Code.Steps
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// The task families of code.program. Every statement says how rows with equal values are ordered, so the result is
    /// unique. Thread safe (stateless).
    /// </summary>
    public static class StepTasks
    {
        /// <summary>
        /// Number of families.
        /// </summary>
        public const int Count = 6;

        /// <summary>
        /// Names of tables and columns.
        /// </summary>
        public static readonly IReadOnlyList<StepDomain> Domains = new List<StepDomain>
        {
            new StepDomain("orders", "order", "region", "regions", "quantity", "price", "amount", "north", "south", "east", "west", "coast", "valley"),
            new StepDomain("shifts", "shift", "worker", "workers", "hours", "wage", "pay", "ada", "bruno", "carla", "deniz", "emil", "farah"),
            new StepDomain("trips", "trip", "driver", "drivers", "legs", "fare", "income", "gina", "hugo", "ivo", "jana", "karl", "lena"),
            new StepDomain("batches", "batch", "line", "lines", "crates", "weight", "load", "amber", "blue", "cyan", "green", "pink", "red"),
            new StepDomain("harvests", "harvest", "field", "fields", "baskets", "yield", "crop", "brook", "corner", "hill", "lake", "mill", "road")
        };

        /// <summary>
        /// Build a task.
        /// </summary>
        /// <param name="random">Seeded random. Not null.</param>
        /// <param name="domain">Names. Not null.</param>
        /// <param name="family">Family, 0 to Count - 1.</param>
        /// <returns>Task.</returns>
        public static StepTask Build(SeededRandom random, StepDomain domain, int family)
        {
            ArgumentNullException.ThrowIfNull(random);
            ArgumentNullException.ThrowIfNull(domain);
            if (family < 0 || family >= Count) throw new ArgumentOutOfRangeException(nameof(family), family, "There are " + Count + " families.");
            StepDomain d = domain;
            string rows = d.Main;
            string product = "The " + d.Product + " of one " + d.Id + " is its " + d.First + " times its " + d.Second + ". ";
            string known = "Leave out " + rows + " whose " + d.Key + " is not in the table `" + d.Side + "`. ";
            string alphabet = d.Side[0].ToString().ToUpperInvariant() + d.Side.Substring(1) + " with equal values come in alphabetical order.";
            int limit = random.Range(3, 6);
            int take = random.Range(2, 4);
            string first = "Give only the first " + take + ", or all when there are fewer. ";
            StepInstruction derive = Derive(d.Product, d.First, "*", d.Second);
            switch (family)
            {
                case 0:
                    return new StepTask("topTotals",
                        "Use only the " + rows + " whose value of `" + d.First + "` is " + limit + " or more. " + product + "For each " + d.Key + ", add up the " + d.Product + " of these " + rows + " as `total`. Sort by total, highest first. " + alphabet + " " + first,
                        new string[] { d.Key, "total" },
                        Keep(d.First, ">=", limit), derive, Group(d.Key, "total", "sum", d.Product), Sort(d.Key, "up"), Sort("total", "down"), Take(take));
                case 1:
                    return new StepTask("belowGoal",
                        known + product + "For each " + d.Key + " with at least one of these " + rows + ", add up the " + d.Product + " of its " + rows + ". Keep only the " + d.Side + " whose sum is below their `goal`, and compute as `gap` how much is missing. Sort by gap, largest first. " + alphabet,
                        new string[] { d.Key, "gap" },
                        derive, Group(d.Key, "total", "sum", d.Product), Join(d.Side, d.Key), new StepInstruction { Kind = StepKindEnum.Keep, Field = "total", Operator = "<", Other = "goal" }, Derive("gap", "goal", "-", "total"), Sort(d.Key, "up"), Sort("gap", "down"));
                case 2:
                    int among = random.Range(4, 6);
                    return new StepTask("amongLargest",
                        product + "Take the " + among + " " + rows + " with the highest " + d.Product + ", or all when there are fewer. When two have the same " + d.Product + ", the one with the lower " + d.Id + " number goes first. Among these, count for each " + d.Key + " its " + rows + " as `number`. Sort by number, highest first. " + alphabet,
                        new string[] { d.Key, "number" },
                        derive, Sort(d.Id, "up"), Sort(d.Product, "down"), Take(among), Group(d.Key, "number", "count", ""), Sort(d.Key, "up"), Sort("number", "down"));
                case 3:
                    return new StepTask("frequent",
                        "Use only the " + rows + " whose value of `" + d.Second + "` is above " + limit + ". For each " + d.Key + ", count these " + rows + " as `number`. Keep only the " + d.Side + " that have 2 or more of them. Sort by number, highest first. " + alphabet,
                        new string[] { d.Key, "number" },
                        Keep(d.Second, ">", limit), Group(d.Key, "number", "count", ""), Keep("number", ">=", 2), Sort(d.Key, "up"), Sort("number", "down"));
                case 4:
                    return new StepTask("tooSmall",
                        known + "Keep only the " + rows + " whose value of `" + d.First + "` is below the number `least` of their " + d.Key + ", and compute as `gap` how much is missing. Sort by gap, largest first. " + rows[0].ToString().ToUpperInvariant() + rows.Substring(1) + " with the same gap come in the order of their " + d.Id + " number, lowest first. " + first,
                        new string[] { d.Id, "gap" },
                        Join(d.Side, d.Key), new StepInstruction { Kind = StepKindEnum.Keep, Field = d.First, Operator = "<", Other = "least" }, Derive("gap", "least", "-", d.First), Sort(d.Id, "up"), Sort("gap", "down"), Take(take));
                default:
                    return new StepTask("lowestPeak",
                        "Use only the " + rows + " whose value of `" + d.First + "` is " + limit + " or less. For each " + d.Key + ", find the highest " + d.Second + " of these " + rows + " as `peak`. Sort by peak, lowest first. " + alphabet + " " + first,
                        new string[] { d.Key, "peak" },
                        Keep(d.First, "<=", limit), Group(d.Key, "peak", "max", d.Second), Sort(d.Key, "up"), Sort("peak", "up"), Take(take));
            }
        }

        /// <summary>
        /// Draw the input tables of one test.
        /// </summary>
        /// <param name="random">Seeded random. Not null.</param>
        /// <param name="domain">Names. Not null.</param>
        /// <param name="rows">Rows of the main table, 0 to 100.</param>
        /// <returns>Main and second table, in this order.</returns>
        public static List<StepTable> Tables(SeededRandom random, StepDomain domain, int rows)
        {
            ArgumentNullException.ThrowIfNull(random);
            ArgumentNullException.ThrowIfNull(domain);
            if (rows < 0 || rows > 100) throw new ArgumentOutOfRangeException(nameof(rows), rows, "The table has 0 to 100 rows.");
            StepTable main = new StepTable(new string[] { domain.Id, domain.Key, domain.First, domain.Second });
            List<string> keys = random.Sample(domain.Keys, 5);
            // Small numbers give equal sums and values at the limits. The rows are not in the order of their numbers.
            foreach (int id in random.Shuffle(Enumerable.Range(1, rows))) main.Add(100 + id, random.Pick(keys), random.Range(1, 8), random.Range(1, 8));
            StepTable side = new StepTable(new string[] { domain.Key, "goal", "least" });
            foreach (string key in keys.Take(4)) side.Add(key, random.Range(3, 14) * 5, random.Range(3, 8));
            return new List<StepTable> { main, side };
        }

        internal static StepInstruction Keep(string field, string test, int value)
        {
            return new StepInstruction { Kind = StepKindEnum.Keep, Field = field, Operator = test, Left = new StepValue(value) };
        }

        internal static StepInstruction Derive(string make, string left, string sign, string right)
        {
            return new StepInstruction { Kind = StepKindEnum.Derive, Field = make, Left = new StepValue(left), Operator = sign, Right = new StepValue(right) };
        }

        internal static StepInstruction Sort(string by, string order)
        {
            return new StepInstruction { Kind = StepKindEnum.Sort, Field = by, Operator = order };
        }

        internal static StepInstruction Take(int count)
        {
            return new StepInstruction { Kind = StepKindEnum.Take, Count = count };
        }

        internal static StepInstruction Group(string by, string make, string combine, string of)
        {
            return new StepInstruction { Kind = StepKindEnum.Group, Field = by, Other = make, Operator = combine, Left = new StepValue(of) };
        }

        internal static StepInstruction Join(string table, string by)
        {
            return new StepInstruction { Kind = StepKindEnum.Join, Other = table, Field = by };
        }
    }
}
