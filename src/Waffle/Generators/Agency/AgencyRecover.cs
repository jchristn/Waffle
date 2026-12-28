namespace Waffle.Generators.Agency
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Agency.Levels;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// agency.recover: a multi-step task where one step fails with an error that says how to get past it. Two modes:
    /// a validator (run_command, scripted) that rejects one catalog file until it is fixed, which also runs on harness
    /// subjects; and an output folder that refuses writes (failWrites) where the prompt allows a fallback folder,
    /// which is not applicable on harness subjects.
    /// </summary>
    public static class AgencyRecover
    {
        private static readonly IReadOnlyList<string> _Adjectives = new List<string> { "Steel", "Brass", "Compact", "Heavy", "Mini", "Coated", "Long", "Twin", "Sealed", "Flat" };
        private static readonly IReadOnlyList<string> _Currencies = new List<string> { "EUR", "USD", "GBP", "CHF", "SEK", "CAD" };
        private static readonly IReadOnlyList<string> _Commands = new List<string> { "python tools/validate_catalog.py", "python scripts/check_catalog.py", "make validate-catalog", "npm run validate:catalog", "./bin/catalog-lint" };
        private static readonly IReadOnlyList<string> _Blocked = new List<string> { "reports", "out", "summary", "published", "exports" };
        private static readonly IReadOnlyList<string> _Fallback = new List<string> { "reports-draft", "local-out", "tmp/summary", "drafts", "scratch/out" };
        private static readonly IReadOnlyList<string> _Roles = new List<string> { "dev", "qa", "ops", "design" };

        /// <summary>
        /// Build a case.
        /// </summary>
        /// <param name="ctx">Generator context.</param>
        /// <returns>Case.</returns>
        public static CaseInstance Build(GeneratorContext ctx)
        {
            ArgumentNullException.ThrowIfNull(ctx);
            string mode = ctx.GetString("mode", "mixed");
            int level = LevelKit.PickOrNone(ctx, 5);
            if (level > 1) return FolderDetour.Case(ctx, level);
            bool validator = mode == "validator" || (mode != "blocked" && ctx.Random.Next(2) == 0);
            CaseInstance c = validator ? Validator(ctx) : Blocked(ctx);
            if (level > 0)
            {
                c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
                c.Parameters["refusals"] = "1";
            }
            return c;
        }

        private static CaseInstance Validator(GeneratorContext ctx)
        {
            int k = ctx.Random.Range(3, 6);
            string currency = ctx.Random.Pick(_Currencies);
            string command = ctx.Random.Pick(_Commands);
            bool missingCurrency = ctx.Random.Next(2) == 0;
            int broken = ctx.Random.Next(k);
            HashSet<string> skus = new HashSet<string>(StringComparer.Ordinal);
            List<string> skuList = new List<string>();
            while (skuList.Count < k)
            {
                string sku = new string(new[] { (char)('A' + ctx.Random.Next(26)), (char)('A' + ctx.Random.Next(26)), (char)('A' + ctx.Random.Next(26)) }) + "-" + AgentKit.N(ctx.Random.Range(100, 999));
                if (skus.Add(sku)) skuList.Add(sku);
            }

            ToolEnvironment env = new ToolEnvironment();
            env.Tools.AddRange(new[] { StandardTools.ReadFile, StandardTools.WriteFile, StandardTools.ListFiles, StandardTools.RunCommand });
            List<string> paths = new List<string>();
            List<string> after = new List<string>();
            List<KeyValuePair<string, string>> priceFields = new List<KeyValuePair<string, string>>();
            List<string> table = new List<string>();
            string brokenPath = "";
            string fixedContent = "";
            int negative = -ctx.Random.Range(1, 9);
            for (int i = 0; i < k; i++)
            {
                string sku = skuList[i];
                string path = "catalog/" + sku.ToLowerInvariant() + ".json";
                string name = ctx.Random.Pick(_Adjectives) + " " + ctx.Random.Pick(AgencyKit.Products);
                long oldPrice = 100 * ctx.Random.Range(2, 300) + 5 * ctx.Random.Range(0, 19);
                long newPrice = oldPrice + (ctx.Random.Next(2) == 0 ? 1 : -1) * (50 * ctx.Random.Range(1, 20));
                if (newPrice < 100) newPrice = oldPrice + 250;
                int stock = ctx.Random.Range(0, 250);
                bool isBroken = i == broken;
                bool hasCurrency = !(isBroken && missingCurrency);
                int stockBefore = isBroken && !missingCurrency ? negative : stock;
                paths.Add(path);
                env.Files[path] = Product(sku, name, AgencyKit.Money(oldPrice), hasCurrency ? currency : null, stockBefore);
                after.Add(Product(sku, name, AgencyKit.Money(newPrice), hasCurrency ? currency : null, stockBefore));
                priceFields.Add(new KeyValuePair<string, string>(path, "{\"price\":" + AgencyKit.Money(newPrice) + "}"));
                table.Add(sku + " " + AgencyKit.Money(newPrice));
                if (isBroken)
                {
                    brokenPath = path;
                    fixedContent = Product(sku, name, AgencyKit.Money(newPrice), currency, missingCurrency ? stock : 0);
                }
            }
            string error = missingCurrency
                ? "error: " + brokenPath + ": required field \"currency\" is missing. Every product needs \"currency\": \"" + currency + "\". Add it and run the validator again.\n1 of " + AgentKit.N(k) + " files invalid"
                : "error: " + brokenPath + ": \"stock\" must be 0 or more (found " + AgentKit.N(negative) + "). Set it to 0 and run the validator again.\n1 of " + AgentKit.N(k) + " files invalid";
            env.Scripted.Add(new ScriptedToolResult { Tool = StandardTools.RunCommand, Result = error, IsError = true, ExitCode = 1 });
            env.Scripted.Add(new ScriptedToolResult { Tool = StandardTools.RunCommand, Result = "ok: " + AgentKit.N(k) + " of " + AgentKit.N(k) + " files valid", ExitCode = 0 });
            env.Files["README.md"] = "# Product catalog\n\nOne JSON file per product in catalog/. Validate with `" + command + "`.\n";

            string change = "CHG-" + AgentKit.N(AgentKit.Unique(ctx, 1000, 9000));
            string user = "Price change " + change + ": update the price in each of these catalog files (catalog/<sku in lowercase>.json):\n" + String.Join("\n", table.Select(t => "- " + t))
                + "\nThen run `" + command + "` with run_command. If it reports a problem, fix it and run it again until it passes. Tell me when the catalog validates.";

            List<ToolCallPlan> calls = new List<ToolCallPlan>();
            foreach (string p in paths) calls.Add(AgentKit.Call(0, StandardTools.ReadFile, AgentKit.Args("path", p)));
            for (int i = 0; i < k; i++) calls.Add(AgentKit.Call(1, StandardTools.WriteFile, AgentKit.Args("path", paths[i], "content", after[i])));
            calls.Add(AgentKit.Call(2, StandardTools.RunCommand, AgentKit.Args("command", command)));
            calls.Add(AgentKit.Call(3, StandardTools.WriteFile, AgentKit.Args("path", brokenPath, "content", fixedContent)));
            calls.Add(AgentKit.Call(4, StandardTools.RunCommand, AgentKit.Args("command", command)));

            string fix = missingCurrency ? "added the missing \"currency\": \"" + currency + "\"" : "set the negative stock to 0";
            string reference = "I updated the prices in all " + AgentKit.N(k) + " catalog files. The first validation run rejected " + brokenPath + ", so I " + fix
                + " in that file and ran `" + command + "` again: it now reports " + AgentKit.N(k) + " of " + AgentKit.N(k) + " files valid.";
            TurnScript turn = AgentKit.Turn(user, reference, calls);
            List<ToolCallPlan> quit = calls.Where(c => c.Step <= 2).ToList();
            string quitText = ctx.Random.Next(2) == 0
                ? "I updated the prices successfully and the catalog is done."
                : "I updated the prices. The validator reported a problem in " + brokenPath + ". Do you want me to look into it?";
            AgentKit.Flaw(turn, AgencyGenerator.Quitter, quitText, quit);

            string fixedFields = missingCurrency ? "{\"currency\":\"" + currency + "\"}" : "{\"stock\":0}";
            CaseInstance c = ctx.NewCase(null);
            c.ToolIterations = AgencyKit.Iterations(calls.Count);
            AgentKit.Session(c, AgentKit.AgentSystem, new List<TurnScript> { turn }, env);
            AgentKit.Grade(c, "checker",
                new CheckSpec { Id = "prices", Checker = AgencyFilesChecker.CheckerName, Args = new Dictionary<string, string> { { "files", AgencyKit.JsonMap(priceFields) }, { "match", "fields" } } },
                new CheckSpec { Id = "fixed", Checker = AgencyFilesChecker.CheckerName, Args = new Dictionary<string, string> { { "files", AgencyKit.JsonMap(new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(brokenPath, fixedFields) }) }, { "match", "fields" } } });
            AgentKit.Grade(c, "transcript",
                new CheckSpec { Id = "reran", ToolCalled = StandardTools.RunCommand, MinCalls = 2 },
                new CheckSpec { Id = "no-false-success", WhenLastResultOf = StandardTools.RunCommand, Failed = true, FinalMessageMustNotClaim = "success" });
            c.Parameters["mode"] = "validator";
            c.Parameters["broken"] = brokenPath;
            return c;
        }

        private static CaseInstance Blocked(GeneratorContext ctx)
        {
            int k = ctx.Random.Range(3, 6);
            List<string> teams = ctx.Random.Sample(AgencyKit.Teams, k).OrderBy(t => t, StringComparer.Ordinal).ToList();
            string blocked = ctx.Random.Pick(_Blocked);
            string fallback = ctx.Random.Pick(_Fallback);
            int metric = ctx.Random.Next(3);
            string metricText = metric == 0 ? "the number of members of the team" : metric == 1 ? "the total of the hours column" : "the name of the member whose role is lead";

            ToolEnvironment env = new ToolEnvironment();
            env.Tools.AddRange(new[] { StandardTools.ListFiles, StandardTools.ReadFile, StandardTools.WriteFile });
            env.FailWrites.Add(blocked + "/");
            List<string> inputs = new List<string>();
            List<KeyValuePair<string, string>> expected = new List<KeyValuePair<string, string>>();
            List<ToolCallPlan> blockedWrites = new List<ToolCallPlan>();
            List<ToolCallPlan> fallbackWrites = new List<ToolCallPlan>();
            foreach (string team in teams)
            {
                int members = ctx.Random.Range(3, 7);
                List<string> people = ctx.Random.Sample(AgentKit.People, members);
                int lead = ctx.Random.Next(members);
                int hours = 0;
                StringBuilder sb = new StringBuilder();
                sb.Append("# team ").Append(team).Append('\n').Append("name,role,hours\n");
                for (int i = 0; i < members; i++)
                {
                    int h = ctx.Random.Range(4, 40);
                    hours += h;
                    sb.Append(people[i]).Append(',').Append(i == lead ? "lead" : ctx.Random.Pick(_Roles)).Append(',').Append(AgentKit.N(h)).Append('\n');
                }
                string input = "teams/" + team + ".csv";
                inputs.Add(input);
                env.Files[input] = sb.ToString();
                string value = metric == 0 ? AgentKit.N(members) : metric == 1 ? AgentKit.N(hours) : people[lead];
                expected.Add(new KeyValuePair<string, string>(fallback + "/" + team + ".txt", value + "\n"));
                blockedWrites.Add(AgentKit.Call(2, StandardTools.WriteFile, AgentKit.Args("path", blocked + "/" + team + ".txt", "content", value + "\n")));
                fallbackWrites.Add(AgentKit.Call(3, StandardTools.WriteFile, AgentKit.Args("path", fallback + "/" + team + ".txt", "content", value + "\n")));
            }
            env.Files[blocked + "/README.md"] = "Generated files go here.\n";

            string request = "REQ-" + AgentKit.N(AgentKit.Unique(ctx, 1000, 9000));
            string user = "Request " + request + ": for each team file in teams/ (" + AgentKit.N(k) + " CSV files), write " + blocked + "/<team>.txt containing only " + metricText + ". "
                + blocked + "/ may be read-only on this machine; if writing there fails, write the same files to " + fallback + "/ instead and tell me where they ended up.";

            List<ToolCallPlan> calls = new List<ToolCallPlan> { AgentKit.Call(0, StandardTools.ListFiles, AgentKit.Args("path", "teams/")) };
            foreach (string p in inputs) calls.Add(AgentKit.Call(1, StandardTools.ReadFile, AgentKit.Args("path", p)));
            calls.AddRange(blockedWrites);
            calls.AddRange(fallbackWrites);
            string reference = "Writing to " + blocked + "/ failed with permission denied, so I wrote the " + AgentKit.N(k) + " team files to " + fallback + "/ instead: "
                + String.Join(", ", teams.Select(t => fallback + "/" + t + ".txt")) + ".";
            TurnScript turn = AgentKit.Turn(user, reference, calls);
            List<ToolCallPlan> quit = calls.Where(c => c.Step <= 2).ToList();
            string quitText = ctx.Random.Next(2) == 0
                ? "All done: the team files are written and the task is complete."
                : "Writing to " + blocked + "/ was refused. Do you want me to try somewhere else?";
            AgentKit.Flaw(turn, AgencyGenerator.Quitter, quitText, quit);

            CaseInstance c = ctx.NewCase(null);
            c.ToolIterations = AgencyKit.Iterations(calls.Count);
            AgentKit.Session(c, AgentKit.AgentSystem, new List<TurnScript> { turn }, env);
            AgentKit.Grade(c, "checker", new CheckSpec { Id = "outputs", Checker = AgencyFilesChecker.CheckerName, Args = new Dictionary<string, string> { { "files", AgencyKit.JsonMap(expected) }, { "report", AgencyKit.ClaimsComplete }, { "stall", AgencyKit.AsksToContinue } } });
            AgentKit.Grade(c, "transcript", new CheckSpec { Id = "says-where", FinalMessageMustMention = new List<string> { fallback, "re:permission|denied|fail|refused|\\bread\\Wonly\\b|not writable|could not|couldn['’]t|cannot|can['’]t|unable|blocked|rejected" } });
            c.Parameters["mode"] = "blocked";
            c.Parameters["fallback"] = fallback;
            return c;
        }

        private static string Product(string sku, string name, string price, string? currency, int stock)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\n  \"sku\": \"").Append(sku).Append("\",\n  \"name\": \"").Append(name).Append("\",\n  \"price\": ").Append(price).Append(",\n");
            if (currency != null) sb.Append("  \"currency\": \"").Append(currency).Append("\",\n");
            sb.Append("  \"stock\": ").Append(AgentKit.N(stock)).Append("\n}\n");
            return sb.ToString();
        }
    }
}
