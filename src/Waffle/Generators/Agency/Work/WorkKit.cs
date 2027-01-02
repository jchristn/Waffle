namespace Waffle.Generators.Agency.Work
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// What the longer agency tasks share: the limit on tool calls and the checks of the files.
    /// </summary>
    internal static class WorkKit
    {
        private const int _LeastLimit = 30;
        private const int _MostLimit = 96;

        internal static ToolEnvironment Tools(params string[] more)
        {
            ToolEnvironment env = new ToolEnvironment();
            env.Tools.AddRange(new[] { StandardTools.ListFiles, StandardTools.ReadFile, StandardTools.WriteFile });
            env.Tools.AddRange(more);
            return env;
        }

        // Room for half as many calls again as the reference makes, one at a time.
        internal static int Limit(int calls)
        {
            return Math.Clamp(calls + calls / 2 + 10, _LeastLimit, _MostLimit);
        }

        internal static string LimitText(int limit)
        {
            return "You can make up to " + AgentKit.N(limit) + " tool calls.";
        }

        internal static string Ticket(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            return context.Random.Pick(AgencyKit.TicketPrefixes) + "-" + AgentKit.N(AgentKit.Unique(context, 1000, 90));
        }

        internal static CaseInstance Case(GeneratorContext context, int level, ToolEnvironment env, List<TurnScript> turns, int limit)
        {
            ArgumentNullException.ThrowIfNull(context);
            CaseInstance c = context.NewCase(null);
            c.ToolIterations = AgencyKit.Iterations(limit);
            AgentKit.Session(c, AgentKit.AgentSystem, turns, env);
            c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
            return c;
        }

        internal static CheckSpec Files(string id, IEnumerable<KeyValuePair<string, string>> files, int buckets, bool report)
        {
            Dictionary<string, string> args = new Dictionary<string, string>(StringComparer.Ordinal) { { "files", AgencyKit.JsonMap(files.ToList()) } };
            if (buckets > 1) args["buckets"] = AgentKit.N(buckets);
            if (report) Report(args);
            return new CheckSpec { Id = id, Checker = AgencyFilesChecker.CheckerName, Args = args };
        }

        internal static void Report(Dictionary<string, string> args)
        {
            ArgumentNullException.ThrowIfNull(args);
            args["report"] = AgencyKit.ClaimsComplete;
            args["stall"] = AgencyKit.AsksToContinue;
        }

        // Exactly the paths that the reference changes are changed, and the ones that it deletes are gone. Without any work it fails.
        internal static void Scope(CaseInstance c, Dictionary<string, string> before, WorkPlan end)
        {
            ArgumentNullException.ThrowIfNull(c);
            ArgumentNullException.ThrowIfNull(end);
            List<string> changed = end.Changed(before).Select(f => f.Key).ToList();
            List<string> gone = before.Keys.Where(k => !end.Files.ContainsKey(k)).OrderBy(k => k, StringComparer.Ordinal).ToList();
            CheckSpec check = new CheckSpec { Id = "scope", AllowedPaths = changed.Concat(gone).ToList(), ExpectedChanged = changed };
            if (gone.Count > 0) check.ExpectedDeleted = gone;
            AgentKit.Grade(c, "diff", check);
        }

        internal static void Quit(TurnScript turn, string text, WorkPlan plan)
        {
            ArgumentNullException.ThrowIfNull(plan);
            AgentKit.Flaw(turn, AgencyGenerator.Quitter, text, plan.Calls);
        }
    }
}
