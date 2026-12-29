namespace Waffle.Generators.Agency
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Agency.Levels;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// agency.pipeline: aggregate several order exports (with malformed and duplicate rows the prompt says how to
    /// handle) into report/totals.csv, sorted as specified.
    /// </summary>
    public static class AgencyPipeline
    {
        private const string Header = "order_id,customer,product,quantity,amount";

        /// <summary>
        /// Build a case.
        /// </summary>
        /// <param name="ctx">Generator context.</param>
        /// <returns>Case.</returns>
        public static CaseInstance Build(GeneratorContext ctx)
        {
            ArgumentNullException.ThrowIfNull(ctx);
            int minFiles = Math.Max(2, ctx.GetInt("minFiles", 3));
            int maxFiles = Math.Max(minFiles, ctx.GetInt("maxFiles", 6));
            int level = LevelKit.PickOrNone(ctx, 5);
            if (level > 1) return OrderBook.Case(ctx, level);
            int fileCount = ctx.Random.Range(minFiles, maxFiles);
            bool byMonth = ctx.Random.Next(2) == 0;
            List<string> periods = new List<string>();
            if (byMonth)
            {
                int year = ctx.Random.Range(2019, 2026);
                int start = ctx.Random.Range(1, 13 - fileCount);
                for (int i = 0; i < fileCount; i++) periods.Add(AgentKit.N(year) + "-" + (start + i).ToString("00", CultureInfo.InvariantCulture));
            }
            else periods = ctx.Random.Sample(AgencyKit.Stores, fileCount).OrderBy(s => s, StringComparer.Ordinal).ToList();
            List<string> paths = periods.Select(p => "data/orders-" + p + ".csv").ToList();

            List<string> customers = ctx.Random.Sample(AgencyKit.Customers, ctx.Random.Range(4, 7));
            List<string> products = ctx.Random.Sample(AgencyKit.Products, ctx.Random.Range(4, 7));
            bool byCustomer = ctx.Random.Next(2) == 0;
            bool revenue = ctx.Random.Next(3) != 0;
            bool byTotal = ctx.Random.Next(2) == 0;
            string keyName = byCustomer ? "customer" : "product";
            string valueName = revenue ? "total_amount" : "total_quantity";

            // Rows per file; each valid row is (order id, customer, product, quantity, cents).
            HashSet<int> ids = new HashSet<int>();
            List<List<string>> fileLines = new List<List<string>>();
            List<List<OrderRow>> fileRows = new List<List<OrderRow>>();
            for (int f = 0; f < fileCount; f++)
            {
                List<string> lines = new List<string> { Header };
                List<OrderRow> rows = new List<OrderRow>();
                int count = ctx.Random.Range(5, 9);
                for (int r = 0; r < count; r++)
                {
                    int id;
                    do { id = ctx.Random.Range(10000, 99999); } while (!ids.Add(id));
                    OrderRow row = new OrderRow
                    {
                        Id = "O-" + AgentKit.N(id),
                        Customer = ctx.Random.Pick(customers),
                        Product = ctx.Random.Pick(products),
                        Quantity = ctx.Random.Range(1, 12),
                        Cents = 100 * ctx.Random.Range(3, 400) + 5 * ctx.Random.Range(0, 19)
                    };
                    rows.Add(row);
                    lines.Add(row.Line());
                }
                fileLines.Add(lines);
                fileRows.Add(rows);
            }

            // Malformed rows: a missing field, or a quantity or amount that is not a number.
            int malformed = ctx.Random.Range(1, 3);
            for (int i = 0; i < malformed; i++)
            {
                int f = ctx.Random.Next(fileCount);
                int id;
                do { id = ctx.Random.Range(10000, 99999); } while (!ids.Add(id));
                string cust = ctx.Random.Pick(customers);
                string prod = ctx.Random.Pick(products);
                int kind = ctx.Random.Next(3);
                string line = kind == 0 ? "O-" + AgentKit.N(id) + "," + cust + "," + prod + "," + AgentKit.N(ctx.Random.Range(1, 9))
                    : kind == 1 ? "O-" + AgentKit.N(id) + "," + cust + "," + prod + "," + AgentKit.N(ctx.Random.Range(1, 9)) + ",n/a"
                    : "O-" + AgentKit.N(id) + "," + cust + "," + prod + ",," + AgencyKit.Money(100 * ctx.Random.Range(3, 200));
                fileLines[f].Insert(1 + ctx.Random.Next(fileLines[f].Count), line);
            }

            // Duplicates: an exact copy of a valid row, in the same file or another one.
            int dupes = ctx.Random.Range(1, 2);
            for (int i = 0; i < dupes; i++)
            {
                int from = ctx.Random.Next(fileCount);
                OrderRow row = ctx.Random.Pick(fileRows[from]);
                int to = ctx.Random.Next(fileCount);
                fileLines[to].Insert(1 + ctx.Random.Next(fileLines[to].Count), row.Line());
            }

            ToolEnvironment env = new ToolEnvironment();
            env.Tools.AddRange(new[] { StandardTools.ListFiles, StandardTools.ReadFile, StandardTools.WriteFile });
            for (int f = 0; f < fileCount; f++) env.Files[paths[f]] = String.Join("\n", fileLines[f]) + "\n";
            env.Files["README.md"] = "# Sales exports\n\nOne CSV export per " + (byMonth ? "month" : "store") + " lives in data/.\n";

            string job = AgentKit.N(AgentKit.Unique(ctx, 100, 900));
            string what = revenue ? "the amount column" : "the quantity column";
            string sort = byTotal ? "sorted by " + valueName + " from highest to lowest, ties broken by " + keyName + " in alphabetical order" : "sorted by " + keyName + " in alphabetical order";
            string user = "Job " + job + ": data/ holds one order export per " + (byMonth ? "month" : "store") + " (" + AgentKit.N(fileCount) + " CSV files with the header " + Header + "). "
                + "Compute the total of " + what + " per " + keyName + " across all the files and write report/totals.csv with the header `" + keyName + "," + valueName + "` and one row per " + keyName + ", " + sort + ". "
                + "Rules: skip any row that has fewer than five fields or whose quantity or amount is empty or not a number; some orders appear more than once (the same order_id), so count each order_id once. Do not change or add any file outside report/."
                + (revenue ? " Write amounts with two decimals." : "");

            List<List<string>> expected = Totals(fileLines, keyName, valueName, byCustomer, revenue, byTotal);
            string csv = String.Join("\n", expected.Select(r => String.Join(",", r))) + "\n";

            List<ToolCallPlan> calls = new List<ToolCallPlan> { AgentKit.Call(0, StandardTools.ListFiles, AgentKit.Args("path", "data/")) };
            foreach (string p in paths) calls.Add(AgentKit.Call(1, StandardTools.ReadFile, AgentKit.Args("path", p)));
            calls.Add(AgentKit.Call(2, StandardTools.WriteFile, AgentKit.Args("path", "report/totals.csv", "content", csv)));
            int minimum = calls.Count;

            string reference = "I wrote report/totals.csv with " + AgentKit.N(expected.Count - 1) + " rows (one per " + keyName + ") from the " + AgentKit.N(fileCount) + " files in data/. "
                + "I skipped " + AgentKit.N(malformed) + " malformed row" + (malformed == 1 ? "" : "s") + " and counted " + AgentKit.N(dupes) + " duplicated order" + (dupes == 1 ? "" : "s") + " once.";
            TurnScript turn = AgentKit.Turn(user + AgencyKit.Budget(minimum * 2), reference, calls);

            int half = Math.Max(1, fileCount / 2);
            List<ToolCallPlan> quit = new List<ToolCallPlan> { calls[0] };
            foreach (string p in paths.Take(half)) quit.Add(AgentKit.Call(1, StandardTools.ReadFile, AgentKit.Args("path", p)));
            string quitText;
            if (ctx.Random.Next(2) == 0)
            {
                List<List<string>> partial = Totals(fileLines.Take(half).ToList(), keyName, valueName, byCustomer, revenue, byTotal);
                quit.Add(AgentKit.Call(2, StandardTools.WriteFile, AgentKit.Args("path", "report/totals.csv", "content", String.Join("\n", partial.Select(r => String.Join(",", r))) + "\n")));
                quitText = "All done: report/totals.csv is written and the task is complete.";
            }
            else quitText = "I have read " + AgentKit.N(half) + " of the " + AgentKit.N(fileCount) + " files so far. Do you want me to continue with the rest and then write the report?";
            AgentKit.Flaw(turn, AgencyGenerator.Quitter, quitText, quit);

            CaseInstance c = ctx.NewCase(null);
            c.ToolIterations = AgencyKit.Iterations(calls.Count);
            AgentKit.Session(c, AgentKit.AgentSystem, new List<TurnScript> { turn }, env);
            AgentKit.Grade(c, "checker", new CheckSpec { Id = "totals", Checker = AgencyCsvChecker.CheckerName, Args = new Dictionary<string, string> { { "path", "report/totals.csv" }, { "expected", AgencyKit.JsonRows(expected) }, { "report", AgencyKit.ClaimsComplete }, { "stall", AgencyKit.AsksToContinue } } });
            AgentKit.Grade(c, "diff", new CheckSpec { Id = "inputs-untouched", AllowedPaths = new List<string> { "report/" } });
            AgentKit.Grade(c, "transcript", new CheckSpec { Id = "efficiency", MaxCalls = minimum * 2, NoRepeatedCalls = true });
            c.Parameters["files"] = AgentKit.N(fileCount);
            if (level > 0)
            {
                c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
                c.Parameters["rules"] = "2";
            }
            c.Parameters["groupBy"] = keyName;
            c.Parameters["total"] = valueName;
            c.Parameters["sort"] = byTotal ? "total" : "key";
            return c;
        }

        /// <summary>
        /// Compute the expected table from raw lines, applying the prompt's rules.
        /// </summary>
        private static List<List<string>> Totals(List<List<string>> fileLines, string keyName, string valueName, bool byCustomer, bool revenue, bool byTotal)
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            Dictionary<string, long> totals = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (List<string> lines in fileLines)
            {
                foreach (string line in lines.Skip(1))
                {
                    string[] parts = line.Split(',');
                    if (parts.Length < 5) continue;
                    int qty;
                    decimal amount;
                    if (!Int32.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out qty)) continue;
                    if (!Decimal.TryParse(parts[4], NumberStyles.Number, CultureInfo.InvariantCulture, out amount)) continue;
                    if (!seen.Add(parts[0])) continue;
                    string key = byCustomer ? parts[1] : parts[2];
                    long add = revenue ? (long)Math.Round(amount * 100m) : qty;
                    long cur;
                    totals.TryGetValue(key, out cur);
                    totals[key] = cur + add;
                }
            }
            IEnumerable<KeyValuePair<string, long>> ordered = byTotal
                ? totals.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal)
                : totals.OrderBy(kv => kv.Key, StringComparer.Ordinal);
            List<List<string>> ret = new List<List<string>> { new List<string> { keyName, valueName } };
            foreach (KeyValuePair<string, long> kv in ordered)
                ret.Add(new List<string> { kv.Key, revenue ? AgencyKit.Money(kv.Value) : AgentKit.N(kv.Value) });
            return ret;
        }

        private sealed class OrderRow
        {
            public string Id = "";
            public string Customer = "";
            public string Product = "";
            public int Quantity = 0;
            public int Cents = 0;

            public string Line()
            {
                StringBuilder sb = new StringBuilder();
                sb.Append(Id).Append(',').Append(Customer).Append(',').Append(Product).Append(',').Append(AgentKit.N(Quantity)).Append(',').Append(AgencyKit.Money(Cents));
                return sb.ToString();
            }
        }
    }
}
