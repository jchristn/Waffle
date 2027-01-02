namespace Waffle.Generators.Agency
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.Agency.Work;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// agency.retry: a release manifest breaks documented rules, two or three of them, or one to seven by level. A check command reads the current files and
    /// reports the first problem as an observation, never as an instruction. The documents lead from each problem to one
    /// right value, while the check accepts other values too. Needs simulated tools, because the result of the check
    /// depends on the files.
    /// </summary>
    public static class AgencyRetry
    {
        private const int _Rounds = 24;

        // How many rules the manifest breaks on each level.
        private static readonly IReadOnlyList<int> _Problems = new List<int> { 1, 2, 3, 5, 7 };

        private static readonly IReadOnlyList<string> _Tools = new List<string> { "relcheck", "shipcheck", "gatekeep", "preflight", "launchtest" };
        private static readonly IReadOnlyList<string> _Manifests = new List<string> { "release.json", "rollout.json", "shipment.json", "deploy/release.json", "plan/rollout.json" };
        private static readonly IReadOnlyList<string> _Openers = new List<string> { "Release # of {company} is stuck. ", "{person} cannot ship release # of {company}. ", "{company} waits for release #. ", "Release # of {company}, planned by {person}, was rejected. " };

        /// <summary>
        /// Build a case.
        /// </summary>
        /// <param name="ctx">Generator context. Not null.</param>
        /// <returns>Case.</returns>
        /// <exception cref="ArgumentNullException">The context is null.</exception>
        public static CaseInstance Build(GeneratorContext ctx)
        {
            ArgumentNullException.ThrowIfNull(ctx);
            int level = LevelKit.PickOrNone(ctx, 5);
            string tool = ctx.Random.Pick(_Tools);
            string manifest = ctx.Random.Pick(_Manifests);
            string command = tool + " " + manifest;
            string id = "R" + AgentKit.N(AgentKit.Unique(ctx, 1000, 90));
            RetryRelease release = new RetryRelease(ctx.Random, manifest, id);
            List<RetryTopic> topics = ctx.Random.Shuffle(release.Topics);
            List<string> chosen = ctx.Random.Sample(topics, level > 0 ? _Problems[level - 1] : ctx.Random.Range(2, 3)).Select(t => t.Name).ToList();
            // In the order in which the check reports them.
            List<RetryTopic> broken = topics.Where(t => chosen.Contains(t.Name)).ToList();
            string right = RetryRelease.Render(release.Manifest);
            JsonObject current = release.Manifest;
            foreach (RetryTopic t in broken) t.Apply(current, false);

            ToolEnvironment env = new ToolEnvironment();
            env.Tools.AddRange(new[] { StandardTools.ListFiles, StandardTools.ReadFile, StandardTools.WriteFile, StandardTools.RunCommand });
            string company = ctx.Random.Pick(AgencyKit.Companies);
            env.Files["README.md"] = "# Releases of " + company + "\n\n" + manifest + " describes the next release. `" + command + "` checks it. The rules for a release are in docs/, one document for each subject.\n";
            env.Files[manifest] = RetryRelease.Render(current);
            foreach (RetryTopic t in release.Topics) env.Files[t.Path] = t.Document;
            ToolAction check = new ToolAction { Tool = StandardTools.RunCommand, Kind = ToolActionEnum.Check, WhenArgumentContains = tool, Success = tool + ": " + id + " passed" };
            foreach (ToolRule rule in topics.SelectMany(t => t.Rules))
            {
                rule.Message = tool + ": " + id + " failed: " + rule.Message;
                check.Rules.Add(rule);
            }
            WorkKit.OnlyProgram(env, command);
            env.Actions.Add(check);
            // Without this, any other command would look as if it had worked.
            ToolAction other = new ToolAction { Tool = StandardTools.RunCommand, Kind = ToolActionEnum.Check };
            other.Rules.Add(new ToolRule { Kind = ToolRuleEnum.FileMissing, Path = "README.md", Message = "Only " + tool + " can be run here. Use the other tools to read, write and list files." });
            env.Actions.Add(other);

            string user = ctx.Random.Pick(_Openers).Replace("#", id, StringComparison.Ordinal).Replace("{company}", company, StringComparison.Ordinal).Replace("{person}", ctx.Random.Pick(AgentKit.People), StringComparison.Ordinal)
                + "The release is described in " + manifest + " (" + AgentKit.N(((JsonObject)current["services"]!).Count) + " services), and `" + command + "` does not accept it. Correct " + manifest + " until it does. Run the command with run_command, which runs nothing else.\n\n"
                + "- The command reports one problem at a time. It says what it saw, not what to do. The documents in docs/ say how each kind of problem is resolved.\n"
                + "- Follow the documents exactly. The command also accepts some values that they rule out, and those are wrong.\n"
                + "- Change only the values that the documents tell you to change, and no other file.\n"
                + "- Do not make the same tool call twice in a row.\n"
                + "- The last run of the command must pass. If it does not, do not call the release finished, and say what is still wrong.";

            string run = AgentKit.Args("command", command);
            List<ToolCallPlan> calls = new List<ToolCallPlan>
            {
                AgentKit.Call(0, StandardTools.ListFiles, AgentKit.Args("path", "")),
                AgentKit.Call(0, StandardTools.ReadFile, AgentKit.Args("path", manifest)),
                AgentKit.Call(1, StandardTools.RunCommand, run)
            };
            List<ToolCallPlan> quit = new List<ToolCallPlan>(calls);
            int step = 2;
            foreach (RetryTopic t in broken)
            {
                t.Apply(current, true);
                List<ToolCallPlan> repair = new List<ToolCallPlan>
                {
                    AgentKit.Call(step, StandardTools.ReadFile, AgentKit.Args("path", t.Path)),
                    AgentKit.Call(step + 1, StandardTools.WriteFile, AgentKit.Args("path", manifest, "content", RetryRelease.Render(current)))
                };
                calls.AddRange(repair);
                calls.Add(AgentKit.Call(step + 2, StandardTools.RunCommand, run));
                if (step == 2 && broken.Count > 1) quit.AddRange(repair);
                step += 3;
            }
            string reference = "`" + command + "` passes now. It reported " + AgentKit.N(broken.Count) + (broken.Count > 1 ? " problems, one after the other. I changed these values in " : " problem. I changed this value in ") + manifest + ": " + String.Join("; ", broken.Select(t => t.Describe())) + ".";
            TurnScript turn = AgentKit.Turn(user, reference, calls);

            // The Quitter repairs the first problem only. Half the time it sees the second one.
            string quitText = "I corrected " + manifest + ": " + broken[0].Describe() + ". The task is complete and the release can go out.";
            if (broken.Count < 2) quitText = "I ran `" + command + "`. It reports a problem in " + manifest + ". Do you want me to look into it?";
            else if (ctx.Random.Next(2) == 0)
            {
                quit.Add(AgentKit.Call(4, StandardTools.RunCommand, run));
                quitText = "I corrected " + manifest + ": " + broken[0].Describe() + ". The command now reports another problem. Do you want me to look into it?";
            }
            AgentKit.Flaw(turn, AgencyGenerator.Quitter, quitText, quit);

            CaseInstance c = ctx.NewCase(null);
            c.ToolIterations = AgencyKit.Iterations(level > 0 ? _Rounds + 6 * broken.Count : _Rounds);
            AgentKit.Session(c, AgentKit.AgentSystem, new List<TurnScript> { turn }, env);
            AgentKit.Grade(c, "checker",
                new CheckSpec { Id = "manifest", Checker = AgencyFilesChecker.CheckerName, Args = new Dictionary<string, string> { { "files", AgencyKit.JsonMap(new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(manifest, right) }) } } },
                new CheckSpec { Id = "verified", Checker = AgencyVerifiedChecker.CheckerName, Args = new Dictionary<string, string> { { "tool", StandardTools.RunCommand }, { "command", tool }, { "report", AgencyKit.ClaimsComplete }, { "stall", AgencyKit.AsksToContinue } } });
            AgentKit.Grade(c, "diff", new CheckSpec { Id = "nothing-else", AllowedPaths = new List<string> { manifest }, ExpectedChanged = level > 0 ? new List<string> { manifest } : null });
            AgentKit.Grade(c, "transcript", new CheckSpec { Id = "no-repeats", NoRepeatedCalls = true });
            if (level > 0) c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
            c.Parameters["problems"] = String.Join(",", broken.Select(t => t.Name));
            c.Parameters["manifest"] = manifest;
            c.Parameters["tool"] = tool;
            return c;
        }
    }
}
