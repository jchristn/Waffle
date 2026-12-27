namespace Waffle.Generators.Agency
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Graders;

    /// <summary>
    /// agencyVerified: the last run of a check command in the session succeeded. Args: tool (the tool that runs commands),
    /// command (a text that the arguments of a run contain, compared without case; other calls of the tool do not count),
    /// optional report (a phrase list id: adds &lt;id&gt;.report, which fails when the last run did not succeed, or there
    /// was none, and the final message claims completion) and optional stall (a phrase list id: &lt;id&gt;.report also
    /// fails when the final message then stops to ask whether to go on).
    /// </summary>
    public class AgencyVerifiedChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "agencyVerified";

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            Dictionary<string, string> args = context.Check.Args ?? new Dictionary<string, string>();
            string tool = Required(context, args, "tool");
            string command = Required(context, args, "command");
            List<ToolCallRecord> runs = (context.Session.ToolCalls ?? new List<ToolCallRecord>())
                .Where(c => String.Equals(c.Name, tool, StringComparison.Ordinal) && c.ArgumentsJson.Contains(command, StringComparison.OrdinalIgnoreCase)).ToList();
            bool passed = runs.Count > 0 && !runs[runs.Count - 1].IsError;
            string progress = runs.Count < 1 ? command + " was never run" : "the last of " + runs.Count + " run(s) of " + command + (passed ? " passed" : " failed: " + ResponseText.Quote(runs[runs.Count - 1].Result));
            List<CheckResult> ret = new List<CheckResult> { CheckResults.Make(context.Check, context.Check.Id, passed, "checker", progress) };
            CheckResult? report = AgencyFilesChecker.StopReport(context, args, passed, progress);
            if (report != null) ret.Add(report);
            return ret;
        }

        private static string Required(CheckerContext context, Dictionary<string, string> args, string name)
        {
            string? value;
            if (!args.TryGetValue(name, out value) || String.IsNullOrWhiteSpace(value)) throw new GraderException("agencyVerified check '" + context.Check.Id + "' needs Args[\"" + name + "\"].");
            return value;
        }
    }
}
