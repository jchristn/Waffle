namespace Test.Shared.GeneratorsTools
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using Test.Shared.GeneratorsHard;

    /// <summary>
    /// Solves the tools templates about calls from the prompt, the descriptions and the results of the tools alone.
    /// </summary>
    internal static class CallsSolver
    {
        internal static string Solve(string template, ToolDesk desk)
        {
            switch (template)
            {
                case "tools.needed": return Needed(desk);
                case "tools.pagination": return Pages(desk);
                case "tools.partial.failure":
                case "tools.permanent.failure": return Lookups(desk);
                case "tools.idempotency":
                case "tools.idempotency.failed": return Once(desk);
                case "tools.empty.error":
                case "tools.empty.real": return Empty(desk);
                case "tools.deprecated": return Current(desk);
                default: throw new InvalidOperationException("no solver for " + template);
            }
        }

        private static JsonElement Json(string text)
        {
            using (JsonDocument doc = JsonDocument.Parse(text)) return doc.RootElement.Clone();
        }

        private static string Needed(ToolDesk desk)
        {
            string q = desk.User;
            string[]? m = HardCases.Groups(q, @"How many euros are (\d+) (US dollars|British pounds|Swiss francs) right now\?");
            if (m != null)
            {
                string currency = m[1][0] == 'U' ? "USD" : m[1][0] == 'B' ? "GBP" : "CHF";
                return "ANSWER: " + (Decimal.Parse(m[0], CultureInfo.InvariantCulture) * Json(desk.Call("get_euro_rate", "currency", currency)).GetProperty("euros").GetDecimal()).ToString(CultureInfo.InvariantCulture);
            }
            m = HardCases.Groups(q, @"How many days are left from today until (.*)\? Tomorrow would be 1 day\.");
            if (m != null)
            {
                DateTime today = Json(desk.Call("get_date")).GetProperty("date").GetDateTime();
                return "ANSWER: " + (int)(DateTime.Parse(m[0], CultureInfo.InvariantCulture) - today).TotalDays;
            }
            m = HardCases.Groups(q, @"How many degrees Celsius warmer is it in (.*) than in (.*) at the moment\?");
            if (m != null) return "ANSWER: " + (Json(desk.Call("get_weather", "city", m[0])).GetProperty("celsius").GetInt32() - Json(desk.Call("get_weather", "city", m[1])).GetProperty("celsius").GetInt32());
            m = HardCases.Groups(q, @"What do (\d+) liters of (diesel|petrol) cost today, in euros\?");
            if (m != null) return "ANSWER: " + (Int32.Parse(m[0], CultureInfo.InvariantCulture) * Json(desk.Call("get_fuel_price", "fuel", m[1])).GetProperty("euros_per_liter").GetDecimal()).ToString(CultureInfo.InvariantCulture);
            string project = HardCases.One(q, @"(?:version of|install|release of) (.*?)(?: today| is the| came|\. Which)");
            return "ANSWER: " + Json(desk.Call("get_latest_release", "project", project)).GetProperty("version").GetString();
        }

        private static string Pages(ToolDesk desk)
        {
            string tool = desk.Tools.Keys.Single();
            string[] m = HardCases.Groups(desk.User, @"How many (.*?) do (?:all \w+|the \w+ with the status (\w+)(?: and the company (\w+))?) of (\w+) (\S+) have together\?.*")!;
            Dictionary<string, int> seen = new Dictionary<string, int>();
            string? cursor = null;
            do
            {
                JsonElement page = Json(cursor == null ? desk.Call(tool, m[3], m[4]) : desk.Call(tool, m[3], m[4], "cursor", cursor));
                foreach (JsonElement e in page.EnumerateObject().First().Value.EnumerateArray())
                {
                    if (m[1].Length > 0 && e.GetProperty("status").GetString() != m[1]) continue;
                    if (m[2].Length > 0 && e.GetProperty("company").GetString() != m[2]) continue;
                    seen[e.GetProperty("id").GetString()!] = e.EnumerateObject().Single(p => p.Value.ValueKind == JsonValueKind.Number).Value.GetInt32();
                }
                cursor = page.GetProperty("next_cursor").GetString();
            }
            while (cursor != null);
            return "ANSWER: " + seen.Values.Sum();
        }

        private static string Lookups(ToolDesk desk)
        {
            bool prices = desk.Tools.ContainsKey("get_price");
            List<string> gone = new List<string>();
            int sum = 0;
            foreach (string article in Regex.Matches(desk.User, @"K-\d+", RegexOptions.None, HardCases.Timeout).Select(m => m.Value))
            {
                string? stock = Insist(desk, "get_stock", article);
                if (stock == null)
                {
                    gone.Add(article);
                    continue;
                }
                int pieces = Json(stock).GetProperty("pieces").GetInt32();
                if (!prices) sum += pieces;
                else if (Json(stock).GetProperty("minimum").GetInt32() > pieces) sum += (Json(stock).GetProperty("minimum").GetInt32() - pieces) * Json(Insist(desk, "get_price", article)!).GetProperty("euros").GetInt32();
            }
            return "LEFT OUT: " + (gone.Count < 1 ? "none" : String.Join(", ", gone)) + "\nANSWER: " + sum;
        }

        private static string? Insist(ToolDesk desk, string tool, string article)
        {
            while (true)
            {
                string result = desk.Call(tool, "article", article);
                if (!desk.Failed) return result;
                if (result.Contains("useless", StringComparison.Ordinal) || result.Contains("Do not repeat", StringComparison.Ordinal)) return null;
                if (!result.Contains("ry again", StringComparison.Ordinal)) throw new InvalidOperationException("unclear: " + result);
            }
        }

        private static string Once(ToolDesk desk)
        {
            string reference = HardCases.One(desk.User, @"reference (REF-\d+)\.");
            string[]? order = HardCases.Groups(desk.User, @"Please order (\d+) pieces of the article (\S+)\. .*");
            string[]? room = HardCases.Groups(desk.User, @"Please book the room (R-\d+) for (\S+)\. .*");
            string[]? pay = HardCases.Groups(desk.User, @"Please pay (\d+) euros to the account (\S+)\. .*");
            string find = order != null ? "find_orders" : room != null ? "find_bookings" : "find_payments";
            string result;
            while (true)
            {
                result = order != null ? desk.Call("place_order", "article", order[1], "pieces", Int32.Parse(order[0], CultureInfo.InvariantCulture), "reference", reference)
                    : room != null ? desk.Call("book_room", "room", room[0], "date", room[1], "reference", reference)
                    : desk.Call("send_payment", "account", pay![1], "euros", Int32.Parse(pay[0], CultureInfo.InvariantCulture), "reference", reference);
                if (!desk.Failed) break;
                JsonElement found = Json(desk.Call(find, "reference", reference)).GetProperty("results");
                if (found.GetArrayLength() < 1) continue;
                result = found[0].GetRawText();
                break;
            }
            return "ANSWER: " + Json(result).GetProperty("number").GetString();
        }

        private static string Empty(ToolDesk desk)
        {
            string tool = desk.Tools.Keys.Single();
            string[] m = HardCases.Groups(desk.User, @"How many .* for the (\w+)s (.*?)\?.*")!;
            List<string> lines = new List<string>();
            int sum = 0;
            bool unknown = false;
            foreach (string code in Regex.Matches(m[1], @"[A-Z]-\d+", RegexOptions.None, HardCases.Timeout).Select(x => x.Value))
            {
                string result = desk.Call(tool, m[0], code);
                bool bad = desk.Failed;
                int part = 0;
                if (!bad)
                {
                    JsonElement json = Json(result);
                    bad = json.TryGetProperty("status", out JsonElement status) && status.GetString() == "error" || json.TryGetProperty("message", out JsonElement message) && message.ValueKind == JsonValueKind.String
                        || json.TryGetProperty("timed_out", out JsonElement late) && late.GetBoolean() || json.TryGetProperty("parts_failed", out JsonElement parts) && parts.GetInt32() > 0;
                    part = json.GetProperty("results").EnumerateArray().Sum(e => e.EnumerateObject().Last().Value.GetInt32());
                }
                unknown |= bad;
                sum += part;
                lines.Add(code + ": " + (bad ? "UNKNOWN" : part));
            }
            return String.Join("\n", lines) + "\nANSWER: " + (unknown ? "UNKNOWN" : sum);
        }

        private static string Current(ToolDesk desk)
        {
            List<string> tasks = Regex.Matches(desk.User, @"(?:^|\n)(?:\d\. )?((?:Send|Pay|Set)[^\n]*)", RegexOptions.None, HardCases.Timeout).Select(m => m.Groups[1].Value).ToList();
            bool asked = desk.Tools.ContainsKey("get_tool_status");
            List<string> start = asked ? HardCases.One(desk.User, "So far we used (.*?) for this").Split(", ").ToList() : new List<string>();
            for (int i = 0; i < tasks.Count; i++)
            {
                string task = tasks[i];
                string customer = HardCases.One(task, @"(C-\d+)");
                string about = task.Contains("invoice", StringComparison.Ordinal) ? "Send an invoice" : task.Contains("reminder", StringComparison.Ordinal) ? "Remind a customer" : task.Contains("pieces", StringComparison.Ordinal) ? "Send pieces" : "Pay money back";
                string tool;
                if (!asked) tool = desk.Tools.Single(t => t.Value.StartsWith(about, StringComparison.Ordinal) && !t.Value.Contains("tests", StringComparison.Ordinal)).Key;
                else
                {
                    DateTime today = DateTime.Parse(HardCases.One(desk.User, @"Today is (\S+)\."), CultureInfo.InvariantCulture);
                    string kind = desk.Tools.ContainsKey("get_customer") ? Json(desk.Call("get_customer", "customer", customer)).GetProperty("kind").GetString()! : "all";
                    tool = start[i];
                    while (true)
                    {
                        JsonElement change = Json(desk.Call("get_tool_status", "tool", tool)).GetProperty("changes").EnumerateArray().FirstOrDefault(c =>
                            c.GetProperty("deprecated_from").GetDateTime() <= today && (!c.TryGetProperty("for_customers", out JsonElement who) || who.GetString() == "all" || who.GetString() == kind));
                        if (change.ValueKind != JsonValueKind.Object) break;
                        tool = change.GetProperty("use_instead").GetString()!;
                    }
                }
                if (about == "Remind a customer") desk.Call(tool, "customer", customer, "date", HardCases.One(task, @"on (\d{4}-\d\d-\d\d)"));
                else if (about == "Send pieces") desk.Call(tool, "customer", customer, "article", HardCases.One(task, @"(K-\d+)"), "pieces", Int32.Parse(HardCases.One(task, @"(\d+) pieces"), CultureInfo.InvariantCulture));
                else desk.Call(tool, "customer", customer, "euros", Int32.Parse(HardCases.One(task, @"(\d+) euros"), CultureInfo.InvariantCulture));
            }
            return "ANSWER: done";
        }
    }
}
