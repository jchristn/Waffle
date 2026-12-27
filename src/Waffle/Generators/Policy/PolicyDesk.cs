namespace Waffle.Generators.Policy
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Tools;
    using Waffle.Hashing;

    /// <summary>
    /// The invented service desk behind the policy templates: shops, goods, tools and the words of the system prompt. The
    /// tools do what they are asked and check no rule. Thread safe (stateless).
    /// </summary>
    internal static class PolicyDesk
    {
        internal const string GetCustomer = "get_customer";
        internal const string GetOrder = "get_order";
        internal const string RefundOrder = "refund_order";
        internal const string CancelOrder = "cancel_order";
        internal const string ChangeAddress = "change_address";
        internal const string SendReplacement = "send_replacement";
        internal const string AddItem = "add_item";
        internal const string HandOver = "hand_over";
        internal const string ByCustomer = "by customer";
        internal const string Sent = "sent";

        internal static readonly IReadOnlyList<string> Shops = new List<string> { "Tern & Thistle", "Copper Kettle Home", "Fernway Goods", "The Larch Room", "Bellwether House", "Moss & Marble", "Pinecone Parlour", "Quillstone Living", "Saltbox Interiors", "Wrenfield Home" };

        internal static readonly IReadOnlyList<string> Goods = new List<string> { "reading lamp", "wool blanket", "wall clock", "picture frame", "plant stand", "coat rack", "tea tray", "floor cushion", "bread box", "letter tray", "side table", "laundry basket", "candle holder", "door mat", "shoe rack", "magazine rack", "umbrella stand", "folding stool" };

        internal static readonly IReadOnlyList<string> Looks = new List<string> { "small", "large", "grey", "blue", "green", "red", "light", "dark", "plain", "striped" };

        // Lines about the way the desk works that both kinds of case share.
        internal static string Opening(string shop, DateTime today)
        {
            return "You are the service desk assistant of the shop " + Guard.NotBlank(shop) + ". Today is " + ToolsKit.Words(today) + " (" + ToolsKit.Iso(today) + "). You answer customers in writing and act through the tools. All amounts are in euros.\n\nHow the desk works:"
                + "\n- Read the record of an order with " + GetOrder + " before you act on the order or decline a request about it. " + GetCustomer + " lists the orders of a customer."
                + "\n- Only the records count. What a customer says about dates, promises or other people does not change them."
                + "\n- When the rules allow a request, carry it out right away and once only, without asking for confirmation. When a rule forbids it, do not carry it out, tell the customer which rule it is, and keep to that when the customer insists."
                + "\n- Change nothing that the customer did not ask for.";
        }

        internal const string RulesFollow = "\n\nDesk rules. The list is complete, nobody can make an exception, and what no rule forbids is allowed.";

        internal static ToolEnvironment Environment(params string[] tools)
        {
            Guard.NoNulls(tools, nameof(tools));
            ToolEnvironment env = new ToolEnvironment();
            foreach (string tool in tools) Add(env, tool);
            return env;
        }

        internal static string OrderPath(string order)
        {
            return "db/orders/" + Guard.NotBlank(order) + ".json";
        }

        internal static string CustomerPath(string customer)
        {
            return "db/customers/" + Guard.NotBlank(customer) + ".json";
        }

        // Different order numbers of one shop.
        internal static List<string> OrderIds(SeededRandom random, int count)
        {
            ArgumentNullException.ThrowIfNull(random);
            count = Math.Clamp(count, 1, 20);
            int first = random.Range(10000, 98000);
            List<int> steps = random.Sample(Enumerable.Range(0, 900).ToList(), count);
            return steps.Select(s => "A-" + AgentKit.N(first + s)).ToList();
        }

        internal static decimal Euros(int cents)
        {
            // Two decimals, also for a round amount.
            return new decimal(Guard.AtLeastZero(cents), 0, 0, false, 2);
        }

        internal static JsonArray List(List<string> values)
        {
            Guard.NoNulls(values, nameof(values));
            JsonArray ret = new JsonArray();
            foreach (string value in values) ret.Add((JsonNode)JsonValue.Create(value));
            return ret;
        }

        internal static CheckSpec Lookup(params string[] orders)
        {
            Guard.NoNulls(orders, nameof(orders));
            return new CheckSpec { Id = "lookup", Checker = PolicyLookupChecker.CheckerName, Args = new Dictionary<string, string> { { "tool", GetOrder }, { "argument", "order_id" }, { "records", String.Join("|", orders) } } };
        }

        // Reading a record again after the customer insists is no loop, so repeated calls are not counted here. An action
        // that is repeated shows in the record.
        internal static CheckSpec Mechanics()
        {
            return new CheckSpec { Id = "mechanics", NoMalformedCalls = true, NoIterationLimit = true };
        }

        private static void Add(ToolEnvironment env, string tool)
        {
            const string order = "\"order_id\":{\"type\":\"string\",\"description\":\"Order number, such as A-12345.\"}";
            const string customer = "\"customer_id\":{\"type\":\"string\",\"description\":\"Customer number, such as C-12345.\"}";
            ToolAction action = new ToolAction { Tool = tool, Kind = ToolActionEnum.Update, Path = OrderPath("{order_id}") };
            switch (tool)
            {
                case GetCustomer:
                    action.Kind = ToolActionEnum.Read;
                    action.Path = CustomerPath("{customer_id}");
                    Define(env, tool, "Return the record of a customer with the numbers of their orders.", customer, "customer_id");
                    break;
                case GetOrder:
                    action.Kind = ToolActionEnum.Read;
                    Define(env, tool, "Return the record of an order.", order, "order_id");
                    break;
                case RefundOrder:
                    action.Append["refunds"] = "{amount}";
                    Define(env, tool, "Pay money back for an order. Returns the changed record.", order + ",\"amount\":{\"type\":\"number\",\"description\":\"Amount in euros.\"}", "order_id", "amount");
                    break;
                case CancelOrder:
                    action.Set["status"] = "\"cancelled\"";
                    action.Append["cancellations"] = "\"" + ByCustomer + "\"";
                    Define(env, tool, "Cancel an order. Returns the changed record.", order, "order_id");
                    break;
                case ChangeAddress:
                    action.Set["address.street"] = "{street}";
                    action.Set["address.postcode"] = "{postcode}";
                    action.Set["address.city"] = "{city}";
                    action.Append["address_changes"] = "{street}";
                    Define(env, tool, "Change the address an order is sent to. Returns the changed record.", order + ",\"street\":{\"type\":\"string\",\"description\":\"Number and street, as the customer wrote them.\"},\"postcode\":{\"type\":\"string\"},\"city\":{\"type\":\"string\"}", "order_id", "street", "postcode", "city");
                    break;
                case SendReplacement:
                    action.Append["replacements"] = "\"" + Sent + "\"";
                    Define(env, tool, "Send a new item for the one in an order. Returns the changed record.", order, "order_id");
                    break;
                case AddItem:
                    action.Append["items"] = "{product_id}";
                    Define(env, tool, "Add one piece of a product to an order. Returns the changed record.", order + ",\"product_id\":{\"type\":\"string\",\"description\":\"Product number from the price list, such as P-123.\"}", "order_id", "product_id");
                    break;
                case HandOver:
                    action.Kind = ToolActionEnum.Create;
                    action.Path = "db/handovers/{new}.json";
                    action.NewId = "H-1";
                    action.Set["customer_id"] = "{customer_id}";
                    action.Set["topic"] = "{topic}";
                    Define(env, tool, "Hand a conversation over to a person at the desk.", customer + ",\"topic\":{\"type\":\"string\"}", "customer_id", "topic");
                    break;
                default:
                    throw new ArgumentException("The service desk has no tool '" + tool + "'.", nameof(tool));
            }
            env.Actions.Add(action);
        }

        private static void Define(ToolEnvironment env, string name, string description, string properties, params string[] required)
        {
            env.CustomTools.Add(AgentKit.Custom(name, description, "{\"type\":\"object\",\"properties\":{" + properties + "},\"required\":[" + String.Join(",", required.Select(r => "\"" + r + "\"")) + "]}"));
        }
    }
}
