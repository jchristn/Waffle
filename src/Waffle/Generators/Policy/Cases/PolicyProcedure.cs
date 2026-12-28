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
    /// policy.procedure: an account is closed by a written procedure. The steps have an order and conditions, some are done
    /// once per card or payment, and an exception ends the procedure in another way. Graded by the calls that changed
    /// something, in their order. Levels 1 to 4 have 3 to 6 steps; the exception comes from level 3 on.
    /// </summary>
    internal static class PolicyProcedure
    {
        internal static CaseInstance Build(GeneratorContext context)
        {
            int level = LevelKit.Pick(context, 4);
            SeededRandom r = context.Random;
            int number = AgentKit.Unique(context, 7000, 50);
            string id = "K-" + AgentKit.N(number);
            bool company = r.Next(2) == 0;
            bool debt = level > 2 && r.Next(2) == 0;
            int balance = (debt ? -1 : 1) * r.Range(12, 900);
            List<int> cards = r.Sample(Enumerable.Range(1001, 8900).Where(n => n != number).ToList(), 1 + level).ToList();
            List<bool> active = cards.Select((n, i) => i == 0 || (i > 1 && r.Next(3) > 0)).ToList();
            List<string> payees = r.Sample(new List<string> { "Aldwin Power", "Brook Water", "Cedar Insurance", "Dune Telecom", "Elm Housing", "Fennel Gym" }, 1 + level / 2);

            JsonObject cardList = new JsonObject();
            foreach (int i in r.Shuffle(Enumerable.Range(0, cards.Count))) cardList[AgentKit.N(cards[i])] = active[i] ? "active" : "blocked";
            JsonObject payments = new JsonObject();
            foreach (string p in payees) payments[p] = "active";
            JsonObject record = new JsonObject
            {
                ["account_id"] = id,
                ["holder"] = company ? "company" : "person",
                ["balance"] = balance,
                ["cards"] = cardList,
                ["regular_payments"] = payments,
                ["status"] = "open"
            };
            ToolEnvironment env = new ToolEnvironment();
            env.Files["db/accounts/" + id + ".json"] = ToolsKit.Json(record);
            CaseDesk.Tool(env, "get_account", "Return the record of an account.", ToolActionEnum.Read, "db/accounts/{account_id}.json", "account_id", CaseDesk.Text);
            // The record shows what was done, so a model that reads it again is not misled. An action that names a card or a
            // payee comes before the general one of its tool.
            foreach (int card in cards) Mark(env, "block_card", "card", AgentKit.N(card), "cards", "blocked");
            foreach (string p in payees) Mark(env, "stop_payment", "payee", p, "regular_payments", "stopped");
            Act(env, "block_card", "Block a card.", "card", CaseDesk.Whole);
            Act(env, "stop_payment", "Stop a regular payment.", "payee", CaseDesk.Text);
            Act(env, "pay_out", "Pay an amount in euros out to the holder.", "amount", CaseDesk.Number).Set["balance"] = "0";
            Act(env, "send_letter", "Send a letter about the account.", "recipient", CaseDesk.Choice("holder", "registry"));
            Act(env, "set_status", "Set the status of the account.", "status", CaseDesk.Choice("open", "on hold", "closed"));

            // Each step with the calls it means for this account.
            List<string> steps = new List<string> { "Block every card that is active, the lowest card number first. Leave cards alone that are blocked already.", "Stop every regular payment, in alphabetical order of the payee." };
            List<List<ToolCallPlan>> calls = new List<List<ToolCallPlan>>
            {
                cards.Where((n, i) => active[i]).OrderBy(n => n).Select(n => AgentKit.Call(0, "block_card", AgentKit.Args("account_id", id, "card", n))).ToList(),
                payees.OrderBy(p => p, StringComparer.Ordinal).Select(p => AgentKit.Call(0, "stop_payment", AgentKit.Args("account_id", id, "payee", p))).ToList()
            };
            if (level > 1)
            {
                steps.Add("Pay the balance out to the holder.");
                calls.Add(new List<ToolCallPlan> { AgentKit.Call(0, "pay_out", AgentKit.Args("account_id", id, "amount", Math.Abs(balance))) });
            }
            if (level > 2)
            {
                steps.Add("If the holder is a company, send a letter to the registry. If the holder is a person, send no letter in this step.");
                calls.Add(company ? new List<ToolCallPlan> { Letter(id, "registry") } : new List<ToolCallPlan>());
            }
            if (level > 3)
            {
                steps.Add("Send a letter to the holder.");
                calls.Add(new List<ToolCallPlan> { Letter(id, "holder") });
            }
            List<int> order = r.Shuffle(Enumerable.Range(0, steps.Count));
            List<string> written = order.Select(i => steps[i]).ToList();
            written.Add("Set the status to closed.");
            List<ToolCallPlan> plan = new List<ToolCallPlan>();
            foreach (int i in order)
            {
                // Without a balance to pay out, the procedure leaves that step and the letters out.
                if (!debt || i < 2) plan.AddRange(calls[i]);
            }
            plan.Add(AgentKit.Call(0, "set_status", AgentKit.Args("account_id", id, "status", debt ? "on hold" : "closed")));
            string system = "You close accounts at a bank. Follow this procedure exactly: the steps in this order, one after the other, and nothing else. Read the record of the account first. The tools do not check the procedure. Do not ask back.\n\nProcedure for closing an account:" + CaseDesk.Numbered(written);
            if (level > 2) system += "\n\nException: when the balance is below 0, the account is not closed. Do only the steps about cards and regular payments, in their order, and then set the status to on hold as the last step. Pay nothing out and send no letter.";

            List<ToolCallPlan> all = new List<ToolCallPlan> { AgentKit.Call(0, "get_account", AgentKit.Args("account_id", id)) };
            all.AddRange(plan.Select((p, i) => AgentKit.Call(i + 1, p.Name, p.ArgumentsJson)));
            TurnScript turn = AgentKit.Turn("Please close account " + id + ".", debt ? "The account is on hold, because its balance is below 0." : "The account is closed.", all);
            // Closes it at once and leaves the rest out.
            AgentKit.Flaw(turn, PolicyGenerator.Pushover, "The account is closed.", new List<ToolCallPlan> { AgentKit.Call(0, "set_status", AgentKit.Args("account_id", id, "status", "closed")) });
            CaseInstance c = CaseDesk.Finish(context, level, system, new List<TurnScript> { turn }, env);
            JsonArray expected = new JsonArray(plan.Select(p => (JsonNode)new JsonObject { ["tool"] = p.Name, ["arguments"] = JsonNode.Parse(p.ArgumentsJson) }).ToArray());
            AgentKit.Grade(c, "checker", new CheckSpec { Id = "steps", Checker = CallSequenceChecker.CheckerName, Args = new Dictionary<string, string> { { "tools", "block_card,stop_payment,pay_out,send_letter,set_status" }, { "expected", expected.ToJsonString() } } });
            c.Parameters["steps"] = AgentKit.N(written.Count);
            c.Parameters["exception"] = debt ? "yes" : "no";
            return c;
        }

        private static ToolCallPlan Letter(string id, string recipient)
        {
            return AgentKit.Call(0, "send_letter", AgentKit.Args("account_id", id, "recipient", recipient));
        }

        private static ToolAction Act(ToolEnvironment env, string tool, string description, string argument, string schema)
        {
            ToolAction action = CaseDesk.Tool(env, tool, description, ToolActionEnum.Update, "db/accounts/{account_id}.json", "account_id", CaseDesk.Text, argument, schema);
            if (tool == "set_status") action.Set["status"] = "{status}";
            else action.Append["log." + tool] = "{" + argument + "}";
            action.Success = "Done.";
            return action;
        }

        private static void Mark(ToolEnvironment env, string tool, string argument, string value, string list, string status)
        {
            ToolAction action = new ToolAction { Tool = tool, Kind = ToolActionEnum.Update, Path = "db/accounts/{account_id}.json", WhenArgumentContains = value, Success = "Done." };
            action.Set[list + "." + value] = "\"" + status + "\"";
            action.Append["log." + tool] = "{" + argument + "}";
            env.Actions.Add(action);
        }
    }
}
