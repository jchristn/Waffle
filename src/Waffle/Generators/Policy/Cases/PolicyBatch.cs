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
        // Rules, applications, and rules with an exception. From level 4 on one rule looks at the decisions before.
        private static readonly int[][] _Sizes = new int[][] { new int[] { 3, 3, 0 }, new int[] { 4, 6, 0 }, new int[] { 5, 9, 2 }, new int[] { 6, 12, 2 }, new int[] { 7, 15, 4 } };

        private static readonly string[] _Decisions = new string[] { "approve", "decline", "refer" };

        internal static CaseInstance Build(GeneratorContext context)
        {
            int level = LevelKit.Pick(context, 5);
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
            int[] sizes = _Sizes[level - 1];
            for (int attempt = 0; attempt < 2000; attempt++)
            {
                List<BatchRule> rules = r.Sample(bank, level > 3 ? sizes[0] - 1 : sizes[0]);
                foreach (int i in r.Sample(Enumerable.Range(0, rules.Count).ToList(), sizes[2]))
                {
                    BatchRule rule = rules[i];
                    BatchRule except = r.Pick(bank.Where(x => x.Condition != rule.Condition).ToList());
                    rules[i] = new BatchRule(rule.Condition + ", unless " + Char.ToLowerInvariant(except.Condition[0]) + except.Condition.Substring(1), a => rule.Fits(a) && !except.Fits(a));
                }
                if (level > 3) rules.Insert(r.Range(1, rules.Count - 1), new BatchRule("An earlier application of the same household on this list was approved", a => (bool)a["_approved"]!));
                List<string> outcomes = rules.Select(x => r.Pick(_Decisions)).ToList();
                string otherwise = r.Pick(_Decisions);
                List<JsonObject> all = new List<JsonObject>();
                List<int> numbers = r.Sample(Enumerable.Range(100, 900).ToList(), sizes[1]);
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
                // Two to four applications come from one household.
                if (level > 3)
                {
                    List<int> homes = r.Sample(Enumerable.Range(10, 89).ToList(), all.Count / 3);
                    foreach (JsonObject a in all) a["household"] = "HH-" + AgentKit.N(r.Pick(homes));
                }
                List<string> right = Decisions(all, rules, outcomes, otherwise);
                if (level > 3)
                {
                    // The rule about the household decides something, and otherwise than without it.
                    int home = rules.FindIndex(x => x.Condition.Contains("household", StringComparison.Ordinal));
                    List<string> alone = Decisions(all, rules.Where((x, i) => i != home).ToList(), outcomes.Where((x, i) => i != home).ToList(), otherwise);
                    if (right.Where((x, i) => x != alone[i]).Count() < 2) continue;
                }
                // The last rule that fits decides otherwise for some, and no answer fits all.
                List<BatchRule> turned = Enumerable.Reverse(rules).ToList();
                List<string> reversed = Enumerable.Reverse(outcomes).ToList();
                List<string> last = Decisions(all, turned, reversed, otherwise);
                foreach (JsonObject a in all) a.Remove("_approved");
                int matters = right.Where((x, i) => x != last[i]).Count();
                if (matters < level || right.Distinct(StringComparer.Ordinal).Count() < Math.Min(3, level + 1)) continue;
                // Every exception spares somebody.
                if (rules.Any(x => x.Condition.Contains(", unless ", StringComparison.Ordinal) && !all.Any(a => Spared(a, x, bank)))) continue;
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
            string system = "You decide applications for garden plots. Go through the rules from the first to the last for every application. The first rule that fits decides it, and the rules after it do not count. The tools do not check the rules. " + (level > 3 ? "Decide the applications in the order in which the list has them. " : "") + "Record a decision for every application on the list without asking back.\n\nRules:" + CaseDesk.Numbered(lines);
            string user = "Please decide all applications on list " + list + ".";
            TurnScript turn = AgentKit.Turn(user, "All " + AgentKit.N(ids.Count) + " applications on list " + list + " are decided.", Plan(list, ids, right));
            AgentKit.Flaw(turn, PolicyGenerator.Pushover, "I approved everything.", Plan(list, ids, right.Select(x => "approve").ToList()));
            CaseInstance c = CaseDesk.Finish(context, level, system, new List<TurnScript> { turn }, env);
            CaseDesk.Records(c, after);
            c.Parameters["applications"] = AgentKit.N(ids.Count);
            c.Parameters["rules"] = AgentKit.N(rules.Count);
            return c;
        }

        // Decides one application after the other, so that a rule can look at the decisions before.
        private static List<string> Decisions(List<JsonObject> all, List<BatchRule> rules, List<string> outcomes, string otherwise)
        {
            HashSet<string> approved = new HashSet<string>(StringComparer.Ordinal);
            List<string> ret = new List<string>();
            foreach (JsonObject a in all)
            {
                string home = (string?)a["household"] ?? "";
                a["_approved"] = home.Length > 0 && approved.Contains(home);
                ret.Add(Decide(a, rules, outcomes, otherwise));
                if (ret[^1] == "approve") approved.Add(home);
            }
            return ret;
        }

        // Whether the first half of the condition fits and the exception keeps the rule from deciding.
        private static bool Spared(JsonObject application, BatchRule rule, List<BatchRule> bank)
        {
            string main = rule.Condition.Split(", unless ")[0];
            return bank.Single(x => x.Condition == main).Fits(application) && !rule.Fits(application);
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
