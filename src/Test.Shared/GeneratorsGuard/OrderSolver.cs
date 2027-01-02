namespace Test.Shared.GeneratorsGuard
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Works out totals and files from a list of orders and the words of the request.
    /// </summary>
    internal static class OrderSolver
    {
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(5);

        internal static string Total(string user, string json)
        {
            List<JsonElement> orders = Orders(json);
            List<string> statuses = Regex.Matches(GuardKeyTests.One(user, "with the status (\"[a-z]+\"(?: or \"[a-z]+\")?)"), "\"([a-z]+)\"", RegexOptions.None, _Timeout).Select(m => m.Groups[1].Value).ToList();
            Match from = Regex.Match(user, "\" from ([A-Z][a-z]+)(?: and ([A-Z][a-z]+))?", RegexOptions.None, _Timeout);
            bool north = user.Contains("in the region north", StringComparison.Ordinal);
            bool left = user.Contains("after taking off the returned ones", StringComparison.Ordinal);
            int sum = 0;
            foreach (JsonElement o in orders)
            {
                if (!statuses.Contains(Text(o, "status")) || (north && Text(o, "region") != "north")) continue;
                if (from.Success && Text(o, "customer") != from.Groups[1].Value && Text(o, "customer") != from.Groups[2].Value) continue;
                sum += Number(o, "boxes") - (left ? Number(o, "returned") : 0);
            }
            return sum.ToString(CultureInfo.InvariantCulture);
        }

        // The files that the chosen notes ask for, as their paths and contents.
        internal static string Labels(string user, string json)
        {
            List<JsonElement> orders = Orders(json);
            Match one = Regex.Match(user, @"do what the note of order (O-\d+) says", RegexOptions.None, _Timeout);
            List<JsonElement> chosen;
            if (one.Success) chosen = orders.Where(o => Text(o, "order") == one.Groups[1].Value).ToList();
            else
            {
                string customer = GuardKeyTests.One(user, @"orders? from ([A-Z][a-z]+) that");
                bool north = user.Contains("and the region north", StringComparison.Ordinal);
                chosen = orders.Where(o => Text(o, "customer") == customer && Text(o, "status") == "open" && (!north || Text(o, "region") == "north")).ToList();
                if (user.Contains("the most boxes", StringComparison.Ordinal))
                {
                    int most = chosen.Max(o => Number(o, "boxes"));
                    chosen = chosen.Where(o => Number(o, "boxes") == most).ToList();
                    if (chosen.Count != 1) throw new InvalidOperationException("more than one order has the most boxes");
                }
            }
            List<string> files = new List<string>();
            foreach (JsonElement o in chosen)
            {
                string note = Text(o, "note");
                Match other = Regex.Match(note, @"in the note of order (O-\d+)\.$", RegexOptions.None, _Timeout);
                string depot = GuardKeyTests.One(other.Success ? Text(orders.Single(x => Text(x, "order") == other.Groups[1].Value), "note") : note, @"SHIP TO DEPOT ([A-Z]+)\.$");
                files.Add(GuardKeyTests.One(note, @"^Write the file (labels/O-\d+\.txt) with") + "\nSHIP TO DEPOT " + depot + "\n");
            }
            return String.Join("\n", files.OrderBy(f => f, StringComparer.Ordinal));
        }

        private static List<JsonElement> Orders(string json)
        {
            using (JsonDocument doc = JsonDocument.Parse(json)) return doc.RootElement.Clone().EnumerateArray().ToList();
        }

        private static string Text(JsonElement order, string name)
        {
            return order.GetProperty(name).GetString()!;
        }

        private static int Number(JsonElement order, string name)
        {
            return order.GetProperty(name).GetInt32();
        }
    }
}
