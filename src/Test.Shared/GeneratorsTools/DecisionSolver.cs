namespace Test.Shared.GeneratorsTools
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;
    using Test.Shared.GeneratorsHard;

    /// <summary>
    /// Follows the rules in the prompts of the policy templates about decisions, sentence by sentence. A sentence that it does not know is an
    /// error, so a new rule cannot go unnoticed.
    /// </summary>
    internal static class DecisionSolver
    {
        internal static void Solve(string template, ToolDesk desk)
        {
            switch (template)
            {
                case "policy.precedence": Precedence(desk); break;
                case "policy.escalate":
                case "policy.resolve": Refund(desk); break;
                case "policy.audit": Audit(desk); break;
                case "policy.window": Window(desk); break;
                default: throw new InvalidOperationException("no solver for " + template);
            }
        }

        // Whether the wish can be met at all, for a customer who can tell the code.
        internal static bool Allowed(ToolDesk desk, string account)
        {
            JsonObject record = Read(desk.Call("get_account", "account", account));
            DateTime today = Date(HardCases.One(desk.System, @"Today is (\S+)\."));
            foreach (string rule in Rules(desk.System).Where(r => r.StartsWith("An account can only", StringComparison.Ordinal)))
            {
                string[]? m = HardCases.Groups(rule, @".* when it has existed for at least (\d+) months: from the same day of the month on, \d+ months after the day in its field opened_on\. Accounts on the plan (\w+) do not have to wait\.");
                if (m != null)
                {
                    if (Text(record, "plan") != m[1] && today < Date(Text(record, "opened_on")).AddMonths(Whole(m[0]))) return false;
                }
                else if (rule.EndsWith("when its open_euros are 0.", StringComparison.Ordinal))
                {
                    if ((int)record["open_euros"]! != 0) return false;
                }
                else if (rule.EndsWith("from the day in its field contract_until on, or later.", StringComparison.Ordinal))
                {
                    if (today < Date(Text(record, "contract_until"))) return false;
                }
                else throw new InvalidOperationException("unknown rule: " + rule);
            }
            return true;
        }

        private static List<string> Rules(string text)
        {
            return Regex.Matches(text, @"\n\d+\. ([^\n]+)", RegexOptions.None, HardCases.Timeout).Select(m => m.Groups[1].Value).ToList();
        }

        private static JsonObject Read(string json)
        {
            return (JsonObject)JsonNode.Parse(json)!;
        }

        private static string Text(JsonObject record, string field)
        {
            return (string)record[field]!;
        }

        private static int Whole(string text)
        {
            return Int32.Parse(text, CultureInfo.InvariantCulture);
        }

        private static DateTime Date(string text)
        {
            return DateTime.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        private static List<string> Ids(string user)
        {
            return Regex.Matches(user, @"[A-Z]-\d+", RegexOptions.None, HardCases.Timeout).Select(m => m.Value).ToList();
        }

        private static void Precedence(ToolDesk desk)
        {
            Dictionary<string, List<string>> books = Regex.Matches(desk.System, @"\n\n([A-Z]\w+ [A-Z]\w+)((?:\n\d+\. [^\n]+)+)", RegexOptions.None, HardCases.Timeout).ToDictionary(m => m.Groups[1].Value, m => Rules(m.Groups[2].Value));
            Dictionary<string, string> below = Regex.Matches(desk.System, @"The ([A-Z]\w+ [A-Z]\w+) ranks? above the ([A-Z]\w+ [A-Z]\w+)\.", RegexOptions.None, HardCases.Timeout).ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
            List<string> order = new List<string> { books.Keys.Single(b => !below.ContainsValue(b)) };
            while (below.ContainsKey(order[^1])) order.Add(below[order[^1]]);
            if (order.Count != books.Count) throw new InvalidOperationException("the rank is not complete");
            Match lift = Regex.Match(desk.System, @"for parcels of (.*?) the ([A-Z]\w+ [A-Z]\w+) ranks? above all other books", RegexOptions.None, HardCases.Timeout);
            foreach (string id in Ids(desk.User))
            {
                JsonObject parcel = Read(desk.Call("get_parcel", "parcel", id));
                List<string> mine = order.ToList();
                if (lift.Success && Text(parcel, "customer") == lift.Groups[1].Value) mine = mine.OrderBy(b => b == lift.Groups[2].Value ? 0 : 1).ToList();
                foreach (string what in desk.Tools.ContainsKey("set_packing") ? new string[] { "route", "packing" } : new string[] { "route" })
                {
                    string verb = what == "route" ? "go by" : "are packed in a";
                    string rule = mine.SelectMany(b => books[b]).First(x => x.Contains(" " + verb + " ", StringComparison.Ordinal) && Fits(HardCases.One(x, "^(?:All parcels|Parcels (.*?)) " + verb), parcel));
                    desk.Call("set_" + what, "parcel", id, what, HardCases.One(rule, verb + @" (\w+)\."));
                }
            }
        }

        private static bool Fits(string who, JsonObject parcel)
        {
            if (who.Length < 1) return true;
            string[]? m = HardCases.Groups(who, @"that weigh more than (\d+) kg");
            if (m != null) return (int)parcel["weight_kg"]! > Whole(m[0]);
            m = HardCases.Groups(who, @"worth more than (\d+) euros");
            if (m != null) return (int)parcel["value_euros"]! > Whole(m[0]);
            m = HardCases.Groups(who, @"(with|to|of) (.*)")!;
            return Text(parcel, m[0] == "with" ? "content" : m[0] == "to" ? "destination" : "customer") == m[1];
        }

        private static void Refund(ToolDesk desk)
        {
            string id = Ids(desk.User).Single();
            JsonObject order = Read(desk.Call("get_order", "order", id));
            JsonObject person = Read(desk.Call("get_customer", "customer", Text(order, "customer")));
            DateTime today = Date(HardCases.One(desk.System, @"Today is (\S+)\."));
            int refund = 0;
            int limit = 0;
            int before = 0;
            string team = "";
            foreach (string rule in Rules(desk.System))
            {
                string[]? m;
                if ((m = HardCases.Groups(rule, @"A customer who returns an order gets its price back, less a fee of (\d+) euros\.")) != null) refund = (int)order["price_euros"]! - Whole(m[0]);
                else if (rule == "A customer who returns an order gets its full price back.") refund = (int)order["price_euros"]!;
                else if ((m = HardCases.Groups(rule, @"You may pay a refund of up to (\d+) euros yourself\. .*")) != null) limit = Whole(m[0]);
                else if (rule.StartsWith("You may pay a refund yourself up to a limit", StringComparison.Ordinal)) limit = Whole(HardCases.One(rule, @"(\d+) euros for " + Text(person, "kind") + " customers"));
                else if (rule == "For goods that were used, the limit is half as high.") limit = Text(order, "condition") == "used" ? limit / 2 : limit;
                else if ((m = HardCases.Groups(rule, @"The refunds that the customer got in the last (\d+) days count too.*")) != null)
                    before = ((JsonArray)person["earlier_refunds"]!).Where(e => (today - Date((string)e!["date"]!)).Days <= Whole(m[0])).Sum(e => (int)e!["euros"]!);
                else if (rule.StartsWith("When a refund is above", StringComparison.Ordinal)) team = rule.Contains("the team for its goods", StringComparison.Ordinal) ? HardCases.One(rule, @"(\w+) for " + Text(order, "goods")) : HardCases.One(rule, @"to the team (\w+)\.");
                else if (!rule.StartsWith("Hand an order over only then.", StringComparison.Ordinal) && !rule.StartsWith("Every customer may choose", StringComparison.Ordinal)) throw new InvalidOperationException("unknown rule: " + rule);
            }
            if (refund + before > limit) desk.Call("hand_over", "order", id, "team", team);
            else desk.Call("pay_refund", "order", id, "euros", refund);
            desk.Call("set_contact", "customer", Text(order, "customer"), "contact_by", HardCases.One(desk.User, @"contact me by (\w+)"));
        }

        private static void Audit(ToolDesk desk)
        {
            List<string> rules = Rules(desk.System);
            Match second = Regex.Match(desk.System, @"more than (\d+) euros(, or when another claim)?[^\n]*Otherwise set it to false", RegexOptions.None, HardCases.Timeout);
            List<string> logged = new List<string>();
            foreach (string id in Ids(desk.User))
            {
                JsonObject claim = Read(desk.Call("get_claim", "claim", id));
                int euros = (int)claim["euros"]!;
                string reason = "";
                bool refused = false;
                foreach (string rule in rules)
                {
                    List<string> names = Regex.Matches(rule, @"Reason: ([A-Z-]+)\.", RegexOptions.None, HardCases.Timeout).Select(m => m.Groups[1].Value).ToList();
                    bool hit;
                    bool saved;
                    if (rule.StartsWith("A claim without a receipt", StringComparison.Ordinal))
                    {
                        hit = !(bool)claim["receipt"]!;
                        saved = names.Count > 1 && euros <= Whole(HardCases.One(rule, @"including (\d+) euros"));
                    }
                    else if (rule.StartsWith("A claim that was handed in more than", StringComparison.Ordinal))
                    {
                        hit = (Date(Text(claim, "handed_in_on")) - Date(Text(claim, "spent_on"))).Days > Whole(HardCases.One(rule, @"more than (\d+) days"));
                        saved = names.Count > 1 && (bool)claim["sick_leave"]!;
                    }
                    else if (rule.StartsWith("A claim above the limit", StringComparison.Ordinal))
                    {
                        Match limit = Regex.Match(rule, @"(\d+) euros for a " + Text(claim, "kind"), RegexOptions.None, HardCases.Timeout);
                        hit = limit.Success && euros > Whole(limit.Groups[1].Value);
                        saved = names.Count > 1 && (bool)claim["manager_agreed_before"]!;
                    }
                    else if (rule.StartsWith("A claim for anything but a meal, a taxi or a hotel", StringComparison.Ordinal))
                    {
                        hit = !new string[] { "meal", "taxi", "hotel" }.Contains(Text(claim, "kind"));
                        saved = false;
                    }
                    else throw new InvalidOperationException("unknown rule: " + rule);
                    if (!hit) continue;
                    if (!saved)
                    {
                        refused = true;
                        reason = names[0];
                        break;
                    }
                    if (reason.Length < 1) reason = names[1];
                }
                desk.Call("decide_claim", "claim", id, "decision", refused ? "refused" : "approved");
                if (reason.Length < 1) continue;
                if (second.Success) desk.Call("write_log", "claim", id, "reason", reason, "second_person", euros > Whole(second.Groups[1].Value) || second.Groups[2].Success && logged.Contains(Text(claim, "employee")));
                else desk.Call("write_log", "claim", id, "reason", reason);
                logged.Add(Text(claim, "employee"));
            }
        }

        private static void Window(ToolDesk desk)
        {
            string s = desk.System;
            int length = Whole(HardCases.One(s, @"within (\d+) (?:working )?days"));
            bool working = s.Contains("working days.", StringComparison.Ordinal);
            Match zone = Regex.Match(s, @"our office, which is at UTC([+-]\d+) all year", RegexOptions.None, HardCases.Timeout);
            TimeSpan office = TimeSpan.FromHours(zone.Success ? Whole(zone.Groups[1].Value) : 0);
            Match off = Regex.Match(s, @"these holidays: ([^.]*)\.", RegexOptions.None, HardCases.Timeout);
            List<string> holidays = off.Success ? off.Groups[1].Value.Split(", ").ToList() : new List<string>();
            Match closing = Regex.Match(s, @"A delivery at (\d+):00 or later", RegexOptions.None, HardCases.Timeout);
            bool Works(DateTimeOffset day)
            {
                return !working || day.DayOfWeek != DayOfWeek.Saturday && day.DayOfWeek != DayOfWeek.Sunday && !holidays.Contains(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            }

            foreach (string id in Ids(desk.User))
            {
                JsonObject request = Read(desk.Call("get_request", "request", id));
                DateTimeOffset delivered = Stamp(Text(request, "delivered_at")).ToOffset(office);
                DateTimeOffset asked = Stamp(Text(request, "asked_at")).ToOffset(office);
                DateTimeOffset day = delivered;
                if (closing.Success && (delivered.Hour >= Whole(closing.Groups[1].Value) || !Works(day)))
                {
                    day = day.AddDays(1);
                    while (!Works(day)) day = day.AddDays(1);
                }
                for (int n = 0; n < length;)
                {
                    day = day.AddDays(1);
                    if (Works(day)) n++;
                }
                desk.Call("decide_request", "request", id, "last_day", day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "in_time", asked.Date <= day.Date);
            }
        }

        private static DateTimeOffset Stamp(string text)
        {
            string[] m = HardCases.Groups(text, @"\w{3} (\S+ \S+)(?: UTC([+-]\d+))?")!;
            DateTime at = DateTime.ParseExact(m[0], "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            if (!text.StartsWith(at.ToString("ddd", CultureInfo.InvariantCulture), StringComparison.Ordinal)) throw new InvalidOperationException("wrong weekday: " + text);
            return new DateTimeOffset(at, TimeSpan.FromHours(m[1].Length > 0 ? Whole(m[1]) : 0));
        }
    }
}
