namespace Waffle.Execution
{
    using System;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Code.Sql;
    using Waffle.Subjects;

    /// <summary>
    /// Decides whether a case can run against a subject. A case the subject cannot run is NotApplicable, never a
    /// failure. Thread safe (stateless).
    /// </summary>
    public static class CaseApplicability
    {
        /// <summary>
        /// Why a case that only a judge can grade is left out of a run without one.
        /// </summary>
        internal const string NeedsJudge = "needs a judge (rubric checks are not graded without --judge-model)";

        /// <summary>
        /// Why a case with a query of the model is left out where SQLite is missing.
        /// </summary>
        internal const string NeedsSqlite = "needs the library of SQLite, which is not beside this program (the archive of a release has it)";

        private const string _NoToolServer = "needs simulated tools, and this harness has no documented way to take them from an MCP server for a single run";

        /// <summary>
        /// Whether a harness gets the simulated tools of the case from an MCP server: when the case needs them, and the harness can
        /// use such a server. Every other case with tools runs with the harness's own tools in a sandbox.
        /// </summary>
        /// <param name="testCase">Case. Not null.</param>
        /// <param name="capabilities">Capabilities of the subject. Not null.</param>
        /// <returns>True when the case runs with a tool server.</returns>
        internal static bool UsesToolServer(CaseInstance testCase, SubjectCapabilities capabilities)
        {
            ArgumentNullException.ThrowIfNull(testCase);
            ArgumentNullException.ThrowIfNull(capabilities);
            return !capabilities.SimulatedTools && capabilities.SandboxTools && capabilities.ToolServer
                && (testCase.Requires.Contains(RequirementEnum.SimulatedTools) || testCase.Sessions.Any(s => s.Tools != null && (s.Tools.FailWrites.Count > 0 || KeepsRecords(s.Tools))));
        }

        // Scripts in a sandbox only print: they change no records, and do not stop after a number of answers.
        private static bool KeepsRecords(ToolEnvironment tools)
        {
            return tools.Actions.Count > 0 || tools.Scripted.Any(r => r.Times != null || r.Acts);
        }

        /// <summary>
        /// Check a case.
        /// </summary>
        /// <param name="testCase">Case.</param>
        /// <param name="capabilities">Subject capabilities, or null to treat every capability as present.</param>
        /// <param name="toolMode">Tool mode.</param>
        /// <param name="judgeConfigured">True when a judge is configured.</param>
        /// <param name="maxContextTokens">Context limit in estimated tokens. Below zero counts as zero.</param>
        /// <returns>Null when applicable, otherwise the reason.</returns>
        public static string? Check(CaseInstance testCase, SubjectCapabilities? capabilities, ToolModeEnum toolMode, bool judgeConfigured, int maxContextTokens)
        {
            ArgumentNullException.ThrowIfNull(testCase);
            Guard.Defined(toolMode, nameof(toolMode));
            maxContextTokens = Guard.AtLeastZero(maxContextTokens);
            bool multi = testCase.Requires.Contains(RequirementEnum.MultiTurn) || testCase.Sessions.Any(s => s.Turns.Count > 1);
            bool tools = testCase.Requires.Contains(RequirementEnum.Tools) || testCase.Requires.Contains(RequirementEnum.SimulatedTools) || testCase.Sessions.Any(s => s.Tools != null);
            bool simulatedOnly = testCase.Requires.Contains(RequirementEnum.SimulatedTools);
            bool judgeOnly = JudgeOnly(testCase);

            if (capabilities != null)
            {
                if (multi && !capabilities.MultiTurn) return "needs multi-turn conversations, which this subject does not support";
                if (!capabilities.GivenReplies && testCase.Sessions.Any(s => s.Turns.Any(t => t.Given != null))) return "needs a conversation with a reply that the model did not write, which a subject that keeps its own conversation cannot take";
                if (tools)
                {
                    if (toolMode == ToolModeEnum.Off) return "needs tools, and the tool mode is off";
                    bool simulated = capabilities.SimulatedTools || UsesToolServer(testCase, capabilities);
                    bool sandbox = capabilities.SandboxTools;
                    if (simulatedOnly && !simulated) return sandbox ? _NoToolServer : "needs simulated tools with exact tool calls, which this subject does not support";
                    if (!simulated && !sandbox) return "needs tool calling, which this subject does not support";
                    bool failWrites = testCase.Sessions.Any(se => se.Tools != null && se.Tools.FailWrites != null && se.Tools.FailWrites.Count > 0);
                    if (failWrites && !simulated) return "needs simulated write failures, which a real sandbox cannot enforce (agents can replace read-only files)";
                    if (!simulated && testCase.Sessions.Any(se => se.Tools != null && KeepsRecords(se.Tools))) return sandbox ? _NoToolServer : "needs simulated tools that keep records, which this subject does not support";
                    if (!capabilities.SimulatedTools && testCase.Graders.Any(g => g.Checks.Any(c => c.Required && !String.IsNullOrEmpty(c.ParallelCalls)))) return "checks which tool calls came in one reply, which a harness does not show";
                }
            }
            if (judgeOnly && !judgeConfigured) return NeedsJudge;
            if (RunsQueries(testCase) && !SqlSandbox.Available) return NeedsSqlite;

            long tokens = EstimateContextTokens(testCase);
            if (tokens > maxContextTokens) return "needs about " + tokens + " tokens of context, above the limit of " + maxContextTokens;
            return null;
        }

        /// <summary>
        /// Whether the grading of the case runs a query of the model in SQLite.
        /// </summary>
        /// <param name="testCase">Case. Not null.</param>
        /// <returns>True when a check uses SQLite.</returns>
        internal static bool RunsQueries(CaseInstance testCase)
        {
            ArgumentNullException.ThrowIfNull(testCase);
            return testCase.Graders.Any(g => g.Checks.Any(c => String.Equals(c.Checker, SqlQueryChecker.CheckerName, StringComparison.Ordinal)));
        }

        /// <summary>
        /// Whether only a judge can grade the case.
        /// </summary>
        internal static bool JudgeOnly(CaseInstance testCase)
        {
            ArgumentNullException.ThrowIfNull(testCase);
            return testCase.Graders.Count > 0 && testCase.Graders.All(g => String.Equals(g.Type, "rubric", StringComparison.Ordinal));
        }

        /// <summary>
        /// Estimate the largest context a case needs, at four characters per token: the system prompt, every turn and
        /// the files of the largest session.
        /// </summary>
        /// <param name="testCase">Case.</param>
        /// <returns>Estimated tokens.</returns>
        public static long EstimateContextTokens(CaseInstance testCase)
        {
            ArgumentNullException.ThrowIfNull(testCase);
            long max = 0;
            foreach (SessionScript s in testCase.Sessions)
            {
                long chars = (s.System ?? "").Length + s.Turns.Sum(t => TurnPicker.Forms(t).Max(f => (long)f.User.Length + f.Reference.Text.Length));
                if (s.Tools != null) chars += s.Tools.Files.Values.Sum(v => (long)v.Length) + s.Tools.Scripted.Sum(x => (long)x.Result.Length);
                long tokens = (chars + 3) / 4;
                if (tokens > max) max = tokens;
            }
            return max;
        }
    }
}
