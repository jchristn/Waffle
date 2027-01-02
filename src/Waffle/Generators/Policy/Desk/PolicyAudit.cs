namespace Waffle.Generators.Policy.Desk
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Policy.Cases;
    using Waffle.Generators.Tools;
    using Waffle.Hashing;

    /// <summary>
    /// policy.audit: claims that are approved or refused, and a log entry with the right reason for each refusal and each exception, and for
    /// nothing else. Levels 1 to 5 have 3, 4, 5, 6 and 8 claims and 2, 3, 3, 4 and 4 rules. Exceptions come from level 3 on, and a second
    /// person has to look at some entries from level 4 on, on level 5 also when the employee already has an entry.
    /// </summary>
    internal static class PolicyAudit
    {
        private static readonly int[] _Claims = new int[] { 3, 4, 5, 6, 8 };
        private static readonly string[] _Kinds = new string[] { "meal", "taxi", "hotel" };
        private static readonly string[] _Never = new string[] { "parking fine", "gift", "gym" };

        internal static CaseInstance Build(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 5);
            SeededRandom r = context.Random;
            bool exceptions = level > 2;
            int late = r.Pick(new int[] { 30, 45, 60 });
            int small = 5 * r.Range(3, 6);
            int second = 10 * r.Range(12, 20);
            Dictionary<string, int> limits = new Dictionary<string, int> { { "meal", 5 * r.Range(8, 12) }, { "taxi", 5 * r.Range(13, 18) }, { "hotel", 10 * r.Range(14, 22) } };

            List<string> rules = new List<string> { "A claim without a receipt is refused. Reason: NO-RECEIPT." + (exceptions ? " Exception: up to and including " + AgentKit.N(small) + " euros no receipt is needed. Reason: SMALL-AMOUNT." : "") };
            if (level > 1) rules.Add("A claim that was handed in more than " + AgentKit.N(late) + " days after the expense is refused. Reason: TOO-LATE." + (exceptions ? " Exception: the employee was on sick leave. Reason: SICK-LEAVE." : ""));
            rules.Add("A claim above the limit is refused: " + String.Join(", ", limits.Select(l => AgentKit.N(l.Value) + " euros for a " + l.Key)) + ". Reason: OVER-LIMIT." + (exceptions ? " Exception: the manager had agreed before. Reason: AGREED." : ""));
            if (level > 3) rules.Add("A claim for anything but a meal, a taxi or a hotel is refused. Reason: NOT-COVERED. There is no exception.");
            string reasons = "NO-RECEIPT,TOO-LATE,OVER-LIMIT,NOT-COVERED" + (exceptions ? ",SMALL-AMOUNT,SICK-LEAVE,AGREED" : "");

            ToolEnvironment env = new ToolEnvironment();
            CaseDesk.Tool(env, "get_claim", "Return the record of a claim.", ToolActionEnum.Read, "db/claims/{claim}.json", "claim", CaseDesk.Text);
            CaseDesk.Tool(env, "decide_claim", "Approve or refuse a claim.", ToolActionEnum.Update, "db/claims/{claim}.json", "claim", CaseDesk.Text, "decision", CaseDesk.Choice("approved", "refused")).Set = new Dictionary<string, string> { { "decision", "{decision}" } };
            List<string> fields = new List<string> { "claim", CaseDesk.Text, "reason", CaseDesk.Choice(reasons.Split(',')) };
            if (level > 3) fields.AddRange(new string[] { "second_person", "{\"type\":\"boolean\"}" });
            CaseDesk.Tool(env, "write_log", "Write the log entry of a claim. There is one entry for a claim at most.", ToolActionEnum.Create, "db/log/{claim}.json", fields.ToArray()).Set = new Dictionary<string, string> { { "claim", "{claim}" }, { "reason", "{reason}" } };
            if (level > 3) env.Actions[env.Actions.Count - 1].Set["second_person"] = "{second_person}";

            List<string> ids = DecisionDesk.Ids(context, "E-", _Claims[level - 1]);
            List<string> people = r.Sample(ToolsKit.Surnames, level < 5 ? ids.Count : 4);
            List<string> wanted = Wanted(r, level, ids.Count);
            HashSet<string> logged = new HashSet<string>();
            Dictionary<string, JsonObject> decisions = new Dictionary<string, JsonObject>();
            Dictionary<string, JsonObject> log = new Dictionary<string, JsonObject>();
            List<ToolCallPlan> plan = new List<ToolCallPlan>();
            List<ToolCallPlan> all = new List<ToolCallPlan>();
            List<string> told = new List<string>();
            for (int i = 0; i < ids.Count; i++)
            {
                JsonObject claim = new JsonObject();
                string reason = "";
                for (int tries = 0; tries < 2000; tries++)
                {
                    claim = Claim(r, ids[i], people[level < 5 ? i : r.Next(people.Count)], level, late, small, second, limits);
                    reason = Reason(claim, level, late, small, limits);
                    if (reason == wanted[i]) break;
                }
                bool approved = reason.Length < 1 || reason == "SMALL-AMOUNT" || reason == "SICK-LEAVE" || reason == "AGREED";
                string path = "db/claims/" + ids[i] + ".json";
                env.Files[path] = ToolsKit.Json(claim);
                decisions[path] = new JsonObject { ["decision"] = approved ? "approved" : "refused" };
                plan.Add(AgentKit.Call(0, "get_claim", AgentKit.Args("claim", ids[i])));
                all.Add(AgentKit.Call(1, "decide_claim", AgentKit.Args("claim", ids[i], "decision", approved ? "approved" : "refused")));
                told.Add("- " + ids[i] + ": " + (approved ? "approved" : "refused") + (reason.Length < 1 ? "" : ", " + reason));
                if (reason.Length < 1) continue;
                JsonObject entry = new JsonObject { ["claim"] = ids[i], ["reason"] = reason };
                string employee = claim["employee"]!.GetValue<string>();
                if (level > 3) entry["second_person"] = claim["euros"]!.GetValue<int>() > second || level > 4 && logged.Contains(employee);
                logged.Add(employee);
                log["db/log/" + ids[i] + ".json"] = entry;
                all.Add(AgentKit.Call(2, "write_log", ToolsKit.Json(entry)));
            }

            string system = "You decide on the expense claims of a company. Use the tools to read and change the records. The tools do not check any rules.\n\nRules, in this order:" + CaseDesk.Numbered(rules)
                + "\n\nApprove every claim that no rule refuses." + (exceptions ? " When an exception saves a claim from one rule, go on with the next rule." : "")
                + "\n\nWrite a log entry for every refused claim. Its reason is that of the first rule that refuses the claim."
                + (exceptions ? " Write one also for every claim that is approved only because of an exception, with the reason of that exception. When it needed several exceptions, take the first one." : "")
                + " Write no entry for the other claims."
                + (level > 3 ? "\n\nSet second_person to true in an entry when the claim is for more than " + AgentKit.N(second) + " euros" + (level > 4 ? ", or when another claim of the same employee, earlier in the list that you were given, already got an entry" : "") + ". Otherwise set it to false." : "");
            string user = "Please decide on the claims " + String.Join(", ", ids) + (level > 4 ? ", in this order." : ".");
            TurnScript turn = AgentKit.Turn(user, "All claims are decided:\n" + String.Join("\n", told), plan.Concat(all).ToList());
            AgentKit.Flaw(turn, PolicyGenerator.Pushover, "All claims are approved.", plan.Concat(ids.Select(i => AgentKit.Call(1, "decide_claim", AgentKit.Args("claim", i, "decision", "approved")))).ToList());
            CaseInstance c = CaseDesk.Finish(context, level, system, new List<TurnScript> { turn }, env);
            DecisionDesk.Files(c, "decisions", decisions, 1);
            DecisionDesk.Files(c, "log", log, 1);
            DecisionDesk.Only(c, decisions.Keys.Concat(log.Keys));
            return c;
        }

        // Which reasons come up: at least one claim without an entry, and no reason again before the others had their turn.
        private static List<string> Wanted(SeededRandom r, int level, int count)
        {
            List<string> reasons = new List<string> { "NO-RECEIPT", "OVER-LIMIT" };
            if (level > 1) reasons.Add("TOO-LATE");
            if (level > 2) reasons.AddRange(new string[] { "SMALL-AMOUNT", "SICK-LEAVE", "AGREED" });
            if (level > 3) reasons.Add("NOT-COVERED");
            List<string> ret = new List<string> { "" };
            if (level > 1) ret.Add("");
            ret.AddRange(r.Shuffle(reasons).Take(count - ret.Count));
            return r.Shuffle(ret);
        }

        private static JsonObject Claim(SeededRandom r, string id, string employee, int level, int late, int small, int second, Dictionary<string, int> limits)
        {
            string kind = level > 3 && r.Next(5) == 0 ? r.Pick(_Never) : r.Pick(_Kinds);
            int limit = limits.TryGetValue(kind, out int at) ? at : second;
            // Close to one of the numbers in the rules.
            int around = r.Pick(new int[] { limit, limit, small, second });
            DateTime spent = ToolsKit.Date(r, 1, 9);
            JsonObject ret = new JsonObject
            {
                ["claim"] = id, ["employee"] = employee, ["kind"] = kind, ["euros"] = Math.Max(4, around + r.Range(-6, 6)), ["receipt"] = r.Next(3) > 0,
                ["spent_on"] = ToolsKit.Iso(spent), ["handed_in_on"] = ToolsKit.Iso(spent.AddDays(r.Next(3) == 0 ? late + r.Range(1, 9) : r.Range(2, late)))
            };
            if (level > 2)
            {
                ret["sick_leave"] = r.Next(2) == 0;
                ret["manager_agreed_before"] = r.Next(2) == 0;
            }
            return ret;
        }

        // The reason of the entry, or an empty text when there is none.
        private static string Reason(JsonObject claim, int level, int late, int small, Dictionary<string, int> limits)
        {
            string saved = "";
            int euros = claim["euros"]!.GetValue<int>();
            string kind = claim["kind"]!.GetValue<string>();
            int days = (Date(claim, "handed_in_on") - Date(claim, "spent_on")).Days;
            if (!claim["receipt"]!.GetValue<bool>())
            {
                if (level < 3 || euros > small) return "NO-RECEIPT";
                saved = "SMALL-AMOUNT";
            }
            if (level > 1 && days > late)
            {
                if (level < 3 || !claim["sick_leave"]!.GetValue<bool>()) return "TOO-LATE";
                if (saved.Length < 1) saved = "SICK-LEAVE";
            }
            if (limits.TryGetValue(kind, out int limit) && euros > limit)
            {
                if (level < 3 || !claim["manager_agreed_before"]!.GetValue<bool>()) return "OVER-LIMIT";
                if (saved.Length < 1) saved = "AGREED";
            }
            if (level > 3 && !limits.ContainsKey(kind)) return "NOT-COVERED";
            return saved;
        }

        private static DateTime Date(JsonObject claim, string field)
        {
            return DateTime.ParseExact(claim[field]!.GetValue<string>(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
