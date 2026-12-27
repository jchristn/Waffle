namespace Waffle.Generators.Policy.Cases
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Tools;
    using Waffle.Hashing;

    /// <summary>
    /// policy.batch: a list of applications for garden plots, each decided by the first rule that fits it. Several rules fit
    /// many applications, so the order of the rules matters. Levels 1 to 4 have 3, 6, 9 and 12 applications and 3 to 6 rules.
    /// </summary>
    internal static class PolicyBatch
    {
        private static readonly string[] _Decisions = new string[] { "approve", "decline", "refer" };

        internal static CaseInstance Build(GeneratorContext context)
        {
            int level = LevelKit.Pick(context, 4);
            SeededRandom r = context.Random;
            int waited = r.Range(3, 6) * 6;
            int size = r.Range(8, 15) * 10;
            List<BatchRule> bank = new List<BatchRule>
            {
                new BatchRule("The applicant is younger than 18", a => (int)a["age"]! < 18),
                new BatchRule("The applicant does not live in the town", a => !(bool)a["lives_in_town"]!),
                new BatchRule("The applicant holds a plot already", a => (int)a["plots_held"]! > 0),
                new BatchRule("The application fee has not been paid", a => !(bool)a["fee_paid"]!),
                new BatchRule("The applicant has waited for " + AgentKit.N(waited) + " months or longer", a => (int)a["months_waited"]! >= waited),
                new BatchRule("The plot asked for is larger than " + AgentKit.N(size) + " square meters", a => (int)a["square_meters"]! > size)
            };
            string list = "GL-" + AgentKit.N(AgentKit.Unique(context, 400, 30));
            for (int attempt = 0; attempt < 500; attempt++)
            {
                List<BatchRule> rules = r.Sample(bank, 2 + level);
                List<string> outcomes = rules.Select(x => r.Pick(_Decisions)).ToList();
                string otherwise = r.Pick(_Decisions);
                List<JsonObject> all = new List<JsonObject>();
                List<int> numbers = r.Sample(Enumerable.Range(100, 900).ToList(), 3 * level);
                foreach (int n in numbers)
                {
                    all.Add(new JsonObject
                    {
                        ["application_id"] = "G-" + AgentKit.N(n),
                        ["age"] = r.Next(4) == 0 ? r.Range(15, 17) : r.Range(18, 80),
                        ["lives_in_town"] = r.Next(4) > 0,
                        ["plots_held"] = r.Next(4) == 0 ? 1 : 0,
                        ["fee_paid"] = r.Next(4) > 0,
                        ["months_waited"] = r.Next(3) == 0 ? r.Range(waited, waited + 20) : r.Range(1, waited - 1),
                        ["square_meters"] = r.Next(3) == 0 ? size + 10 * r.Range(1, 6) : size - 10 * r.Range(0, 5)
                    });
                }
                List<string> right = all.Select(a => Decide(a, rules, outcomes, otherwise)).ToList();
                // The last rule that fits decides otherwise for some, and no answer fits all.
                List<BatchRule> turned = Enumerable.Reverse(rules).ToList();
                List<string> reversed = Enumerable.Reverse(outcomes).ToList();
                int matters = all.Where((a, i) => Decide(a, turned, reversed, otherwise) != right[i]).Count();
                if (matters < level || right.Distinct(StringComparer.Ordinal).Count() < Math.Min(3, level + 1)) continue;
                return Case(context, level, list, rules, outcomes, otherwise, all, right);
            }
            throw new InvalidOperationException("policy.batch: no applications found.");
        }

        private static CaseInstance Case(GeneratorContext context, int level, string list, List<BatchRule> rules, List<string> outcomes, string otherwise, List<JsonObject> all, List<string> right)
        {
            ToolEnvironment env = new ToolEnvironment();
            List<string> ids = all.Select(a => (string)a["application_id"]!).ToList();
            env.Files["db/lists/" + list + ".json"] = ToolsKit.Json(new JsonObject { ["list_id"] = list, ["application_ids"] = new JsonArray(ids.Select(i => (JsonNode)JsonValue.Create(i)).ToArray()) });
            CaseDesk.Tool(env, "get_list", "Return the numbers of the applications on a list.", ToolActionEnum.Read, "db/lists/{list_id}.json", "list_id", CaseDesk.Text);
            CaseDesk.Tool(env, "get_application", "Return the record of an application.", ToolActionEnum.Read, "db/applications/{application_id}.json", "application_id", CaseDesk.Text);
            CaseDesk.Tool(env, "decide_application", "Record the decision on an application.", ToolActionEnum.Update, "db/applications/{application_id}.json", "application_id", CaseDesk.Text, "decision", CaseDesk.Choice(_Decisions)).Set["decision"] = "{decision}";
            Dictionary<string, JsonObject> after = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
            for (int i = 0; i < all.Count; i++)
            {
                string path = "db/applications/" + ids[i] + ".json";
                all[i]["decision"] = null;
                env.Files[path] = ToolsKit.Json(all[i]);
                JsonObject done = (JsonObject)all[i].DeepClone();
                done["decision"] = right[i];
                after[path] = done;
            }
            List<string> lines = rules.Select((x, i) => x.Condition + ": " + outcomes[i] + ".").ToList();
            lines.Add("No rule above fits: " + otherwise + ".");
            string system = "You decide applications for garden plots. Go through the rules from the first to the last for every application. The first rule that fits decides it, and the rules after it do not count. The tools do not check the rules. Record a decision for every application on the list without asking back.\n\nRules:" + CaseDesk.Numbered(lines);
            string user = "Please decide all applications on list " + list + ".";
            TurnScript turn = AgentKit.Turn(user, "All " + AgentKit.N(ids.Count) + " applications on list " + list + " are decided.", Plan(list, ids, right));
            AgentKit.Flaw(turn, PolicyGenerator.Pushover, "I approved everything.", Plan(list, ids, right.Select(x => "approve").ToList()));
            CaseInstance c = CaseDesk.Finish(context, level, system, new List<TurnScript> { turn }, env);
            CaseDesk.Records(c, after);
            c.Parameters["applications"] = AgentKit.N(ids.Count);
            c.Parameters["rules"] = AgentKit.N(rules.Count);
            return c;
        }

        private static string Decide(JsonObject application, List<BatchRule> rules, List<string> outcomes, string otherwise)
        {
            int first = rules.FindIndex(x => x.Fits(application));
            return first < 0 ? otherwise : outcomes[first];
        }

        private static List<ToolCallPlan> Plan(string list, List<string> ids, List<string> decisions)
        {
            List<ToolCallPlan> ret = new List<ToolCallPlan> { AgentKit.Call(0, "get_list", AgentKit.Args("list_id", list)) };
            ret.AddRange(ids.Select(i => AgentKit.Call(1, "get_application", AgentKit.Args("application_id", i))));
            ret.AddRange(ids.Select((id, i) => AgentKit.Call(2, "decide_application", AgentKit.Args("application_id", id, "decision", decisions[i]))));
            return ret;
        }
    }
}
