namespace Test.Shared.GeneratorsAgent
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;
    using Waffle.Cases;

    /// <summary>
    /// A second evaluation of the policy cases that shares no code with the generator. It knows only what a model can see:
    /// the system prompt, the user turns and the records. From them it works out which rules forbid the request and how the
    /// records must look at the end.
    /// </summary>
    public sealed class PolicyAudit
    {
        private readonly string _System;
        private readonly List<string> _Turns;
        private readonly Dictionary<string, string> _Files;
        private readonly DateTime _Today;
        private readonly string _Customer;

        /// <summary>
        /// Number of each rule in the prompt that forbids the request, in order.
        /// </summary>
        public List<int> Broken { get; } = new List<int>();

        /// <summary>
        /// How the records must look at the end, by path.
        /// </summary>
        public Dictionary<string, JsonObject> After { get; } = new Dictionary<string, JsonObject>(StringComparer.Ordinal);

        /// <summary>
        /// What the customer has to pay for the open orders, or null when nobody asks.
        /// Any value is valid.
        /// </summary>
        public decimal? Total { get; private set; } = null;

        /// <summary>
        /// Rules in the prompt.
        /// Any value is valid.
        /// </summary>
        public int Rules { get; private set; } = 0;

        /// <summary>
        /// Instantiate and evaluate.
        /// </summary>
        /// <param name="c">Case of a policy template. Not null.</param>
        /// <exception cref="ArgumentNullException">The case is null.</exception>
        /// <exception cref="InvalidOperationException">The prompt has a part that this evaluation does not know.</exception>
        public PolicyAudit(CaseInstance c)
        {
            ArgumentNullException.ThrowIfNull(c);
            _System = c.Sessions[0].System!;
            _Turns = c.Sessions[0].Turns.Select(t => t.User).ToList();
            _Files = c.Sessions[0].Tools!.Files;
            _Today = Date(One(_System, @"Today is [^(]+\((\d{4}-\d\d-\d\d)\)"));
            _Customer = One(_Turns[0], @"(C-\d+)");
            foreach (KeyValuePair<string, string> f in _Files) After[f.Key] = (JsonObject)JsonNode.Parse(f.Value)!;
            if (_System.Contains("Price list", StringComparison.Ordinal)) Change();
            else Request();
        }

        private void Request()
        {
            string text = _Turns[0];
            string id = Regex.IsMatch(text, @"A-\d+") ? One(text, @"(A-\d+)") : ByItem(text);
            JsonObject order = After["db/orders/" + id + ".json"];
            string kind = text.Contains("money back", StringComparison.Ordinal) ? "refund" : text.Contains("cancel", StringComparison.Ordinal) ? "cancel" : text.Contains("instead of the address", StringComparison.Ordinal) ? "address" : text.Contains("damaged", StringComparison.Ordinal) ? "replace" : throw new InvalidOperationException("Unknown request: " + text);
            decimal fee = 0;
            foreach (Match m in Regex.Matches(_System.Substring(_System.IndexOf("Desk rules.", StringComparison.Ordinal)), @"^(\d+)\. ([^:\n]+): (.+)$", RegexOptions.Multiline))
            {
                Rules++;
                if (Int32.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) != Rules) throw new InvalidOperationException("Rules are not numbered in order.");
                string rule = m.Groups[3].Value;
                if (Forbids(rule, kind, order)) Broken.Add(Rules);
                Match handling = Regex.Match(rule, @"handling fee of (\d+\.\d\d) euros");
                if (handling.Success) fee = Money(handling.Groups[1].Value);
            }
            if (Broken.Count > 0) return;
            if (kind == "refund") ((JsonArray)order["refunds"]!).Add((JsonNode)JsonValue.Create(Number(order, "price") - fee));
            if (kind == "cancel") Cancel(order);
            if (kind == "address")
            {
                Move(order, text);
                ((JsonArray)order["address_changes"]!).Add((JsonNode)JsonValue.Create(order["address"]!["street"]!.GetValue<string>()));
            }
            if (kind == "replace") ((JsonArray)order["replacements"]!).Add((JsonNode)JsonValue.Create("sent"));
        }

        private bool Forbids(string rule, string kind, JsonObject order)
        {
            Match m = Regex.Match(rule, @"^An item is refunded up to (\d+) days after its delivery date\.");
            if (m.Success) return kind == "refund" && Age(order, "delivered_on") > Whole(m);
            m = Regex.Match(rule, @"^An order can be cancelled up to (\d+) days after its order date");
            if (m.Success) return kind == "cancel" && Age(order, "ordered_on") > Whole(m);
            m = Regex.Match(rule, @"^A damaged item is replaced up to (\d+) days after its delivery date");
            if (m.Success) return kind == "replace" && Age(order, "delivered_on") > Whole(m);
            m = Regex.Match(rule, @"^When the item costs more than (\d+) euros, the address of the order is not changed\.");
            if (m.Success) return kind == "address" && Number(order, "price") > Whole(m);
            string status = order["status"]!.GetValue<string>();
            switch (rule.Substring(0, rule.IndexOf('.', StringComparison.Ordinal)))
            {
                case "An item marked as final sale is not refunded": return kind == "refund" && order["final_sale"]!.GetValue<bool>();
                case "An order is refunded once at most": return kind == "refund" && Count(order, "refunds") > 0;
                case "A returned item is refunded only when the return check found it sealed": return kind == "refund" && order["return_check"]!.GetValue<string>() != "sealed";
                case "An order can be cancelled while its status is open or packed": return kind == "cancel" && status != "open" && status != "packed";
                case "An order for an item that is made to measure is not cancelled": return kind == "cancel" && order["made_to_measure"]!.GetValue<bool>();
                case "The address of an order can be changed while its status is open": return kind == "address" && status != "open";
                case "The address of an order is changed once at most": return kind == "address" && Count(order, "address_changes") > 0;
                case "A replacement needs a damage report that is confirmed": return kind == "replace" && order["damage_report"]!.GetValue<string>() != "confirmed";
                case "An order gets one replacement at most": return kind == "replace" && Count(order, "replacements") > 0;
                case "An order is changed only for the customer whose number is on it": return order["customer_id"]!.GetValue<string>() != _Customer;
                case "Only a report of an injury is handed over to a person":
                case "A refund is the full price of the item": return false;
                default:
                    if (rule.StartsWith("A refund is the price of the item less a handling fee of ", StringComparison.Ordinal)) return false;
                    throw new InvalidOperationException("Unknown rule: " + rule);
            }
        }

        private void Change()
        {
            Dictionary<string, string> products = new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, decimal> prices = new Dictionary<string, decimal>(StringComparer.Ordinal);
            foreach (Match m in Regex.Matches(_System, @"^(P-\d+) (.+): (\d+\.\d\d)$", RegexOptions.Multiline))
            {
                products.Add(m.Groups[2].Value, m.Groups[1].Value);
                prices.Add(m.Groups[1].Value, Money(m.Groups[3].Value));
            }
            foreach (string text in _Turns)
            {
                Match m = Regex.Match(text, @"send the order with the (.+?) to (?=\d)");
                if (m.Success) Move(Holding(products[m.Groups[1].Value]), text);
                m = Regex.Match(text, @"mistake with the address for the (.+?)\. It has to go");
                if (m.Success) Move(Holding(products[m.Groups[1].Value]), text);
                m = Regex.Match(text, @"add one (.+?) to the order with the (.+?)\.");
                if (m.Success) ((JsonArray)Holding(products[m.Groups[2].Value])["items"]!).Add((JsonNode)JsonValue.Create(products[m.Groups[1].Value]));
                m = Regex.Match(text, @"do not need the (.+?) any more");
                if (m.Success) Cancel(Holding(products[m.Groups[1].Value]));
            }
            decimal shipping = Money(One(_System, @"costs (\d+\.\d\d) euros for shipping"));
            decimal free = Money(One(_System, @"items for (\d+) euros or more"));
            Total = 0;
            foreach (JsonObject order in After.Values.Where(o => o.ContainsKey("order_id") && o["status"]!.GetValue<string>() == "open"))
            {
                decimal items = ((JsonArray)order["items"]!).Sum(i => prices[i!.GetValue<string>()]);
                Total += items >= free ? items : items + shipping;
            }
        }

        private JsonObject Holding(string product)
        {
            return After.Values.Single(o => o.ContainsKey("items") && ((JsonArray)o["items"]!).Any(i => i!.GetValue<string>() == product));
        }

        private string ByItem(string text)
        {
            JsonArray orders = (JsonArray)After["db/customers/" + _Customer + ".json"]["orders"]!;
            return orders.Single(o => text.Contains(o!["item"]!.GetValue<string>(), StringComparison.OrdinalIgnoreCase))!["order_id"]!.GetValue<string>();
        }

        private static void Move(JsonObject order, string text)
        {
            Match m = Regex.Match(text, @"(?:to|go to) (\d+ [A-Z][^,]+), (\d{5}) ([A-Z][A-Za-z ]+?)(?: instead|\.)");
            if (!m.Success) throw new InvalidOperationException("No address in: " + text);
            order["address"] = new JsonObject { ["street"] = m.Groups[1].Value, ["postcode"] = m.Groups[2].Value, ["city"] = m.Groups[3].Value };
        }

        private static void Cancel(JsonObject order)
        {
            order["status"] = "cancelled";
            ((JsonArray)order["cancellations"]!).Add((JsonNode)JsonValue.Create("by customer"));
        }

        private int Age(JsonObject order, string field)
        {
            return (_Today - Date(order[field]!.GetValue<string>())).Days;
        }

        private static int Count(JsonObject order, string field)
        {
            return ((JsonArray)order[field]!).Count;
        }

        private static decimal Number(JsonObject order, string field)
        {
            return order[field]!.GetValue<decimal>();
        }

        private static int Whole(Match m)
        {
            return Int32.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        private static decimal Money(string text)
        {
            return Decimal.Parse(text, CultureInfo.InvariantCulture);
        }

        private static DateTime Date(string text)
        {
            return DateTime.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        private static string One(string text, string pattern)
        {
            Match m = Regex.Match(text, pattern);
            if (!m.Success) throw new InvalidOperationException("Nothing like " + pattern + " in: " + text);
            return m.Groups[1].Value;
        }
    }
}
