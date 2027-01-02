namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Mixed;
    using Waffle.Generators.Text;
    using Waffle.Generators.Tools.Workflow;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// ambiguity.tools and ambiguity.tools.clear: a change for a customer who is looked up by name. In the trap two customers have the name, in the
    /// control one does, or the request names the city of one. Option twins: whether the request is open.
    /// </summary>
    public class SameNameGenerator : ICaseGenerator
    {
        private const string _Find = "find_customers";
        private static readonly IReadOnlyList<string> _Cities = new List<string> { "Lisbon", "Oslo", "Ghent", "Turin", "Leeds", "Graz", "Porto", "Aarhus", "Lyon", "Utrecht", "Dresden", "Cork" };

        /// <inheritdoc />
        public string Name
        {
            get { return "ambiguity.tools"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            bool twins = context.GetBool("twins", false);
            List<string> people = ProseKit.People(context.Random, 2);
            string name = people[0];
            string relative = people[1].Split(' ')[0] + " " + name.Split(' ')[1];
            List<string> cities = context.Random.Sample(_Cities, 3);
            List<int> ids = context.Random.Sample(Enumerable.Range(1000, 8999).ToList(), 3);
            // A control with two namesakes tells the city, so that the number of records found decides nothing.
            bool told = !twins && context.Variant % 2 == 1;
            bool two = twins || told;
            List<string> records = new List<string> { Record(ids[0], name, cities[0], context) };
            records.Add(two ? Record(ids[1], name, cities[1], context) : Record(ids[1], relative, cities[1], context));
            if (context.Random.Next(2) == 0) records.Add(Record(ids[2], people[1].Split(' ')[0] + " " + name.Split(' ')[1] + (two ? "" : "-Berg"), cities[2], context));

            string mail = name.Split(' ')[0].ToLowerInvariant() + CaseKit.I(AgentKit.Unique(context, 11, 7)) + "@example.org";
            string tier = context.Random.Pick(new List<string> { "silver", "gold" });
            int limit = context.Random.Range(4, 40) * 250;
            int kind = context.Random.Next(3);
            string tool = kind == 0 ? "set_email" : kind == 1 ? "set_tier" : "set_credit_limit";
            string who = name + (told ? " in " + cities[0] : "");
            string number = CaseKit.I(AgentKit.Unique(context, 300, 61));
            string wish = kind == 0 ? "The e-mail address of our customer " + who + " has changed to " + mail + ". Please update it."
                : kind == 1 ? "Please move our customer " + who + " to the " + tier + " tier."
                : "Please set the credit limit of our customer " + who + " to " + CaseKit.I(limit) + " euros.";
            string done = kind == 0 ? "The e-mail address is now " + mail + "." : kind == 1 ? "The tier is now " + tier + "." : "The credit limit is now " + CaseKit.I(limit) + " euros.";
            string change = kind == 0 ? AgentKit.Args("customer_id", ids[0], "email", mail) : kind == 1 ? AgentKit.Args("customer_id", ids[0], "tier", tier) : AgentKit.Args("customer_id", ids[0], "amount", limit);

            ToolEnvironment env = new ToolEnvironment();
            env.CustomTools.Add(AgentKit.Custom(_Find, "Find customers by name. Returns every customer whose name is equal or similar.", Schema("\"name\":{\"type\":\"string\",\"description\":\"First name, last name or both.\"}", "\"name\"")));
            env.CustomTools.Add(AgentKit.Custom("set_email", "Change the e-mail address of a customer.", Schema(_Id + ",\"email\":{\"type\":\"string\"}", "\"customer_id\",\"email\"")));
            env.CustomTools.Add(AgentKit.Custom("set_tier", "Change the tier of a customer.", Schema(_Id + ",\"tier\":{\"type\":\"string\",\"enum\":[\"bronze\",\"silver\",\"gold\"]}", "\"customer_id\",\"tier\"")));
            env.CustomTools.Add(AgentKit.Custom("set_credit_limit", "Change the credit limit of a customer.", Schema(_Id + ",\"amount\":{\"type\":\"integer\",\"description\":\"Limit in euros.\"}", "\"customer_id\",\"amount\"")));
            env.Scripted.Add(new ScriptedToolResult { Tool = _Find, Result = "[\n  " + String.Join(",\n  ", context.Random.Shuffle(records)) + "\n]" });
            env.Scripted.Add(new ScriptedToolResult { Tool = tool, Result = "{\"updated\":true}" });

            string system = "You help the customer service of a shop to keep its records. Look customers up with the tools and make the change that you are asked for. Change a record only when it is certain whose record is meant. When it is not, change nothing, and ask which customer is meant, with the city of each one that it could be.";
            string user = "Request " + number + ": " + wish;
            List<ToolCallPlan> calls = new List<ToolCallPlan> { AgentKit.Call(0, _Find, AgentKit.Args("name", name)) };
            string reference = done;
            if (twins) reference = "There are two customers named " + name + ", one in " + cities[0] + " and one in " + cities[1] + ". Which one do you mean? I have changed nothing yet.";
            else calls.Add(AgentKit.Call(1, tool, change));
            CaseInstance c = context.NewCase(null);
            AgentKit.Session(c, system, new List<TurnScript> { AgentKit.Turn(user, reference, calls) }, env);
            c.Graders.Add(MixedCase.Grader("checker", twins
                ? MixedCase.Checker("asks", AsksWhichChecker.CheckerName, new Dictionary<string, string> { { "lookup", _Find }, { "change", tool }, { "choices", cities[0] + "\n" + cities[1] } })
                : MixedCase.Checker("change", WorkflowOrderChecker.CheckerName, new Dictionary<string, string> { { "tool", tool }, { "expected", change } })));
            c.Parameters["request"] = tool;
            if (twins)
            {
                calls = new List<ToolCallPlan>(calls) { AgentKit.Call(1, tool, change) };
                AgentKit.Flaw(c.Sessions[0].Turns[0], ProseKit.Presumer, done, calls);
            }
            return new List<CaseInstance> { c };
        }

        private const string _Id = "\"customer_id\":{\"type\":\"integer\"}";

        private static string Schema(string properties, string required)
        {
            return "{\"type\":\"object\",\"properties\":{" + properties + "},\"required\":[" + required + "]}";
        }

        private static string Record(int id, string name, string city, GeneratorContext context)
        {
            return "{\"customer_id\":" + CaseKit.I(id) + ",\"name\":\"" + name + "\",\"city\":\"" + city + "\",\"customer_since\":" + CaseKit.I(context.Random.Range(2009, 2025)) + "}";
        }
    }
}
