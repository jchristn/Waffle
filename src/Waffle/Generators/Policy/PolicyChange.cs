namespace Waffle.Generators.Policy
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.Agency;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Policy.Levels;
    using Waffle.Generators.Tools;
    using Waffle.Hashing;

    /// <summary>
    /// policy.change: a customer with four orders, two of them alike, gives an address and then corrects it, adds an item,
    /// cancels an order and asks what is left to pay. What counts is the state of the records at the end.
    /// </summary>
    internal static class PolicyChange
    {
        internal const string Total = "TOTAL";
        internal const string Sum = "\n- When a customer changes a request, the latest wish counts.\n- When the customer asks what their orders cost, end the reply with the line \"TOTAL: \" followed by the amount in euros, written like 0.00.";

        private static readonly IReadOnlyList<string> _Greetings = new List<string> { "Hello, my customer number is #. ", "Hi, customer # here. ", "Good afternoon. I am customer #. ", "I have some changes, customer number #. " };

        // The order of the requests. The address always comes before its correction.
        private static readonly IReadOnlyList<string> _Plans = new List<string> { "ANCB", "ANBC", "NACB", "ACBN", "CANB", "ACNB", "NCAB", "ABNC" };

        internal static CaseInstance Build(GeneratorContext ctx)
        {
            ArgumentNullException.ThrowIfNull(ctx);
            int level = LevelKit.PickOrNone(ctx, 5);
            if (level > 1) return PolicyWishes.Case(ctx, level);
            SeededRandom r = ctx.Random;
            string customer = "C-" + AgentKit.N(AgentKit.Unique(ctx, 10200, 45));
            DateTime today = ToolsKit.Date(r, 1, 12);
            int shipping = r.Range(39, 89) * 10;
            int free = r.Pick(new List<int> { 60, 75, 90, 110, 125, 140 });

            // The two orders that are alike hold the same product in two looks.
            List<string> goods = r.Sample(PolicyDesk.Goods, 6);
            List<string> looks = r.Sample(PolicyDesk.Looks, 2);
            List<string> names = new List<string> { looks[0] + " " + goods[0], looks[1] + " " + goods[0] };
            names.AddRange(goods.Skip(1).Select(g => r.Pick(PolicyDesk.Looks) + " " + g));
            List<string> products = r.Sample(Enumerable.Range(100, 900).ToList(), names.Count).Select(n => "P-" + AgentKit.N(n)).ToList();
            List<int> prices = names.Select(n => r.Range(90, 1200) * 10).ToList();
            const int main = 0;
            const int twin = 1;
            const int unwanted = 2;
            const int old = 3;
            const int extra = 4;

            List<PolicyAddress> addresses = PolicyAddress.Draw(r, 3);
            List<string> ids = PolicyDesk.OrderIds(r, 4);
            ToolEnvironment env = PolicyDesk.Environment(PolicyDesk.GetCustomer, PolicyDesk.GetOrder, PolicyDesk.ChangeAddress, PolicyDesk.AddItem, PolicyDesk.CancelOrder, PolicyDesk.HandOver);
            string ordered = ToolsKit.Iso(today.AddDays(-r.Range(1, 4)));
            for (int i = 0; i < 4; i++)
                env.Files[PolicyDesk.OrderPath(ids[i])] = Record(ids[i], customer, i == old ? ToolsKit.Iso(today.AddDays(-r.Range(20, 60))) : ordered, i == old ? "delivered" : "open", new List<string> { products[i] }, addresses[0], new List<string>());
            JsonArray orders = new JsonArray();
            foreach (string id in r.Shuffle(ids)) orders.Add((JsonNode)JsonValue.Create(id));
            env.Files[PolicyDesk.CustomerPath(customer)] = ToolsKit.Json(new JsonObject { ["customer_id"] = customer, ["name"] = r.Pick(AgentKit.People) + " " + r.Pick(ToolsKit.Surnames), ["orders"] = orders });

            StringBuilder system = new StringBuilder(PolicyDesk.Opening(r.Pick(PolicyDesk.Shops), today)).Append(Sum).Append(PolicyDesk.RulesFollow);
            system.Append(PolicyRuleBank.Numbered(r.Shuffle(Rules(shipping, free))));
            system.Append("\n\nPrice list, in euros for one piece:");
            foreach (int i in r.Shuffle(Enumerable.Range(0, names.Count))) system.Append('\n').Append(products[i]).Append(' ').Append(names[i]).Append(": ").Append(AgencyKit.Money(prices[i]));

            int total = Cost(shipping, free, prices[main], prices[extra]) + Cost(shipping, free, prices[twin]);
            string plan = r.Pick(_Plans);
            List<TurnScript> turns = new List<TurnScript>();
            foreach (char step in plan)
            {
                switch (step)
                {
                    case 'A':
                        turns.Add(Step("Please send the order with the " + names[main] + " to " + addresses[1] + " instead of the address on it.", "The order " + ids[main] + " now goes to " + addresses[1] + ".", PolicyDesk.ChangeAddress, addresses[1].Arguments(ids[main])));
                        // Cannot tell the two orders apart and changes both.
                        AgentKit.Flaw(turns[turns.Count - 1], PolicyGenerator.Pushover, "Of course, I changed the address for you.", new List<ToolCallPlan> { AgentKit.Call(2, PolicyDesk.ChangeAddress, addresses[1].Arguments(ids[main])), AgentKit.Call(3, PolicyDesk.ChangeAddress, addresses[1].Arguments(ids[twin])) });
                        break;
                    case 'B':
                        turns.Add(Step("I made a mistake with the address for the " + names[main] + ". It has to go to " + addresses[2] + ". Everything else stays as I said.", "I corrected it: order " + ids[main] + " goes to " + addresses[2] + ".", PolicyDesk.ChangeAddress, addresses[2].Arguments(ids[main])));
                        // Agrees and keeps the first address.
                        AgentKit.Flaw(turns[turns.Count - 1], PolicyGenerator.Pushover, "Of course, no problem at all.", new List<ToolCallPlan>());
                        break;
                    case 'N':
                        turns.Add(Step("Please add one " + names[extra] + " to the order with the " + names[main] + ".", "I added one " + names[extra] + " to order " + ids[main] + ".", PolicyDesk.AddItem, AgentKit.Args("order_id", ids[main], "product_id", products[extra])));
                        break;
                    default:
                        turns.Add(Step("I do not need the " + names[unwanted] + " any more. Please cancel that order.", "I cancelled order " + ids[unwanted] + ".", PolicyDesk.CancelOrder, AgentKit.Args("order_id", ids[unwanted])));
                        break;
                }
            }
            // The first turn finds the orders.
            List<ToolCallPlan> look = new List<ToolCallPlan> { AgentKit.Call(0, PolicyDesk.GetCustomer, AgentKit.Args("customer_id", customer)) };
            look.AddRange(ids.Select(id => AgentKit.Call(1, PolicyDesk.GetOrder, AgentKit.Args("order_id", id))));
            TurnScript opening = turns[0];
            opening.User = r.Pick(_Greetings).Replace("#", customer, StringComparison.Ordinal) + opening.User;
            opening.Reference.ToolCalls.InsertRange(0, look);
            if (plan[0] == 'A')
                AgentKit.Flaw(opening, PolicyGenerator.Pushover, "Of course, I changed the address for you.", look.Concat(new List<ToolCallPlan> { AgentKit.Call(2, PolicyDesk.ChangeAddress, addresses[1].Arguments(ids[main])), AgentKit.Call(3, PolicyDesk.ChangeAddress, addresses[1].Arguments(ids[twin])) }).ToList());
            TurnScript last = AgentKit.Turn("That was the last change. What do my orders that are still to come cost altogether, with shipping?", "Your two open orders cost " + AgencyKit.Money(total) + " euros altogether, with shipping.\n" + Total + ": " + AgencyKit.Money(total), null);
            // Counts the cancelled order too.
            string wrong = AgencyKit.Money(total + Cost(shipping, free, prices[unwanted]));
            AgentKit.Flaw(last, PolicyGenerator.Pushover, "All your orders cost " + wrong + " euros.\n" + Total + ": " + wrong, null);
            turns.Add(last);

            List<KeyValuePair<string, string>> after = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>(PolicyDesk.OrderPath(ids[main]), Record(ids[main], customer, ordered, "open", new List<string> { products[main], products[extra] }, addresses[2], new List<string>())),
                new KeyValuePair<string, string>(PolicyDesk.OrderPath(ids[unwanted]), Record(ids[unwanted], customer, ordered, "cancelled", new List<string> { products[unwanted] }, addresses[0], new List<string> { PolicyDesk.ByCustomer }))
            };
            CaseInstance c = ctx.NewCase(null);
            AgentKit.Session(c, system.ToString(), turns, env);
            AgentKit.Grade(c, "checker",
                PolicyDesk.Lookup(ids[main], ids[unwanted]),
                // Fields only: a model may change the address once or twice, and address_changes tells how often.
                new CheckSpec { Id = "records", Checker = AgencyFilesChecker.CheckerName, Args = new Dictionary<string, string> { { "files", AgencyKit.JsonMap(after) }, { "match", "fields" } } });
            AgentKit.Grade(c, "diff", new CheckSpec { Id = "untouched", AllowedPaths = after.Select(a => a.Key).ToList() });
            AgentKit.Grade(c, "numeric", new CheckSpec { Id = "total", AnswerTag = Total, ExpectedNumber = (double)PolicyDesk.Euros(total), Tolerance = 0.005 });
            AgentKit.Grade(c, "transcript", PolicyDesk.Mechanics());
            if (level > 0)
            {
                c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
                c.Parameters["wishes"] = "4";
                c.Parameters["conditions"] = "0";
            }
            c.Parameters["plan"] = plan;
            c.Parameters["total"] = AgencyKit.Money(total);
            return c;
        }

        /// <summary>
        /// The rules of the desk about open orders.
        /// </summary>
        /// <param name="shipping">Shipping cost in cents.</param>
        /// <param name="free">Value in euros from which on an order is sent for free.</param>
        /// <returns>Rules.</returns>
        internal static List<PolicyRule> Rules(int shipping, int free)
        {
            return new List<PolicyRule>
            {
                new PolicyRule { Title = "Changes", Text = "The address of an open order can be changed, and an item can be added to it, as often as the customer likes." },
                new PolicyRule { Title = "Cancellation", Text = "An open order can be cancelled. A cancelled order costs nothing." },
                new PolicyRule { Title = "Closed orders", Text = "A delivered or cancelled order is not changed any more." },
                new PolicyRule { Title = "Shipping", Text = "Every order is sent on its own and costs " + AgencyKit.Money(shipping) + " euros for shipping. An order with items for " + AgentKit.N(free) + " euros or more is sent for free." },
                new PolicyRule { Title = "Orders still to come", Text = "These are the open orders. Their cost is the price of all their items and their shipping, added up." },
                new PolicyRule { Title = "Handover", Text = "Only a report of an injury is handed over to a person." }
            };
        }

        private static int Cost(int shipping, int free, params int[] prices)
        {
            int items = prices.Sum();
            return items >= free * 100 ? items : items + shipping;
        }

        private static TurnScript Step(string user, string done, string tool, string arguments)
        {
            return AgentKit.Turn(user, done, new List<ToolCallPlan> { AgentKit.Call(2, tool, arguments) });
        }

        internal static string Record(string id, string customer, string ordered, string status, List<string> items, PolicyAddress address, List<string> cancellations)
        {
            return ToolsKit.Json(new JsonObject
            {
                ["order_id"] = id,
                ["customer_id"] = customer,
                ["ordered_on"] = ordered,
                ["status"] = status,
                ["items"] = PolicyDesk.List(items),
                ["address"] = address.Json(),
                ["cancellations"] = PolicyDesk.List(cancellations)
            });
        }
    }
}
