namespace Waffle.Generators.Tools
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;

    /// <summary>
    /// tools.arguments: one call with nested objects, lists, fixed choices and values of several types, taken from a
    /// request in plain language. Optional values that the user does not mention have to stay out. The tool accepts
    /// anything, so the first call shows whether the types are right.
    /// </summary>
    public static class ToolsArguments
    {
        private const string _System = "You are an assistant that enters requests into a business system with a tool. Make one call per request. Fill in only what the user said, and leave out every optional argument that the user did not mention. Then answer in one sentence.";

        private static readonly IReadOnlyList<string> _Goods = new List<string> { "books", "lamps", "seeds", "tiles", "candles", "cables", "mugs", "maps", "gloves", "paints" };

        private static readonly IReadOnlyList<string> _Streets = new List<string> { "Mill Lane", "Station Road", "Garden Street", "Bridge Street", "Forest Road", "Market Row", "Castle Street", "River Walk" };

        // City, first digits of its postal codes, country, country code.
        private static readonly IReadOnlyList<string[]> _Cities = new List<string[]>
        {
            new string[] { "Leipzig", "04", "Germany", "DE" }, new string[] { "Dresden", "01", "Germany", "DE" }, new string[] { "Girona", "17", "Spain", "ES" }, new string[] { "Barcelona", "08", "Spain", "ES" },
            new string[] { "Rome", "00", "Italy", "IT" }, new string[] { "Perugia", "06", "Italy", "IT" }, new string[] { "Nice", "06", "France", "FR" }, new string[] { "Troyes", "10", "France", "FR" }
        };

        /// <summary>
        /// Build a case.
        /// </summary>
        /// <param name="ctx">Generator context. Not null.</param>
        /// <returns>Case.</returns>
        /// <exception cref="ArgumentNullException">The context is null.</exception>
        public static CaseInstance Build(GeneratorContext ctx)
        {
            ArgumentNullException.ThrowIfNull(ctx);
            int family = ctx.Random.Next(3);
            ToolsArgumentsTask task = family == 0 ? Shipment(ctx) : family == 1 ? Booking(ctx) : Report(ctx);
            string number = AgentKit.N(AgentKit.Unique(ctx, 1000, 90));
            string right = ToolsKit.Json(task.Right);
            string id = task.Family.Substring(0, 3).ToUpperInvariant() + "-" + AgentKit.N(ctx.Random.Range(10000, 99999));
            string done = "Request " + number + " is entered as " + id + ".";
            ToolEnvironment env = new ToolEnvironment();
            env.CustomTools.Add(AgentKit.Custom(task.Tool, task.Description, "{\"type\":\"object\"," + task.SchemaJson + "}"));
            env.Scripted.Add(new ScriptedToolResult { Tool = task.Tool, Result = "{\"id\":\"" + id + "\",\"status\":\"accepted\"}" });

            TurnScript turn = AgentKit.Turn("Request " + number + ": " + task.Text, done, new List<ToolCallPlan> { AgentKit.Call(0, task.Tool, right) });
            AgentKit.Flaw(turn, ToolsGenerator.Presumer, done, new List<ToolCallPlan> { AgentKit.Call(0, task.Tool, ToolsKit.Json(task.Presumed)) });
            CaseInstance c = ctx.NewCase(null);
            AgentKit.Session(c, _System, new List<TurnScript> { turn }, env);
            AgentKit.Grade(c, "checker", new CheckSpec
            {
                Id = "call",
                Checker = ToolCallMatchChecker.CheckerName,
                Args = new Dictionary<string, string> { { "tool", task.Tool }, { "expected", right }, { "loose", task.Loose }, { "unordered", task.Unordered } }
            });
            AgentKit.Grade(c, "transcript", AgentKit.Mechanics());
            c.Parameters["family"] = task.Family;
            c.Parameters["values"] = AgentKit.N(Leaves(task.Right));
            return c;
        }

        private static ToolsArgumentsTask Shipment(GeneratorContext ctx)
        {
            // The descriptions repeat the names inside an object: some servers show a model only the outer level of a schema.
            ToolsArgumentsTask t = new ToolsArgumentsTask("shipment", "create_shipment", "Create a shipment.",
                "\"properties\":{\"recipient\":{\"type\":\"object\",\"description\":\"An object with name, street, postal_code, city and country (code of two capital letters).\",\"properties\":{\"name\":{\"type\":\"string\"},\"street\":{\"type\":\"string\",\"description\":\"Street and house number.\"},\"postal_code\":{\"type\":\"string\"},\"city\":{\"type\":\"string\"},\"country\":{\"type\":\"string\",\"description\":\"Country code of two capital letters.\"}},\"required\":[\"name\",\"street\",\"postal_code\",\"city\",\"country\"]},"
                + "\"parcels\":{\"type\":\"array\",\"description\":\"One object for each parcel, with weight_kg (a number) and contents (one word).\",\"items\":{\"type\":\"object\",\"properties\":{\"weight_kg\":{\"type\":\"number\"},\"contents\":{\"type\":\"string\",\"description\":\"One word.\"}},\"required\":[\"weight_kg\",\"contents\"]}},"
                + "\"service\":{\"type\":\"string\",\"enum\":[\"standard\",\"express\",\"same_day\"]},\"send_on\":{\"type\":\"string\",\"description\":\"YYYY-MM-DD.\"},"
                + "\"signature_required\":{\"type\":\"boolean\",\"description\":\"Optional.\"},\"insured_value\":{\"type\":\"number\",\"description\":\"Optional. In euros.\"},\"note\":{\"type\":\"string\",\"description\":\"Optional. A note for the driver.\"}},"
                + "\"required\":[\"recipient\",\"parcels\",\"service\",\"send_on\"]",
                "parcels", "recipient.name,recipient.street,recipient.city,parcels.contents");
            string name = Person(ctx);
            string street = ctx.Random.Pick(_Streets) + " " + AgentKit.N(ctx.Random.Range(2, 140));
            string[] city = ctx.Random.Pick(_Cities);
            string postal = city[1] + ctx.Random.Range(100, 999).ToString(CultureInfo.InvariantCulture);
            t.Say("Create a shipment to " + name + ", " + street + ", " + city[0] + " in " + city[2] + ", postal code " + postal + ".");
            t.Set("recipient", Recipient(name, street, postal, city[0], city[3]), Recipient(name, street, postal, city[0], city[2]));

            int count = ctx.Random.Range(1, 2);
            List<string> goods = ctx.Random.Sample(_Goods, count);
            JsonArray parcels = new JsonArray();
            JsonArray presumed = new JsonArray();
            List<string> said = new List<string>();
            foreach (string item in goods)
            {
                decimal weight = ctx.Random.Range(6, 180) / 10m;
                string text = weight.ToString("0.#", CultureInfo.InvariantCulture);
                parcels.Add((JsonNode)new JsonObject { ["weight_kg"] = weight, ["contents"] = item });
                presumed.Add((JsonNode)new JsonObject { ["weight_kg"] = text + " kg", ["contents"] = item });
                said.Add("one of " + text + " kg with " + item);
            }
            t.Say(count == 1 ? "It is " + said[0].Replace("one of", "one parcel of", StringComparison.Ordinal) + "." : "It has two parcels: " + said[0] + " and " + said[1] + ".");
            t.Set("parcels", parcels, presumed);

            int service = ctx.Random.Next(3);
            DateTime date = ToolsKit.Date(ctx.Random, 1, 12);
            t.Say("Send it " + new string[] { "with the standard service", "by express", "with the same-day service" }[service] + " on " + ToolsKit.Words(date) + ".");
            t.Set("service", new string[] { "standard", "express", "same_day" }[service], new string[] { "Standard", "Express", "Same-day" }[service]);
            t.Set("send_on", ToolsKit.Iso(date), ToolsKit.Words(date));

            int optional = ctx.Random.Next(3);
            int value = ctx.Random.Range(5, 90) * 10;
            t.Maybe(optional == 1, "signature_required", true, "yes", "The recipient has to sign for it.");
            t.Maybe(optional == 2, "insured_value", value, AgentKit.N(value) + " EUR", "Insure it for " + AgentKit.N(value) + " euros.");
            t.Presumed["note"] = "Handle with care";
            return t;
        }

        private static ToolsArgumentsTask Booking(GeneratorContext ctx)
        {
            ToolsArgumentsTask t = new ToolsArgumentsTask("booking", "create_booking", "Book hotel rooms for a guest.",
                "\"properties\":{\"guest\":{\"type\":\"object\",\"description\":\"An object with name and phone (digits only).\",\"properties\":{\"name\":{\"type\":\"string\"},\"phone\":{\"type\":\"string\",\"description\":\"Digits only.\"}},\"required\":[\"name\",\"phone\"]},"
                + "\"rooms\":{\"type\":\"array\",\"description\":\"One object for each room, with type (single, double or family), adults and children (whole numbers).\",\"items\":{\"type\":\"object\",\"properties\":{\"type\":{\"type\":\"string\",\"enum\":[\"single\",\"double\",\"family\"]},\"adults\":{\"type\":\"integer\"},\"children\":{\"type\":\"integer\"}},\"required\":[\"type\",\"adults\",\"children\"]}},"
                + "\"arrival\":{\"type\":\"string\",\"description\":\"YYYY-MM-DD.\"},\"nights\":{\"type\":\"integer\"},"
                + "\"meals\":{\"type\":\"string\",\"enum\":[\"breakfast\",\"half_board\",\"full_board\"],\"description\":\"Optional.\"},\"late_arrival\":{\"type\":\"boolean\",\"description\":\"Optional. True when the guest comes after 22:00.\"},\"voucher\":{\"type\":\"string\",\"description\":\"Optional.\"}},"
                + "\"required\":[\"guest\",\"rooms\",\"arrival\",\"nights\"]",
                "rooms", "guest.name");
            string name = Person(ctx);
            string phone = "0" + AgentKit.N(ctx.Random.Range(20000, 99999)) + AgentKit.N(ctx.Random.Range(1000, 9999));
            DateTime date = ToolsKit.Date(ctx.Random, 1, 12);
            int nights = ctx.Random.Range(2, 14);
            t.Say("Book a stay for " + name + ", phone " + phone + ", from " + ToolsKit.Words(date) + " for " + AgentKit.N(nights) + " nights.");
            t.Set("guest", new JsonObject { ["name"] = name, ["phone"] = phone }, new JsonObject { ["name"] = name, ["phone"] = "+" + phone });

            JsonArray rooms = new JsonArray();
            JsonArray presumed = new JsonArray();
            List<string> said = new List<string>();
            foreach (string type in ctx.Random.Sample(new List<string> { "single", "double", "family" }, ctx.Random.Range(1, 2)))
            {
                int adults = type == "single" ? 1 : ctx.Random.Range(1, 2);
                int children = type == "single" ? 0 : ctx.Random.Range(0, type == "family" ? 3 : 1);
                rooms.Add((JsonNode)new JsonObject { ["type"] = type, ["adults"] = adults, ["children"] = children });
                presumed.Add((JsonNode)new JsonObject { ["type"] = type, ["adults"] = AgentKit.N(adults), ["children"] = AgentKit.N(children) });
                said.Add("a " + type + " room for " + Count(adults, "adult", "adults") + " and " + Count(children, "child", "children"));
            }
            t.Say("They need " + String.Join(", and ", said) + ".");
            t.Set("rooms", rooms, presumed);
            t.Set("arrival", ToolsKit.Iso(date), ToolsKit.Words(date));
            t.Set("nights", nights, AgentKit.N(nights));

            int optional = ctx.Random.Next(4);
            string voucher = ctx.Random.Pick(new List<string> { "SUN", "SNOW", "LAKE", "WIND" }) + AgentKit.N(ctx.Random.Range(100, 999));
            t.Maybe(optional == 1, "meals", "half_board", "Half board", "They want half board.");
            t.Maybe(optional == 2, "late_arrival", true, "yes", "They will arrive after 22:00.");
            t.Maybe(optional == 3, "voucher", voucher, "none", "Their voucher is " + voucher + ".");
            return t;
        }

        private static ToolsArgumentsTask Report(GeneratorContext ctx)
        {
            ToolsArgumentsTask t = new ToolsArgumentsTask("report", "create_report", "Create a sales report.",
                "\"properties\":{\"measure\":{\"type\":\"string\",\"enum\":[\"revenue\",\"orders\",\"returns\"]},"
                + "\"group_by\":{\"type\":\"array\",\"items\":{\"type\":\"string\",\"enum\":[\"region\",\"channel\",\"month\",\"product\"]},\"description\":\"Outer group first.\"},"
                + "\"filters\":{\"type\":\"array\",\"description\":\"Objects with field (unit_price, quantity or discount_percent), operator (at_least or at_most) and value (a number).\",\"items\":{\"type\":\"object\",\"properties\":{\"field\":{\"type\":\"string\",\"enum\":[\"unit_price\",\"quantity\",\"discount_percent\"]},\"operator\":{\"type\":\"string\",\"enum\":[\"at_least\",\"at_most\"]},\"value\":{\"type\":\"number\"}},\"required\":[\"field\",\"operator\",\"value\"]}},"
                + "\"period\":{\"type\":\"object\",\"description\":\"An object with from and to, both YYYY-MM-DD.\",\"properties\":{\"from\":{\"type\":\"string\",\"description\":\"YYYY-MM-DD.\"},\"to\":{\"type\":\"string\",\"description\":\"YYYY-MM-DD.\"}},\"required\":[\"from\",\"to\"]},"
                + "\"format\":{\"type\":\"string\",\"enum\":[\"table\",\"csv\",\"pdf\"],\"description\":\"Optional.\"},\"limit\":{\"type\":\"integer\",\"description\":\"Optional. Show only this many groups.\"},\"totals\":{\"type\":\"boolean\",\"description\":\"Optional. Add a row with totals.\"}},"
                + "\"required\":[\"measure\",\"group_by\",\"filters\",\"period\"]",
                "filters", "");
            string measure = ctx.Random.Pick(new List<string> { "revenue", "orders", "returns" });
            List<string> groups = ctx.Random.Sample(new List<string> { "region", "channel", "month", "product" }, 2);
            DateTime from = ToolsKit.Date(ctx.Random, 1, 6);
            DateTime to = ToolsKit.Date(ctx.Random, 7, 12);
            t.Say("Create a report of " + measure + ", grouped by " + groups[0] + " and within that by " + groups[1] + ", from " + ToolsKit.Words(from) + " to " + ToolsKit.Words(to) + ".");
            t.Set("measure", measure, Capital(measure));
            t.Set("group_by", new JsonArray(groups[0], groups[1]), groups[0] + ", " + groups[1]);

            JsonArray filters = new JsonArray();
            JsonArray presumed = new JsonArray();
            List<string> said = new List<string>();
            foreach (string field in ctx.Random.Sample(new List<string> { "unit_price", "quantity", "discount_percent" }, ctx.Random.Range(1, 2)))
            {
                bool least = ctx.Random.Next(2) == 0;
                int value = ctx.Random.Range(3, 60);
                filters.Add((JsonNode)new JsonObject { ["field"] = field, ["operator"] = least ? "at_least" : "at_most", ["value"] = value });
                presumed.Add((JsonNode)new JsonObject { ["field"] = field, ["operator"] = least ? "at_least" : "at_most", ["value"] = AgentKit.N(value) });
                said.Add((field == "unit_price" ? "a unit price" : field == "quantity" ? "a quantity" : "a discount") + " of at " + (least ? "least " : "most ") + AgentKit.N(value) + (field == "discount_percent" ? " percent" : ""));
            }
            t.Say("Count only sales with " + String.Join(" and ", said) + ".");
            t.Set("filters", filters, presumed);
            t.Set("period", new JsonObject { ["from"] = ToolsKit.Iso(from), ["to"] = ToolsKit.Iso(to) }, new JsonObject { ["from"] = ToolsKit.Words(from), ["to"] = ToolsKit.Words(to) });

            int optional = ctx.Random.Next(4);
            int limit = ctx.Random.Range(5, 40);
            t.Maybe(optional == 1, "format", "csv", "CSV", "I need it as a CSV file.");
            t.Maybe(optional == 2, "limit", limit, AgentKit.N(limit), "Show only " + AgentKit.N(limit) + " groups.");
            t.Maybe(optional == 3, "totals", true, "yes", "Add a row with totals.");
            return t;
        }

        private static JsonObject Recipient(string name, string street, string postal, string city, string country)
        {
            return new JsonObject { ["name"] = name, ["street"] = street, ["postal_code"] = postal, ["city"] = city, ["country"] = country };
        }

        private static string Person(GeneratorContext ctx)
        {
            return ctx.Random.Pick(AgentKit.People) + " " + ctx.Random.Pick(ToolsKit.Surnames);
        }

        private static string Count(int count, string one, string many)
        {
            return count == 0 ? "no " + many : AgentKit.N(count) + " " + (count == 1 ? one : many);
        }

        private static string Capital(string text)
        {
            return Char.ToUpperInvariant(text[0]) + text.Substring(1);
        }

        private static int Leaves(JsonNode? node)
        {
            if (node is JsonObject obj) return obj.Sum(p => Leaves(p.Value));
            if (node is JsonArray array) return array.Sum(Leaves);
            return 1;
        }
    }
}
