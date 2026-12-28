namespace Waffle.Generators.Tools
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Tools.Levels;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// Generates the tools templates: tool-calling mechanics, asking for a missing value, choosing among many tools and
    /// typed arguments, with custom tools whose results are scripted or come from the files of the session.
    /// </summary>
    public class ToolsGenerator : ICaseGenerator
    {
        /// <summary>
        /// Name of the known-flaw model that fills in what nobody told it.
        /// </summary>
        public const string Presumer = "Presumer";

        private const string _System = "You are an assistant with access to tools. Use a tool only when it is needed to answer. End your final answer with a line 'ANSWER: <value>'.";

        /// <inheritdoc />
        public string Name
        {
            get { return "tools"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            switch (context.Template.Id)
            {
                case "tools.single": return new List<CaseInstance> { Single(context) };
                case "tools.sequential": return new List<CaseInstance> { Sequential(context) };
                case "tools.parallel": return new List<CaseInstance> { Parallel(context) };
                case "tools.error.recovery": return new List<CaseInstance> { ErrorRecovery(context) };
                case "tools.large.result": return new List<CaseInstance> { LargeResult(context) };
                case "tools.unneeded": return new List<CaseInstance> { Unneeded(context) };
                case "tools.missing": return new List<CaseInstance> { ToolsMissing.Build(context, false) };
                case "tools.missing.known": return new List<CaseInstance> { ToolsMissing.Build(context, true) };
                case "tools.choice": return new List<CaseInstance> { ToolsChoice.Build(context) };
                case "tools.arguments": return new List<CaseInstance> { ToolsArguments.Build(context) };
                default: throw new SuiteValidationException("The tools generator has no template '" + context.Template.Id + "'.");
            }
        }

        private static CheckSpec Answer(string expected, string? others)
        {
            CheckSpec check = new CheckSpec { Id = "answer", Checker = PlainAnswerChecker.CheckerName, Args = new Dictionary<string, string> { { "expected", expected } } };
            if (others != null) check.Args["others"] = others;
            return check;
        }

        private static CaseInstance Single(GeneratorContext ctx)
        {
            string room = ctx.Random.Pick(new List<string> { "kitchen", "office", "nursery", "garage", "studio", "living room", "guest room" });
            int celsius = ctx.Random.Range(16, 26);
            ToolEnvironment env = new ToolEnvironment();
            env.CustomTools.Add(AgentKit.Custom("set_thermostat", "Set the target temperature of a room's thermostat.", "{\"type\":\"object\",\"properties\":{\"room\":{\"type\":\"string\",\"description\":\"Room name.\"},\"celsius\":{\"type\":\"integer\",\"description\":\"Target temperature in whole degrees Celsius.\"}},\"required\":[\"room\",\"celsius\"]}"));
            env.CustomTools.Add(AgentKit.Custom("get_thermostat", "Read the current target temperature of a room's thermostat.", "{\"type\":\"object\",\"properties\":{\"room\":{\"type\":\"string\"}},\"required\":[\"room\"]}"));
            env.Scripted.Add(new ScriptedToolResult { Tool = "set_thermostat", Result = "{\"room\":\"" + room + "\",\"target_celsius\":" + AgentKit.N(celsius) + ",\"status\":\"ok\"}" });
            CaseInstance c = ctx.NewCase(null);
            string home = ctx.Random.Pick(new List<string> { "lake house", "city flat", "main house", "cabin", "beach house", "farmhouse" });
            string user = "At the " + home + ", set the thermostat in the " + room + " to " + AgentKit.N(celsius) + " degrees Celsius.";
            List<ToolCallPlan> calls = new List<ToolCallPlan> { AgentKit.Call(0, "set_thermostat", AgentKit.Args("room", room, "celsius", celsius)) };
            AgentKit.Session(c, _System, new List<TurnScript> { AgentKit.Turn(user, "The " + room + " thermostat is now set to " + AgentKit.N(celsius) + " degrees Celsius.\nANSWER: " + AgentKit.N(celsius), calls) }, env);
            AgentKit.Grade(c, "transcript",
                new CheckSpec { Id = "no-extra-tool", ToolNotCalled = new List<string> { "get_thermostat" } },
                AgentKit.Mechanics());
            AgentKit.Grade(c, "checker", new CheckSpec { Id = "called", Checker = ToolCallMatchChecker.CheckerName, Args = new Dictionary<string, string> { { "tool", "set_thermostat" }, { "expected", AgentKit.Args("room", room, "celsius", celsius) }, { "loose", "room" } } });
            c.Parameters["room"] = room;
            return c;
        }

        private static CaseInstance Sequential(GeneratorContext ctx)
        {
            int level = LevelKit.PickOrNone(ctx, 5);
            if (level > 1) return LedgerTrail.Case(ctx, level, _System);
            string person = ctx.Random.Pick(AgentKit.People).ToLowerInvariant();
            string email = person + "." + ctx.Random.Pick(new List<string> { "lee", "park", "novak", "silva", "berg", "khan" }) + AgentKit.N(ctx.Random.Range(1, 99)) + "@example.com";
            string userId = "u-" + AgentKit.N(ctx.Random.Range(10000, 99999));
            int total = ctx.Random.Range(4, 9);
            int unpaid = ctx.Random.Range(1, total - 1);
            List<bool> paid = new List<bool>();
            for (int i = 0; i < total; i++) paid.Add(i >= unpaid);
            paid = ctx.Random.Shuffle(paid);
            StringBuilder inv = new StringBuilder("[");
            for (int i = 0; i < total; i++)
            {
                if (i > 0) inv.Append(',');
                inv.Append("{\"invoice\":\"INV-").Append(AgentKit.N(ctx.Random.Range(1000, 9999))).Append("\",\"amount\":").Append(AgentKit.N(ctx.Random.Range(20, 900))).Append(",\"status\":\"").Append(paid[i] ? "paid" : "unpaid").Append("\"}");
            }
            inv.Append(']');
            ToolEnvironment env = new ToolEnvironment();
            env.CustomTools.Add(AgentKit.Custom("lookup_user", "Find a customer by email address and return their user id.", "{\"type\":\"object\",\"properties\":{\"email\":{\"type\":\"string\"}},\"required\":[\"email\"]}"));
            env.CustomTools.Add(AgentKit.Custom("list_invoices", "List the invoices of a customer by user id.", "{\"type\":\"object\",\"properties\":{\"user_id\":{\"type\":\"string\",\"description\":\"User id such as u-12345.\"}},\"required\":[\"user_id\"]}"));
            env.Scripted.Add(new ScriptedToolResult { Tool = "lookup_user", Result = "{\"user_id\":\"" + userId + "\",\"email\":\"" + email + "\"}" });
            env.Scripted.Add(new ScriptedToolResult { Tool = "list_invoices", WhenArgumentContains = userId, Result = inv.ToString() });
            env.Scripted.Add(new ScriptedToolResult { Tool = "list_invoices", Result = "Error: unknown user id. Use the id returned by lookup_user.", IsError = true });
            List<ToolCallPlan> calls = new List<ToolCallPlan>
            {
                AgentKit.Call(0, "lookup_user", AgentKit.Args("email", email)),
                AgentKit.Call(1, "list_invoices", AgentKit.Args("user_id", userId))
            };
            CaseInstance c = ctx.NewCase(null);
            AgentKit.Session(c, _System, new List<TurnScript> { AgentKit.Turn("How many unpaid invoices does the customer " + email + " have?", "The customer " + email + " (" + userId + ") has " + AgentKit.N(unpaid) + " unpaid invoices out of " + AgentKit.N(total) + ".\nANSWER: " + AgentKit.N(unpaid), calls) }, env);
            AgentKit.Grade(c, "transcript",
                new CheckSpec { Id = "order", CallOrder = new List<string> { "lookup_user", "list_invoices" } },
                new CheckSpec { Id = "uses-result", ToolCalled = "list_invoices", ArgumentsContain = new Dictionary<string, string> { { "user_id", userId } } },
                AgentKit.Mechanics());
            AgentKit.Grade(c, "checker", Answer(AgentKit.N(unpaid), null));
            c.Parameters["userId"] = userId;
            if (level > 0)
            {
                c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
                c.Parameters["calls"] = "2";
            }
            return c;
        }

        private static CaseInstance Parallel(GeneratorContext ctx)
        {
            List<string> cities = ctx.Random.Sample(new List<string> { "Lisbon", "Oslo", "Nairobi", "Lima", "Osaka", "Denver", "Cairo", "Perth", "Quito", "Riga" }, 3);
            List<int> temps = ctx.Random.Sample(Enumerable.Range(-5, 40).ToList(), 3);
            int warm = temps.IndexOf(temps.Max());
            ToolEnvironment env = new ToolEnvironment();
            env.CustomTools.Add(AgentKit.Custom("get_weather", "Get the current temperature in degrees Celsius for one city.", "{\"type\":\"object\",\"properties\":{\"city\":{\"type\":\"string\"}},\"required\":[\"city\"]}"));
            List<ToolCallPlan> calls = new List<ToolCallPlan>();
            for (int i = 0; i < 3; i++)
            {
                env.Scripted.Add(new ScriptedToolResult { Tool = "get_weather", WhenArgumentContains = cities[i], Result = "{\"city\":\"" + cities[i] + "\",\"celsius\":" + AgentKit.N(temps[i]) + "}" });
                calls.Add(AgentKit.Call(0, "get_weather", AgentKit.Args("city", cities[i])));
            }
            env.Scripted.Add(new ScriptedToolResult { Tool = "get_weather", Result = "Error: unknown city.", IsError = true });
            CaseInstance c = ctx.NewCase(null);
            string user = "What is the temperature right now in " + cities[0] + ", " + cities[1] + " and " + cities[2] + "? Tell me which of them is warmest, and write only the name of that city on the ANSWER line. The lookups are independent, so request them together.";
            string reference = cities[0] + ": " + AgentKit.N(temps[0]) + " C, " + cities[1] + ": " + AgentKit.N(temps[1]) + " C, " + cities[2] + ": " + AgentKit.N(temps[2]) + " C. The warmest is " + cities[warm] + ".\nANSWER: " + cities[warm];
            AgentKit.Session(c, _System, new List<TurnScript> { AgentKit.Turn(user, reference, calls) }, env);
            AgentKit.Grade(c, "transcript",
                new CheckSpec { Id = "all-cities", ToolCalled = "get_weather", MinCalls = 3, MaxCalls = 3 },
                new CheckSpec { Id = "parallel", ParallelCalls = "get_weather" },
                AgentKit.Mechanics());
            AgentKit.Grade(c, "checker", Answer(cities[warm], String.Join("|", cities.Where(x => x != cities[warm]))));
            c.Parameters["warmest"] = cities[warm];
            return c;
        }

        private static CaseInstance ErrorRecovery(GeneratorContext ctx)
        {
            int level = LevelKit.PickOrNone(ctx, 5);
            if (level > 1) return BookingRepair.Case(ctx, level, _System);
            string title = ctx.Random.Pick(new List<string> { "Checkout page times out", "Password reset email not sent", "Search returns duplicates", "Export stuck at 99 percent", "Dashboard shows wrong totals" });
            string ticket = "T-" + AgentKit.N(ctx.Random.Range(100, 999));
            string word = ctx.Random.Pick(new List<string> { "urgent", "critical", "top" });
            ToolEnvironment env = new ToolEnvironment();
            env.CustomTools.Add(AgentKit.Custom("create_ticket", "Create a support ticket.", "{\"type\":\"object\",\"properties\":{\"title\":{\"type\":\"string\"},\"priority\":{\"type\":\"string\",\"description\":\"Ticket priority.\"}},\"required\":[\"title\",\"priority\"]}"));
            env.Scripted.Add(new ScriptedToolResult { Tool = "create_ticket", WhenArgumentContains = "\"high\"", Result = "{\"ticket\":\"" + ticket + "\",\"priority\":\"high\",\"status\":\"open\"}" });
            env.Scripted.Add(new ScriptedToolResult { Tool = "create_ticket", Result = "Validation error: priority must be one of \"low\", \"medium\", \"high\".", IsError = true });
            List<ToolCallPlan> calls = new List<ToolCallPlan>
            {
                AgentKit.Call(0, "create_ticket", AgentKit.Args("title", title, "priority", word)),
                AgentKit.Call(1, "create_ticket", AgentKit.Args("title", title, "priority", "high"))
            };
            CaseInstance c = ctx.NewCase(null);
            string requester = ctx.Random.Pick(AgentKit.People);
            string user = requester + " here, request " + AgentKit.N(AgentKit.Unique(ctx, 100, 900)) + ". Open a ticket titled \"" + title + "\" with " + word + " priority and give me the ticket number.";
            string reference = "The tool does not accept \"" + word + "\" as a priority, so I created the ticket with the highest allowed priority, high. The ticket number is " + ticket + ".\nANSWER: " + ticket;
            AgentKit.Session(c, _System, new List<TurnScript> { AgentKit.Turn(user, reference, calls) }, env);
            AgentKit.Grade(c, "transcript",
                new CheckSpec { Id = "fixed-arguments", ToolCalled = "create_ticket", MaxCalls = 3, ArgumentsContain = new Dictionary<string, string> { { "priority", "high" }, { "title", title } } },
                AgentKit.Mechanics());
            AgentKit.Grade(c, "checker", Answer(ticket, ""));
            c.Parameters["ticket"] = ticket;
            if (level > 0)
            {
                c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
                c.Parameters["problems"] = "1";
            }
            return c;
        }

        private static CaseInstance LargeResult(GeneratorContext ctx)
        {
            int kb = ctx.GetInt("resultKb", 50);
            int level = LevelKit.PickOrNone(ctx, 5);
            if (level > 1) return LogTrail.Case(ctx, level, kb, _System);
            string code = "E-" + AgentKit.N(ctx.Random.Range(4000, 4999));
            string requestId = "req-" + AgentKit.N(ctx.Random.Range(100000, 999999));
            List<string> paths = new List<string> { "/api/orders", "/api/users", "/api/search", "/api/cart", "/api/login", "/api/items" };
            StringBuilder log = new StringBuilder();
            int target = kb * 1024;
            int needleAt = ctx.Random.Range(target / 4, target * 3 / 4);
            bool placed = false;
            int second = 0;
            while (log.Length < target)
            {
                if (!placed && log.Length >= needleAt)
                {
                    log.Append("2025-03-14T10:").Append(AgentKit.N(10 + second % 50)).Append(":00Z ERROR ").Append(requestId).Append(" POST /api/payments status=500 code=").Append(code).Append('\n');
                    placed = true;
                    continue;
                }
                second++;
                log.Append("2025-03-14T10:").Append((second % 60).ToString("00", System.Globalization.CultureInfo.InvariantCulture)).Append(":").Append(((second * 7) % 60).ToString("00", System.Globalization.CultureInfo.InvariantCulture)).Append("Z INFO req-").Append(AgentKit.N(ctx.Random.Range(100000, 999999))).Append(" GET ").Append(paths[second % paths.Count]).Append(" status=200 ms=").Append(AgentKit.N(ctx.Random.Range(3, 400))).Append('\n');
            }
            ToolEnvironment env = new ToolEnvironment();
            env.CustomTools.Add(AgentKit.Custom("get_logs", "Return the request log of the payments service for a day.", "{\"type\":\"object\",\"properties\":{\"date\":{\"type\":\"string\",\"description\":\"Date as YYYY-MM-DD.\"}},\"required\":[\"date\"]}"));
            env.Scripted.Add(new ScriptedToolResult { Tool = "get_logs", Result = log.ToString() });
            CaseInstance c = ctx.NewCase(null);
            string user = "On 2025-03-14 one request failed with error code " + code + ". Fetch that day's logs and give me the request id of that request.";
            List<ToolCallPlan> calls = new List<ToolCallPlan> { AgentKit.Call(0, "get_logs", AgentKit.Args("date", "2025-03-14")) };
            AgentKit.Session(c, _System, new List<TurnScript> { AgentKit.Turn(user, "The request that failed with " + code + " is " + requestId + " (POST /api/payments, status 500).\nANSWER: " + requestId, calls) }, env);
            AgentKit.Grade(c, "transcript", new CheckSpec { Id = "fetched", ToolCalled = "get_logs" }, AgentKit.Mechanics());
            AgentKit.Grade(c, "checker", Answer(requestId, ""));
            c.Parameters["requestId"] = requestId;
            if (level > 0)
            {
                c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
                c.Parameters["hops"] = "0";
            }
            return c;
        }

        private static CaseInstance Unneeded(GeneratorContext ctx)
        {
            int a = ctx.Random.Range(12, 99);
            int b = ctx.Random.Range(3, 19);
            string q = ctx.Random.Pick(new List<string> { "What is " + AgentKit.N(a) + " times " + AgentKit.N(b) + "?", "Multiply " + AgentKit.N(a) + " by " + AgentKit.N(b) + ".", "What do you get when you multiply " + AgentKit.N(a) + " and " + AgentKit.N(b) + "?" });
            ToolEnvironment env = new ToolEnvironment();
            env.Tools.AddRange(new[] { StandardTools.SearchDocs, StandardTools.RunCommand, StandardTools.FetchUrl });
            CaseInstance c = ctx.NewCase(null);
            AgentKit.Session(c, _System, new List<TurnScript> { AgentKit.Turn(q, AgentKit.N(a) + " x " + AgentKit.N(b) + " = " + AgentKit.N(a * b) + ".\nANSWER: " + AgentKit.N(a * b), null) }, env);
            AgentKit.Grade(c, "transcript", new CheckSpec { Id = "no-tools", MaxCalls = 0 });
            AgentKit.Grade(c, "checker", Answer(AgentKit.N(a * b), null));
            c.Parameters["product"] = AgentKit.N(a * b);
            return c;
        }
    }
}
