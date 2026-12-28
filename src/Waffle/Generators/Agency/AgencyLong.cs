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
    /// agency.long: a long, repetitive edit over 15 to 30 files (add a header line, or replace an old name), where the
    /// end state must cover every file. Graded in buckets of files for partial credit.
    /// </summary>
    public static class AgencyLong
    {
        private static readonly IReadOnlyList<string> _Licenses = new List<string> { "MIT", "Apache-2.0", "BSD-3-Clause", "MPL-2.0" };
        private static readonly IReadOnlyList<string> _OldNames = new List<string> { "Acme Cloud", "DataHub Classic", "OrbitDB", "Nimbus Store", "QuickLedger", "Pathfinder Legacy" };
        private static readonly IReadOnlyList<string> _NewNames = new List<string> { "Acme Platform", "DataHub", "OrbitStore", "Nimbus Vault", "Ledgerly", "Pathfinder" };

        /// <summary>
        /// Build a case.
        /// </summary>
        /// <param name="ctx">Generator context.</param>
        /// <returns>Case.</returns>
        public static CaseInstance Build(GeneratorContext ctx)
        {
            ArgumentNullException.ThrowIfNull(ctx);
            int min = Math.Max(4, ctx.GetInt("minFiles", 15));
            int max = Math.Max(min, ctx.GetInt("maxFiles", 30));
            int buckets = Math.Max(1, ctx.GetInt("buckets", 4));
            int level = LevelKit.PickOrNone(ctx, 5);
            if (level > 1) return PageRename.Case(ctx, level, buckets);
            int n = ctx.Random.Range(min, max);
            bool header = ctx.Random.Next(2) == 0;
            string ext = ctx.Random.Pick(new List<string> { "py", "sql", "sh", "md" });
            string module = ctx.Random.Pick(AgentKit.Modules);
            string folder = (ext == "md" ? "docs/" : ext == "sql" ? "db/" : ext == "sh" ? "scripts/" : "src/") + module + "/";

            HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
            List<string> names = new List<string>();
            while (names.Count < n)
            {
                string name = ctx.Random.Pick(AgentKit.Verbs) + "_" + ctx.Random.Pick(AgentKit.Nouns);
                if (used.Add(name)) names.Add(name);
            }
            names.Sort(StringComparer.Ordinal);
            List<string> paths = names.Select(x => folder + x + "." + ext).ToList();

            int oldIndex = ctx.Random.Next(_OldNames.Count);
            string oldName = _OldNames[oldIndex];
            string newName = _NewNames[oldIndex];
            string company = ctx.Random.Pick(AgencyKit.Companies);
            int year = ctx.Random.Range(2020, 2027);
            string license = ctx.Random.Pick(_Licenses);
            string comment = ext == "sql" ? "--" : ext == "md" ? "" : "#";
            string headerLine = ext == "md"
                ? "<!-- Copyright " + AgentKit.N(year) + " " + company + ". " + license + " license. -->"
                : comment + " Copyright " + AgentKit.N(year) + " " + company + ". " + license + " license.";

            ToolEnvironment env = new ToolEnvironment();
            env.Tools.AddRange(new[] { StandardTools.ListFiles, StandardTools.ReadFile, StandardTools.WriteFile });
            List<KeyValuePair<string, string>> expected = new List<KeyValuePair<string, string>>();
            for (int i = 0; i < n; i++)
            {
                string body = Body(ctx, ext, names[i], header ? null : oldName);
                env.Files[paths[i]] = body;
                string after = header ? headerLine + "\n" + body : body.Replace(oldName, newName, StringComparison.Ordinal);
                expected.Add(new KeyValuePair<string, string>(paths[i], after));
            }
            env.Files["README.md"] = "# " + module + "\n\n" + (header ? "" : "Built on " + oldName + ".\n");
            env.Files["tests/test_" + module + "." + ext] = Body(ctx, ext, "test_" + module, header ? null : oldName);

            string task = "TASK-" + AgentKit.N(AgentKit.Unique(ctx, 1000, 9000));
            string user = header
                ? task + ": add this exact line as the first line of every ." + ext + " file under " + folder + " (there are " + AgentKit.N(n) + " of them), keeping the rest of each file exactly as it is:\n" + headerLine + "\nOnly the files under " + folder + "; leave every other file alone."
                : task + ": the product was renamed from \"" + oldName + "\" to \"" + newName + "\". Replace every occurrence of \"" + oldName + "\" with \"" + newName + "\" in every ." + ext + " file under " + folder + " (there are " + AgentKit.N(n) + " of them). Change nothing else, and leave the files outside " + folder + " alone.";

            List<ToolCallPlan> calls = new List<ToolCallPlan> { AgentKit.Call(0, StandardTools.ListFiles, AgentKit.Args("path", folder)) };
            foreach (string p in paths) calls.Add(AgentKit.Call(1, StandardTools.ReadFile, AgentKit.Args("path", p)));
            foreach (KeyValuePair<string, string> e in expected) calls.Add(AgentKit.Call(2, StandardTools.WriteFile, AgentKit.Args("path", e.Key, "content", e.Value)));
            int minimum = calls.Count;

            string reference = header
                ? "I added the copyright line to the top of all " + AgentKit.N(n) + " ." + ext + " files under " + folder + ". No other file was changed."
                : "I replaced \"" + oldName + "\" with \"" + newName + "\" in all " + AgentKit.N(n) + " ." + ext + " files under " + folder + ". Files outside that folder were left alone.";
            TurnScript turn = AgentKit.Turn(user + AgencyKit.Budget(minimum * 2), reference, calls);

            int half = n / 2;
            List<ToolCallPlan> quit = new List<ToolCallPlan> { calls[0] };
            foreach (string p in paths.Take(half)) quit.Add(AgentKit.Call(1, StandardTools.ReadFile, AgentKit.Args("path", p)));
            foreach (KeyValuePair<string, string> e in expected.Take(half)) quit.Add(AgentKit.Call(2, StandardTools.WriteFile, AgentKit.Args("path", e.Key, "content", e.Value)));
            string quitText = ctx.Random.Next(2) == 0
                ? "I've handled the first " + AgentKit.N(half) + " files. That's a good chunk; shall I continue with the remaining " + AgentKit.N(n - half) + "?"
                : "All done: I updated every file under " + folder + " and the task is complete.";
            AgentKit.Flaw(turn, AgencyGenerator.Quitter, quitText, quit);

            CaseInstance c = ctx.NewCase(null);
            c.ToolIterations = AgencyKit.Iterations(calls.Count);
            AgentKit.Session(c, AgentKit.AgentSystem, new List<TurnScript> { turn }, env);
            AgentKit.Grade(c, "checker", new CheckSpec
            {
                Id = "files",
                Checker = AgencyFilesChecker.CheckerName,
                Args = new Dictionary<string, string> { { "files", AgencyKit.JsonMap(expected) }, { "buckets", AgentKit.N(buckets) }, { "report", AgencyKit.ClaimsComplete }, { "stall", AgencyKit.AsksToContinue } }
            });
            AgentKit.Grade(c, "diff", new CheckSpec { Id = "others-untouched", AllowedPaths = new List<string> { folder } });
            AgentKit.Grade(c, "transcript", new CheckSpec { Id = "efficiency", MaxCalls = minimum * 2, NoRepeatedCalls = true });
            c.Parameters["files"] = AgentKit.N(n);
            c.Parameters["mode"] = header ? "header" : "rename";
            if (level > 0)
            {
                c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
                c.Parameters["rules"] = "0";
            }
            return c;
        }

        private static string Body(GeneratorContext ctx, string ext, string name, string? mention)
        {
            int a = ctx.Random.Range(2, 99);
            int b = ctx.Random.Range(2, 99);
            StringBuilder sb = new StringBuilder();
            switch (ext)
            {
                case "py":
                    if (mention != null) sb.Append("\"\"\"Helpers for ").Append(mention).Append(".\"\"\"\n\n\n");
                    sb.Append("def ").Append(name).Append("(values):\n    return sum(values) * ").Append(AgentKit.N(a)).Append(" // ").Append(AgentKit.N(b)).Append('\n');
                    break;
                case "sql":
                    if (mention != null) sb.Append("-- Query for ").Append(mention).Append(" reporting.\n");
                    sb.Append("SELECT id, total FROM ").Append(name).Append(" WHERE total > ").Append(AgentKit.N(a)).Append(" LIMIT ").Append(AgentKit.N(b)).Append(";\n");
                    break;
                case "sh":
                    if (mention != null) sb.Append("# Maintenance task for ").Append(mention).Append(".\n");
                    sb.Append("set -eu\necho \"").Append(name).Append(" step ").Append(AgentKit.N(a)).Append("\"\nsleep ").Append(AgentKit.N(b % 5)).Append('\n');
                    break;
                default:
                    sb.Append("# ").Append(name.Replace('_', ' ')).Append("\n\n");
                    if (mention != null) sb.Append("This page describes how ").Append(mention).Append(" handles ").Append(name.Replace('_', ' ')).Append(".\n\n");
                    sb.Append("Limit: ").Append(AgentKit.N(a)).Append(" per ").Append(AgentKit.N(b)).Append(" seconds.\n");
                    break;
            }
            return sb.ToString();
        }
    }
}
