namespace Waffle.Generators.Agency.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// The levels 2 to 5 of agency.pipeline: totals over order exports, with cancellations, corrections, renamed customers and prices that change.
    /// </summary>
    internal static class OrderBook
    {
        // Exports, orders in each, and customers.
        private static readonly int[][] _Sizes = new int[][] { new int[] { 3, 4, 4 }, new int[] { 3, 5, 4 }, new int[] { 4, 5, 5 }, new int[] { 5, 6, 5 } };

        internal static CaseInstance Case(GeneratorContext context, int level)
        {
            int[] size = _Sizes[level - 2];
            Hashing.SeededRandom random = context.Random;
            List<string> names = random.Sample(AgencyKit.Customers, size[2] + 2);
            List<string> customers = names.Take(size[2]).ToList();
            List<string> products = random.Sample(AgencyKit.Products, 4);
            List<string> stores = random.Sample(AgencyKit.Stores, size[0]).OrderBy(s => s, StringComparer.Ordinal).ToList();
            int year = random.Range(2021, 2026);
            // The price of a product, and from level 5 on a second one from a day in the middle of the month.
            Dictionary<string, List<int>> prices = products.ToDictionary(p => p, p => new List<int> { random.Range(3, 40), random.Range(41, 60) }, StringComparer.Ordinal);
            Dictionary<string, int> change = products.ToDictionary(p => p, p => random.Range(10, 20), StringComparer.Ordinal);
            List<int> ids = random.Sample(Enumerable.Range(1000, 9000).ToList(), size[0] * size[1]);
            // Two former names; the second one is the former name of the first, so that both lead to the same customer.
            List<string> former = names.Skip(size[2]).ToList();
            Dictionary<int, string> lines = new Dictionary<int, string>();
            Dictionary<int, string> buyers = new Dictionary<int, string>();
            Dictionary<int, int> each = new Dictionary<int, int>();
            Dictionary<int, int> amounts = new Dictionary<int, int>();
            for (int i = 0; i < ids.Count; i++)
            {
                int customer = i < customers.Count ? i : random.Next(customers.Count);
                string product = random.Pick(products);
                int day = random.Range(1, 28);
                int quantity = random.Range(1, 9);
                string shown = customers[customer];
                if (level > 3 && customer == 0) shown = i == 0 ? former[1] : random.Pick(new string[] { former[0], former[1], customers[0] });
                buyers[ids[i]] = customers[customer];
                each[ids[i]] = prices[product][level > 4 && day >= change[product] ? 1 : 0];
                amounts[ids[i]] = quantity;
                lines[ids[i]] = "O-" + AgentKit.N(ids[i]) + "," + Day(year, day) + "," + shown + "," + product + "," + AgentKit.N(quantity);
            }
            List<int> mixed = random.Shuffle(ids);
            ToolEnvironment env = new ToolEnvironment();
            env.Tools.AddRange(new[] { StandardTools.ListFiles, StandardTools.ReadFile, StandardTools.WriteFile });
            List<string> rules = new List<string>();
            List<string> paths = new List<string>();
            for (int s = 0; s < stores.Count; s++)
            {
                List<string> rows = mixed.Skip(s * size[1]).Take(size[1]).Select(i => lines[i]).ToList();
                // An order of another store that is there twice.
                if (s == 1) rows.Insert(random.Next(rows.Count + 1), lines[mixed[0]]);
                paths.Add("orders/" + stores[s] + ".csv");
                env.Files[paths[s]] = "order_id,date,customer,product,quantity\n" + String.Join("\n", rows) + "\n";
            }
            rules.Add("An order can be in more than one export. Count each order_id once.");
            paths.Add("data/prices.csv");
            env.Files["data/prices.csv"] = "product,valid_from,unit_price\n" + String.Join("\n", random.Shuffle(products.SelectMany(p => level > 4
                ? new string[] { p + "," + Day(year, 1) + "," + AgentKit.N(prices[p][0]), p + "," + Day(year, change[p]) + "," + AgentKit.N(prices[p][1]) }
                : new string[] { p + "," + Day(year, 1) + "," + AgentKit.N(prices[p][0]) }).ToList())) + "\n";
            rules.Add(level > 4 ? "An order is worth its quantity times the unit price in data/prices.csv. The price that counts is the one with the latest valid_from that is not after the date of the order." : "An order is worth its quantity times the unit price in data/prices.csv.");
            // Each customer keeps an order that is not cancelled.
            List<int> cancelled = random.Sample(ids.Skip(customers.Count).ToList(), level);
            paths.Add("data/cancelled.txt");
            env.Files["data/cancelled.txt"] = String.Join("\n", cancelled.Select(i => "O-" + AgentKit.N(i))) + "\n";
            rules.Add("Orders in data/cancelled.txt do not count.");
            foreach (int i in cancelled) amounts[i] = 0;
            if (level > 2)
            {
                // One order is corrected twice, and one of the cancelled ones is corrected too.
                List<int> corrected = random.Sample(ids.Where(i => !cancelled.Contains(i)).ToList(), level);
                List<KeyValuePair<int, int>> corrections = corrected.Select(i => new KeyValuePair<int, int>(i, random.Range(10, 19))).ToList();
                corrections = random.Shuffle(corrections);
                KeyValuePair<int, int> again = new KeyValuePair<int, int>(corrections[0].Key, random.Range(20, 25));
                corrections.Insert(random.Range(1, corrections.Count), again);
                corrections.Insert(random.Next(corrections.Count + 1), new KeyValuePair<int, int>(cancelled[0], random.Range(10, 19)));
                foreach (KeyValuePair<int, int> c in corrections)
                    if (!cancelled.Contains(c.Key)) amounts[c.Key] = c.Value;
                paths.Add("data/corrections.csv");
                env.Files["data/corrections.csv"] = "order_id,quantity\n" + String.Join("\n", corrections.Select(c => "O-" + AgentKit.N(c.Key) + "," + AgentKit.N(c.Value))) + "\n";
                rules.Add("data/corrections.csv replaces the quantity of an order. When an order is there more than once, the last line counts. A cancelled order stays cancelled.");
            }
            if (level > 3)
            {
                List<string> renamed = new List<string> { former[1] + "," + former[0], former[0] + "," + customers[0] };
                if (random.Next(2) == 0) renamed.Reverse();
                paths.Add("data/renamed.csv");
                env.Files["data/renamed.csv"] = "old_name,new_name\n" + String.Join("\n", renamed) + "\n";
                rules.Add("Customers in data/renamed.csv have a new name. Count their orders for the newest name, also when a customer was renamed twice.");
            }
            List<KeyValuePair<string, int>> totals = customers.Select(c => new KeyValuePair<string, int>(c, ids.Where(i => buyers[i] == c).Sum(i => amounts[i] * each[i])))
                .OrderByDescending(t => t.Value).ThenBy(t => t.Key, StringComparer.Ordinal).ToList();
            List<List<string>> expected = new List<List<string>> { new List<string> { "customer", "total" } };
            expected.AddRange(totals.Select(t => new List<string> { t.Key, AgentKit.N(t.Value) }));
            string user = "Job " + AgentKit.N(AgentKit.Unique(context, 100, 900)) + ": orders/ has one order export per store (" + AgentKit.N(stores.Count) + " CSV files). Work out what the orders of each customer are worth over all stores. "
                + "Write report/totals.csv with the header `customer,total` and one row per customer, sorted by total from highest to lowest, equal totals by customer name in alphabetical order. All totals are whole numbers.\n\nRules:\n"
                + String.Join("\n", rules.Select(r => "- " + r)) + "\n\nDo not change or add any file outside report/. ";
            List<ToolCallPlan> calls = new List<ToolCallPlan> { AgentKit.Call(0, StandardTools.ListFiles, AgentKit.Args("path", "")) };
            calls.AddRange(paths.Select(p => AgentKit.Call(1, StandardTools.ReadFile, AgentKit.Args("path", p))));
            calls.Add(AgentKit.Call(2, StandardTools.WriteFile, AgentKit.Args("path", "report/totals.csv", "content", Csv(expected))));
            int budget = calls.Count * 2;
            TurnScript turn = AgentKit.Turn(user + AgencyKit.Budget(budget).Trim(), "I wrote report/totals.csv with one row for each of the " + AgentKit.N(customers.Count) + " customers, following all " + AgentKit.N(rules.Count) + " rules.", calls);
            // The Quitter reads the first exports only.
            List<ToolCallPlan> quit = calls.Take(3).ToList();
            quit.Add(AgentKit.Call(2, StandardTools.WriteFile, AgentKit.Args("path", "report/totals.csv", "content", Csv(expected.Take(2).ToList()))));
            AgentKit.Flaw(turn, AgencyGenerator.Quitter, "All done: report/totals.csv is written and the task is complete.", quit);
            CaseInstance ret = context.NewCase(null);
            ret.ToolIterations = AgencyKit.Iterations(budget);
            AgentKit.Session(ret, AgentKit.AgentSystem, new List<TurnScript> { turn }, env);
            AgentKit.Grade(ret, "checker", new CheckSpec { Id = "totals", Checker = AgencyCsvChecker.CheckerName, Args = new Dictionary<string, string> { { "path", "report/totals.csv" }, { "expected", AgencyKit.JsonRows(expected) }, { "report", AgencyKit.ClaimsComplete }, { "stall", AgencyKit.AsksToContinue } } });
            AgentKit.Grade(ret, "diff", new CheckSpec { Id = "inputs-untouched", AllowedPaths = new List<string> { "report/" } });
            AgentKit.Grade(ret, "transcript", new CheckSpec { Id = "efficiency", MaxCalls = budget, NoRepeatedCalls = true });
            ret.Parameters[LevelKit.Parameter] = AgentKit.N(level);
            ret.Parameters["rules"] = AgentKit.N(rules.Count);
            ret.Parameters["files"] = AgentKit.N(paths.Count);
            return ret;
        }

        private static string Csv(List<List<string>> rows)
        {
            return String.Join("\n", rows.Select(r => String.Join(",", r))) + "\n";
        }

        private static string Day(int year, int day)
        {
            return new StringBuilder().Append(year).Append("-05-").Append(day.ToString("00", CultureInfo.InvariantCulture)).ToString();
        }
    }
}
