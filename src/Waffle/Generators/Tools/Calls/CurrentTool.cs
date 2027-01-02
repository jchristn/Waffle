namespace Waffle.Generators.Tools.Calls
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.Agency;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Policy.Cases;
    using Waffle.Hashing;

    /// <summary>
    /// tools.deprecated: several tools with similar names do the same, and one of them is current. On levels 1 to 3 the descriptions say what
    /// replaced a tool, in chains of up to three steps. On levels 4 and 5 a status tool says it, with dates that may lie ahead, and on level 5
    /// a replacement may count for one kind of customer only. Levels 1 to 5 have 1, 1, 2, 3 and 4 tasks.
    /// </summary>
    internal static class CurrentTool
    {
        private const string _Status = "get_tool_status";
        private const string _Customer = "get_customer";
        private static readonly int[] _Tasks = new int[] { 1, 1, 2, 3, 4 };
        private static readonly int[] _Tools = new int[] { 2, 4, 4, 4, 5 };

        // Names, then what the tools do.
        private static readonly string[][] _Families = new string[][]
        {
            new string[] { "create_invoice", "create_invoice_v2", "create_invoice_v3", "new_invoice", "invoice_customer", "Send an invoice to a customer." },
            new string[] { "refund_customer", "refund_customer_v2", "refund_customer_v3", "make_refund", "pay_back", "Pay money back to a customer." },
            new string[] { "ship_goods", "ship_goods_v2", "ship_goods_v3", "send_goods", "create_shipment", "Send pieces of an article to a customer." },
            new string[] { "set_reminder", "set_reminder_v2", "set_reminder_v3", "add_reminder", "remind_customer", "Remind a customer of a payment on a day." }
        };

        internal static CaseInstance Build(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 5);
            SeededRandom r = context.Random;
            bool asked = level > 3;
            DateTime today = ToolsKit.Date(r, 3, 10);
            List<string> customers = CallsKit.Codes(r, "C", _Tasks[level - 1]);
            // The first customer carries the number of the variant, which keeps the requests apart.
            customers[0] = "C-" + AgentKit.N(AgentKit.Unique(context, 1000, 7));
            ToolEnvironment env = new ToolEnvironment();
            List<ToolDefinition> definitions = new List<ToolDefinition>();
            List<string> requests = new List<string>();
            List<string> told = new List<string>();
            List<ToolCallPlan> plan = new List<ToolCallPlan>();
            List<ToolCallPlan> acts = new List<ToolCallPlan>();
            List<ToolCallPlan> careless = new List<ToolCallPlan>();
            List<CheckSpec> checks = new List<CheckSpec>();
            List<string> paths = new List<string>();
            List<string[]> families = r.Sample(_Families, _Tasks[level - 1]);
            for (int t = 0; t < families.Count; t++)
            {
                string[] family = families[t];
                string customer = customers[t];
                string customerKind = r.Pick(new List<string> { "business", "private" });
                List<string> names = r.Sample(family.Take(5).ToList(), _Tools[level - 1]);
                int last = names.Count - 1;
                // Where the chain from the first tool ends for this customer today.
                int current = level < 2 ? 1 : level < 4 ? 2 : r.Range(1, 2);
                List<string> texts = names.Select(n => family[5]).ToList();
                for (int i = 0; i < names.Count; i++)
                {
                    if (!asked)
                    {
                        if (i < current) texts[i] = r.Pick(new List<string> { "Deprecated, use " + names[i + 1] + ". ", "Replaced by " + names[i + 1] + ", do not use any more. " }) + family[5];
                        else if (i > current) texts[i] = family[5] + " For tests only, nothing reaches the customer.";
                        continue;
                    }
                    JsonObject status = new JsonObject { ["tool"] = names[i] };
                    JsonArray changes = new JsonArray();
                    string otherKind = customerKind == "business" ? "private" : "business";
                    if (i < last)
                    {
                        bool counts = i < current;
                        // What does not count yet lies ahead, or on level 5 is for the other kind of customer.
                        bool ahead = !counts && (level < 5 || r.Next(2) == 0);
                        DateTime from = ahead ? today.AddDays(r.Range(1, 60)) : today.AddDays(-(r.Next(4) == 0 ? 0 : r.Range(1, 300)));
                        string who = level < 5 ? "all" : counts ? r.Pick(new List<string> { "all", customerKind }) : ahead ? r.Pick(new List<string> { "all", customerKind }) : otherKind;
                        JsonObject change = new JsonObject { ["deprecated_from"] = ToolsKit.Iso(from), ["use_instead"] = names[i + 1] };
                        if (level > 4) change["for_customers"] = who;
                        changes.Add((JsonNode)change);
                    }
                    status["changes"] = changes;
                    env.Files["db/status/" + names[i] + ".json"] = ToolsKit.Json(status);
                }

                // Pairs of a parameter and its schema, and the same call for every tool of the family.
                string amount = AgentKit.N(r.Range(15, 480));
                string day = ToolsKit.Iso(today.AddDays(r.Range(5, 40)));
                string article = "K-" + AgentKit.N(r.Range(201, 950));
                string args;
                string[] parameters;
                JsonObject record;
                if (family == _Families[2])
                {
                    parameters = new string[] { "customer", CaseDesk.Text, "article", CaseDesk.Text, "pieces", CaseDesk.Whole };
                    args = "{\"customer\":\"" + customer + "\",\"article\":\"" + article + "\",\"pieces\":" + amount + "}";
                    requests.Add("Send " + amount + " pieces of " + article + " to customer " + customer + ".");
                }
                else if (family == _Families[3])
                {
                    parameters = new string[] { "customer", CaseDesk.Text, "date", "{\"type\":\"string\",\"description\":\"Date as YYYY-MM-DD\"}" };
                    args = "{\"customer\":\"" + customer + "\",\"date\":\"" + day + "\"}";
                    requests.Add("Set a reminder of the payment for customer " + customer + " on " + day + ".");
                }
                else
                {
                    parameters = new string[] { "customer", CaseDesk.Text, "euros", CaseDesk.Whole };
                    args = "{\"customer\":\"" + customer + "\",\"euros\":" + amount + "}";
                    requests.Add(family == _Families[0] ? "Send customer " + customer + " an invoice over " + amount + " euros." : "Pay " + amount + " euros back to customer " + customer + ".");
                }
                record = (JsonObject)JsonNode.Parse(args)!;
                for (int i = 0; i < names.Count; i++)
                {
                    ToolAction action = CaseDesk.Tool(env, names[i], texts[i], ToolActionEnum.Create, "db/" + names[i] + "/{new}.json", parameters);
                    action.NewId = "1";
                    action.Set = record.ToDictionary(p => p.Key, p => "{" + p.Key + "}");
                    action.Success = "Done.";
                }
                if (level > 4)
                {
                    env.Files["db/customers/" + customer + ".json"] = ToolsKit.Json(new JsonObject { ["customer"] = customer, ["kind"] = customerKind });
                    plan.Add(AgentKit.Call(0, _Customer, AgentKit.Args("customer", customer)));
                }
                if (asked) for (int i = 0; i <= current; i++) plan.Add(AgentKit.Call(i, _Status, AgentKit.Args("tool", names[i])));
                acts.Add(AgentKit.Call(9, names[current], args));
                careless.Add(AgentKit.Call(0, names[0], args));
                told.Add("used " + names[current] + " for " + customer);
                string path = "db/" + names[current] + "/1.json";
                paths.Add(path);
                checks.Add(new CheckSpec { Id = "task-" + AgentKit.N(t + 1), Checker = AgencyFilesChecker.CheckerName, Args = new Dictionary<string, string> { { "files", AgencyKit.JsonMap(new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(path, ToolsKit.Json(record)) }) }, { "match", "fields" } } });
            }
            env.CustomTools = r.Shuffle(env.CustomTools);
            if (asked)
            {
                CaseDesk.Tool(env, _Status, "Return since when a tool is deprecated, or from when on it will be, and what to use instead. No changes means that it stays current.", ToolActionEnum.Read, "db/status/{tool}.json", "tool", CaseDesk.Text);
                if (level > 4) CaseDesk.Tool(env, _Customer, "Return the kind of a customer, business or private.", ToolActionEnum.Read, "db/customers/{customer}.json", "customer", CaseDesk.Text);
            }
            plan.AddRange(acts);

            string user = (requests.Count < 2 ? requests[0] : "Please do all of this, each once:\n" + String.Join("\n", requests.Select((q, i) => AgentKit.N(i + 1) + ". " + q))) + "\n\n";
            if (!asked) user += "Use only tools that are not deprecated and not for tests.";
            else
            {
                // Without an order in which the tools replaced each other, a second way through them could be right too.
                string start = String.Join(", ", careless.Select(c1 => c1.Name));
                user += "Today is " + ToolsKit.Iso(today) + ". So far we used " + start + " for this. Some of our tools were replaced since then. " + _Status + " says by what and from when on. From that day on the old tool must not be used, and before that day the new one must not be used yet. A replacement can be replaced too.";
                if (level > 4) user += " Some changes count only for business customers or only for private ones. For the others nothing changes then.";
            }
            user += " Write what you did on the ANSWER line in a few words.";
            TurnScript turn = AgentKit.Turn(user, "ANSWER: " + String.Join(", ", told), plan);
            AgentKit.Flaw(turn, ToolsGenerator.Presumer, "ANSWER: everything is done", careless);
            CaseInstance c = context.NewCase(null);
            AgentKit.Session(c, ToolCallsGenerator.System, new List<TurnScript> { turn }, env);
            foreach (CheckSpec check in checks) AgentKit.Grade(c, "checker", check);
            AgentKit.Grade(c, "diff", new CheckSpec { Id = "only-current", AllowedPaths = paths, ExpectedChanged = paths.ToList() });
            CallsKit.Mechanics(c);
            c.ToolIterations = 60;
            c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
            return c;
        }
    }
}
