namespace Waffle.Generators.Tools.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;

    /// <summary>
    /// The levels 2 to 5 of tools.sequential: what a customer still owes, over accounts, invoices and credit notes that lead to each other.
    /// </summary>
    internal static class LedgerTrail
    {
        // Accounts, closed ones among them, invoices, credit notes, and 1 when the customer was merged into another one.
        private static readonly int[][] _Sizes = new int[][] { new int[] { 1, 0, 3, 0, 0 }, new int[] { 2, 0, 4, 2, 0 }, new int[] { 3, 1, 6, 3, 1 }, new int[] { 4, 1, 9, 5, 1 } };

        internal static CaseInstance Case(GeneratorContext context, int level, string system)
        {
            int[] size = _Sizes[level - 2];
            Hashing.SeededRandom random = context.Random;
            string person = random.Pick(AgentKit.People);
            string email = person.ToLowerInvariant() + "." + AgentKit.N(AgentKit.Unique(context, 100, 900)) + "@example.com";
            // Ids of one kind differ in their first digits, so that none is part of another one.
            List<string> customers = random.Sample(Enumerable.Range(10, 89).ToList(), 2).Select(n => "C-" + AgentKit.N(n * 100 + random.Next(100))).ToList();
            List<string> accounts = random.Sample(Enumerable.Range(10, 89).ToList(), size[0]).Select(n => "A-" + AgentKit.N(n * 100 + random.Next(100))).ToList();
            List<string> invoices = random.Sample(Enumerable.Range(10, 89).ToList(), size[2]).Select(n => "INV-" + AgentKit.N(n * 100 + random.Next(100))).ToList();
            List<string> notes = random.Sample(Enumerable.Range(10, 89).ToList(), size[3]).Select(n => "CN-" + AgentKit.N(n * 100 + random.Next(100))).ToList();
            ToolEnvironment env = new ToolEnvironment();
            Read(env, "find_customer", "Find a customer by email address.", "email", "db/customers-by-email/{email}.json");
            Read(env, "get_customer", "Read the record of a customer: name, status and account ids.", "customer_id", "db/customers/{customer_id}.json");
            Read(env, "get_account", "Read an account: status and the ids of its invoices.", "account_id", "db/accounts/{account_id}.json");
            Read(env, "get_invoice", "Read an invoice: amount, status and the ids of its credit notes.", "invoice_id", "db/invoices/{invoice_id}.json");
            if (size[3] > 0) Read(env, "get_credit_note", "Read a credit note: amount and status.", "credit_note_id", "db/credit-notes/{credit_note_id}.json");
            List<ToolCallPlan> plan = new List<ToolCallPlan> { AgentKit.Call(0, "find_customer", AgentKit.Args("email", email)), AgentKit.Call(1, "get_customer", AgentKit.Args("customer_id", customers[0])) };
            env.Files["db/customers-by-email/" + email + ".json"] = ToolsKit.Json(new JsonObject { ["email"] = email, ["customer_id"] = customers[0] });
            string real = customers[0];
            if (size[4] > 0)
            {
                real = customers[1];
                env.Files["db/customers/" + customers[0] + ".json"] = ToolsKit.Json(new JsonObject { ["customer_id"] = customers[0], ["name"] = person, ["status"] = "merged", ["merged_into"] = real });
                plan.Add(AgentKit.Call(2, "get_customer", AgentKit.Args("customer_id", real)));
            }
            env.Files["db/customers/" + real + ".json"] = ToolsKit.Json(new JsonObject { ["customer_id"] = real, ["name"] = person, ["status"] = "active", ["account_ids"] = List(accounts) });

            // The first account and the closed one have an unpaid invoice, so that leaving one out changes the sum.
            int closed = size[1] > 0 ? random.Range(1, size[0] - 1) : -1;
            int owed = 0;
            int careless = 0;
            for (int a = 0; a < size[0]; a++)
            {
                List<int> own = Enumerable.Range(0, size[2]).Where(i => i % size[0] == a).ToList();
                env.Files["db/accounts/" + accounts[a] + ".json"] = ToolsKit.Json(new JsonObject { ["account_id"] = accounts[a], ["status"] = a == closed ? "closed" : "open", ["invoice_ids"] = List(own.Select(i => invoices[i])) });
                plan.Add(AgentKit.Call(3, "get_account", AgentKit.Args("account_id", accounts[a])));
                foreach (int i in own)
                {
                    int amount = random.Range(120, 900);
                    bool unpaid = i < size[0] || random.Next(3) > 0;
                    int due = unpaid ? amount : 0;
                    List<string> given = new List<string>();
                    for (int n = 0; n < size[3]; n++)
                    {
                        if (n * size[2] / size[3] != i) continue;
                        int less = random.Range(10, 90);
                        // The first note is approved and the second one is not; both kinds are there.
                        bool approved = n == 0 || (n > 1 && random.Next(2) == 0);
                        given.Add(notes[n]);
                        if (approved && unpaid) due -= less;
                        env.Files["db/credit-notes/" + notes[n] + ".json"] = ToolsKit.Json(new JsonObject { ["credit_note_id"] = notes[n], ["amount"] = less, ["status"] = approved ? "approved" : "rejected" });
                        if (a != closed && unpaid) plan.Add(AgentKit.Call(5, "get_credit_note", AgentKit.Args("credit_note_id", notes[n])));
                    }
                    JsonObject invoice = new JsonObject { ["invoice_id"] = invoices[i], ["amount"] = amount, ["status"] = unpaid ? "unpaid" : "paid" };
                    if (size[3] > 0) invoice["credit_note_ids"] = List(given);
                    env.Files["db/invoices/" + invoices[i] + ".json"] = ToolsKit.Json(invoice);
                    careless += amount;
                    if (a == closed) continue;
                    owed += due;
                    plan.Add(AgentKit.Call(4, "get_invoice", AgentKit.Args("invoice_id", invoices[i])));
                }
            }
            string rules = "How much does the customer " + email + " still owe? Add up the amounts of all unpaid invoices" + (size[0] > 1 ? " of all open accounts" : "") + "."
                + (size[1] > 0 ? " Closed accounts do not count." : "") + (size[3] > 0 ? " Subtract every approved credit note of those invoices; rejected ones change nothing." : "")
                + (size[4] > 0 ? " A customer who was merged into another one has that one's accounts." : "") + " Write only the number on the ANSWER line.";
            TurnScript turn = AgentKit.Turn(rules, "The customer still owes " + AgentKit.N(owed) + ".\nANSWER: " + AgentKit.N(owed), plan.OrderBy(p => p.Step).ToList());
            AgentKit.Flaw(turn, ToolsGenerator.Presumer, "The customer owes " + AgentKit.N(careless + 1) + ".\nANSWER: " + AgentKit.N(careless + 1), plan.Take(1).ToList());
            CaseInstance c = context.NewCase(null);
            AgentKit.Session(c, system, new List<TurnScript> { turn }, env);
            AgentKit.Grade(c, "transcript", new CheckSpec { Id = "order", CallOrder = new List<string> { "find_customer", "get_account", "get_invoice" } });
            AgentKit.Grade(c, "checker", LevelKit.Answer("answer", "number", AgentKit.N(owed), null));
            // A second look at a record is no mistake.
            CheckSpec mechanics = AgentKit.Mechanics();
            mechanics.Required = false;
            AgentKit.Grade(c, "transcript", mechanics);
            c.ToolIterations = 60;
            c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
            c.Parameters["calls"] = AgentKit.N(plan.Count);
            return c;
        }

        private static JsonArray List(IEnumerable<string> values)
        {
            return new JsonArray(values.Select(v => (JsonNode)v).ToArray());
        }

        internal static void Read(ToolEnvironment env, string tool, string description, string parameter, string path)
        {
            env.CustomTools.Add(AgentKit.Custom(tool, description, "{\"type\":\"object\",\"properties\":{\"" + parameter + "\":{\"type\":\"string\"}},\"required\":[\"" + parameter + "\"]}"));
            env.Actions.Add(new ToolAction { Tool = tool, Kind = ToolActionEnum.Read, Path = path });
        }
    }
}
