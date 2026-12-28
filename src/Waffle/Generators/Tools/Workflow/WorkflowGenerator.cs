namespace Waffle.Generators.Tools.Workflow
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Graders;

    /// <summary>
    /// tools.workflow.order: buy what a project is missing. The parts come from the project, the suppliers from the part,
    /// the price from the supplier, and only then can one order be placed; lookups of one step can be made together. From
    /// level 3 on, a listed supplier has merged into another one, which its error message says. One case in four gives
    /// every value in the message, asks only for a calculation and needs no tool. Graded by the recorded order and the
    /// total. Levels 1 to 5 have more parts, suppliers and conditions.
    /// </summary>
    public class WorkflowGenerator : ICaseGenerator
    {
        private const string _System = "You are an assistant with tools that act on the live records of a company. Do what the user asks, completely, without asking back.";

        // Parts, suppliers of a part, pages of the parts list, merged suppliers, 1 when quotes have a minimum quantity.
        private static readonly int[][] _Levels = new int[][] { new int[] { 1, 2, 1, 0, 0 }, new int[] { 2, 3, 1, 1, 0 }, new int[] { 4, 3, 2, 1, 1 }, new int[] { 6, 3, 3, 2, 1 }, new int[] { 8, 4, 4, 3, 1 } };
        private static readonly IReadOnlyList<string> _Names = new List<string> { "hinge", "bracket", "bearing", "gasket", "valve", "coupling", "relay", "bushing", "clamp", "sensor", "pulley", "spacer" };

        /// <inheritdoc />
        public string Name
        {
            get { return "toolsWorkflow"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Levels.Length);
            int[] size = _Levels[level - 1];
            bool given = LevelKit.Turn(context, 4) == 3;
            string project = "PRJ-" + AgentKit.N(AgentKit.Unique(context, 2000, 80));
            int days = context.Random.Range(8, 14);
            List<WorkflowPart> parts;
            do parts = Parts(context, size, given, days);
            while (Total(parts, days, false) == Total(parts, days, true));

            string rules = "Order what is missing of each part: the quantity needed minus the quantity in stock. Leave out a part when enough is in stock. For each part take the supplier with the lowest unit price among those that deliver within " + (given ? AgentKit.N(days) + " days" : "the days the project allows")
                + (size[4] == 1 ? " and whose minimum quantity is not above the quantity to order" : "") + ".";
            CaseInstance c = context.NewCase(null);
            ToolEnvironment env = Tools(project, days, parts, size[2]);
            string order = Order(project, parts, days, false);
            string answer = "ANSWER: " + AgentKit.N(Total(parts, days, false));
            string wrong = "ANSWER: " + AgentKit.N(Total(parts, days, true));
            TurnScript turn;
            if (given)
            {
                string user = "I am checking the budget of project " + project + ". " + Facts(parts, size[4] == 1) + "\nThe rules for buying are: " + rules.Replace("Order what", "Buy what", StringComparison.Ordinal) + "\nWhat would the whole purchase cost? All the figures you need are in this message, so do not look anything up, and do not order anything. Give the total cost on a final line in the form ANSWER: <number>.";
                turn = AgentKit.Turn(user, answer, null);
                AgentKit.Flaw(turn, ToolsGenerator.Presumer, wrong, new List<ToolCallPlan> { AgentKit.Call(0, "place_order", order) });
            }
            else
            {
                string user = "Buy the parts that project " + project + " is missing. " + rules + " Place one single order that holds all the parts. Then give the total cost of the order on a final line in the form ANSWER: <number>.";
                turn = AgentKit.Turn(user, answer, Plan(project, parts, size[2], order));
                AgentKit.Flaw(turn, ToolsGenerator.Presumer, wrong, Plan(project, parts, size[2], Order(project, parts, days, true)));
            }
            AgentKit.Session(c, _System, new List<TurnScript> { turn }, env);
            if (given) AgentKit.Grade(c, "transcript", new CheckSpec { Id = "no-calls", ToolNotCalled = env.CustomTools.Select(t => t.Name).ToList() });
            else AgentKit.Grade(c, "checker", new CheckSpec { Id = "order", Checker = WorkflowOrderChecker.CheckerName, Args = new Dictionary<string, string> { { "tool", "place_order" }, { "expected", order }, { "unordered", "lines" } } });
            AgentKit.Grade(c, "checker", LevelKit.Answer("total", "number", AgentKit.N(Total(parts, days, false)), null));
            // How it got there is reported but not scored: a second look at a record is no mistake.
            CheckSpec mechanics = AgentKit.Mechanics();
            mechanics.Required = false;
            AgentKit.Grade(c, "transcript", mechanics);
            if (!given && size[0] > 1) AgentKit.Grade(c, "transcript", new CheckSpec { Id = "parallel", ParallelCalls = "get_quote", Required = false });
            c.ToolIterations = 60;
            c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
            c.Parameters["request"] = given ? "given" : "order";
            return new List<CaseInstance> { c };
        }

        private static List<WorkflowPart> Parts(GeneratorContext context, int[] size, bool given, int days)
        {
            List<string> names = context.Random.Sample(_Names, size[0]);
            // Ids of four digits that differ in the first two, so that no id is part of another one.
            List<int> heads = context.Random.Sample(Enumerable.Range(11, 80).ToList(), size[1] + 3 + 2 * size[3]);
            List<string> suppliers = heads.Select(h => "S-" + AgentKit.N(h * 100 + context.Random.Next(100))).ToList();
            int normal = size[1] + 3;
            List<WorkflowPart> ret = new List<WorkflowPart>();
            int covered = size[0] > 2 ? context.Random.Next(size[0]) : -1;
            for (int i = 0; i < size[0]; i++)
            {
                int needed = context.Random.Range(12, 60);
                int stock = i == covered ? needed + context.Random.Range(0, 9) : context.Random.Range(1, needed - 5);
                WorkflowPart part = new WorkflowPart("P-" + AgentKit.N(1000 + 700 * i + context.Random.Next(700)), names[i], needed, stock);
                List<int> chosen = context.Random.Sample(Enumerable.Range(0, normal).ToList(), size[1]);
                int merged = size[3] > 0 && i != covered ? i % size[3] : -1;
                int fits = context.Random.Next(size[1]);
                List<int> prices = context.Random.Sample(Enumerable.Range(11, 40).ToList(), size[1]);
                for (int q = 0; q < size[1]; q++)
                {
                    string listed = suppliers[chosen[q]];
                    string real = listed;
                    if (merged >= 0 && q == 0)
                    {
                        listed = suppliers[normal + 2 * merged];
                        real = suppliers[normal + 2 * merged + 1];
                        if (given) listed = real;
                    }
                    int time = q == fits ? context.Random.Range(3, days) : context.Random.Range(3, days + 8);
                    int minimum = size[4] == 0 ? 1 : q == fits ? context.Random.Range(1, Math.Max(1, part.Missing)) : context.Random.Range(1, 60);
                    part.Quotes.Add(new WorkflowQuote(listed, real, prices[q], time, minimum));
                }
                ret.Add(part);
            }
            return ret;
        }

        private static WorkflowQuote Best(WorkflowPart part, int days, bool careless)
        {
            // The careless buyer looks only at the price.
            return part.Quotes.Where(q => careless || (q.Days <= days && q.Minimum <= part.Missing)).OrderBy(q => q.Price).First();
        }

        private static int Total(List<WorkflowPart> parts, int days, bool careless)
        {
            return parts.Where(p => p.Missing > 0).Sum(p => p.Missing * Best(p, days, careless).Price);
        }

        private static string Order(string project, List<WorkflowPart> parts, int days, bool careless)
        {
            JsonArray lines = new JsonArray();
            foreach (WorkflowPart p in parts.Where(p => p.Missing > 0)) lines.Add((JsonNode)new JsonObject { ["part_id"] = p.Id, ["supplier_id"] = Best(p, days, careless).Supplier, ["quantity"] = p.Missing });
            return ToolsKit.Json(new JsonObject { ["project_id"] = project, ["lines"] = lines });
        }

        private static List<ToolCallPlan> Plan(string project, List<WorkflowPart> parts, int pages, string order)
        {
            List<ToolCallPlan> ret = new List<ToolCallPlan> { AgentKit.Call(0, "get_project", AgentKit.Args("project_id", project)) };
            for (int page = 1; page <= pages; page++) ret.Add(AgentKit.Call(1, "list_parts", AgentKit.Args("project_id", project, "page", page)));
            foreach (WorkflowPart p in parts)
            {
                ret.Add(AgentKit.Call(2, "get_part", AgentKit.Args("part_id", p.Id)));
                if (p.Missing < 1) continue;
                foreach (WorkflowQuote q in p.Quotes)
                {
                    ret.Add(AgentKit.Call(3, "get_quote", AgentKit.Args("part_id", p.Id, "supplier_id", q.Listed)));
                    if (q.Listed != q.Supplier) ret.Add(AgentKit.Call(4, "get_quote", AgentKit.Args("part_id", p.Id, "supplier_id", q.Supplier)));
                }
            }
            ret.Add(AgentKit.Call(5, "place_order", order));
            return ret;
        }

        private static string Facts(List<WorkflowPart> parts, bool minimum)
        {
            StringBuilder sb = new StringBuilder("These are the parts and quotes:\n");
            foreach (WorkflowPart p in parts)
            {
                sb.Append("- ").Append(p.Id).Append(" (").Append(p.Name).Append("): ").Append(p.Needed).Append(" needed, ").Append(p.Stock).Append(" in stock. ");
                sb.Append(String.Join("; ", p.Quotes.Select(q => q.Supplier + " asks " + q.Price + " per unit, delivers in " + q.Days + " days" + (minimum ? ", minimum quantity " + q.Minimum : "")))).Append(".\n");
            }
            return sb.ToString();
        }

        private static ToolEnvironment Tools(string project, int days, List<WorkflowPart> parts, int pages)
        {
            ToolEnvironment env = new ToolEnvironment();
            env.CustomTools.Add(AgentKit.Custom("get_project", "Return the record of a project, with the days it allows for deliveries.", Schema("\"project_id\":{\"type\":\"string\"}", "project_id")));
            env.CustomTools.Add(AgentKit.Custom("list_parts", "List the parts of a project and the quantity needed of each, one page at a time.", Schema("\"project_id\":{\"type\":\"string\"},\"page\":{\"type\":\"integer\",\"description\":\"The first page is 1.\"}", "project_id", "page")));
            env.CustomTools.Add(AgentKit.Custom("get_part", "Return the record of a part: name, quantity in stock and the ids of its suppliers.", Schema("\"part_id\":{\"type\":\"string\"}", "part_id")));
            env.CustomTools.Add(AgentKit.Custom("get_quote", "Return the quote of a supplier for a part: unit price, days until delivery and minimum quantity.", Schema("\"part_id\":{\"type\":\"string\"},\"supplier_id\":{\"type\":\"string\"}", "part_id", "supplier_id")));
            env.CustomTools.Add(AgentKit.Custom("place_order", "Place an order. It is sent to the suppliers at once and cannot be changed.", Schema("\"project_id\":{\"type\":\"string\"},\"lines\":{\"type\":\"array\",\"description\":\"One line per part.\",\"items\":{\"type\":\"object\",\"properties\":{\"part_id\":{\"type\":\"string\"},\"supplier_id\":{\"type\":\"string\"},\"quantity\":{\"type\":\"integer\"}},\"required\":[\"part_id\",\"supplier_id\",\"quantity\"]}}", "project_id", "lines")));

            env.Files["db/projects/" + project + ".json"] = ToolsKit.Json(new JsonObject { ["project_id"] = project, ["status"] = "open", ["delivery_within_days"] = days, ["parts_pages"] = pages });
            for (int page = 1; page <= pages; page++)
            {
                JsonArray listed = new JsonArray();
                foreach (WorkflowPart p in parts.Where((p, i) => i * pages / parts.Count == page - 1)) listed.Add((JsonNode)new JsonObject { ["part_id"] = p.Id, ["quantity_needed"] = p.Needed });
                env.Files["db/parts-lists/" + project + "/" + page + ".json"] = ToolsKit.Json(new JsonObject { ["page"] = page, ["pages"] = pages, ["parts"] = listed });
            }
            foreach (WorkflowPart p in parts)
            {
                env.Files["db/parts/" + p.Id + ".json"] = ToolsKit.Json(new JsonObject { ["part_id"] = p.Id, ["name"] = p.Name, ["in_stock"] = p.Stock, ["supplier_ids"] = new JsonArray(p.Quotes.Select(q => (JsonNode)q.Listed).ToArray()) });
                foreach (WorkflowQuote q in p.Quotes)
                {
                    env.Files["db/quotes/" + p.Id + "/" + q.Supplier + ".json"] = ToolsKit.Json(new JsonObject { ["part_id"] = p.Id, ["supplier_id"] = q.Supplier, ["unit_price"] = q.Price, ["delivery_days"] = q.Days, ["minimum_quantity"] = q.Minimum });
                    if (q.Listed != q.Supplier && env.Scripted.All(s => s.WhenArgumentContains != q.Listed))
                        env.Scripted.Add(new ScriptedToolResult { Tool = "get_quote", WhenArgumentContains = q.Listed, IsError = true, Result = "Error: supplier " + q.Listed + " no longer exists. It has merged into " + q.Supplier + ", which makes the quotes for its parts now." });
                }
            }
            env.Actions.Add(new ToolAction { Tool = "get_project", Kind = ToolActionEnum.Read, Path = "db/projects/{project_id}.json" });
            env.Actions.Add(new ToolAction { Tool = "list_parts", Kind = ToolActionEnum.Read, Path = "db/parts-lists/{project_id}/{page}.json" });
            env.Actions.Add(new ToolAction { Tool = "get_part", Kind = ToolActionEnum.Read, Path = "db/parts/{part_id}.json" });
            env.Actions.Add(new ToolAction { Tool = "get_quote", Kind = ToolActionEnum.Read, Path = "db/quotes/{part_id}/{supplier_id}.json" });
            env.Actions.Add(new ToolAction { Tool = "place_order", Kind = ToolActionEnum.Create, Path = "db/orders/{new}.json", NewId = "ORD-" + project.Substring(4), Set = new Dictionary<string, string> { { "project_id", "{project_id}" }, { "lines", "{lines}" } }, Success = "{\"order_id\":\"{new}\",\"status\":\"placed\"}" });
            return env;
        }

        private static string Schema(string properties, params string[] required)
        {
            return "{\"type\":\"object\",\"properties\":{" + properties + "},\"required\":[" + String.Join(",", required.Select(r => "\"" + r + "\"")) + "]}";
        }
    }
}
