namespace Waffle.Generators.Tools.Workflow
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Graders;

    /// <summary>
    /// recordedCall: exactly one call of a tool worked, and its arguments are the expected ones. Calls that the tool
    /// refused with an error changed nothing and do not count. Args: tool, expected (a JSON object with every argument)
    /// and unordered (comma separated paths whose lists may be in any order, as in toolCallMatch). One result per check.
    /// Thread safe (stateless).
    /// </summary>
    public class WorkflowOrderChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "recordedCall";

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            CheckSpec check = context.Check;
            string tool = Arg(check, "tool");
            string? unordered = null;
            check.Args?.TryGetValue("unordered", out unordered);
            HashSet<string> paths = new HashSet<string>((unordered ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), StringComparer.Ordinal);
            List<ToolCallRecord> calls = context.Session.ToolCalls.Where(c => String.Equals(c.Name, tool, StringComparison.Ordinal) && !c.IsError && !c.Malformed).ToList();
            if (calls.Count != 1) return Result(check, false, calls.Count < 1 ? "no call of " + tool + " worked" : tool + " worked " + calls.Count + " times, expected once");
            try
            {
                using (JsonDocument expected = JsonText.Parse(Arg(check, "expected")))
                using (JsonDocument actual = JsonText.Parse(calls[0].ArgumentsJson))
                {
                    string? difference = ToolCallMatchChecker.Difference(actual.RootElement, expected.RootElement, "", new List<string>(), paths);
                    return Result(check, difference == null, difference == null ? "as expected" : ResponseText.Evidence(difference));
                }
            }
            catch (JsonException e)
            {
                throw new GraderException("recordedCall check '" + check.Id + "' cannot read the arguments: " + e.Message, e);
            }
        }

        private static List<CheckResult> Result(CheckSpec check, bool passed, string evidence)
        {
            return new List<CheckResult> { CheckResults.Make(check, passed, "checker", evidence) };
        }

        private static string Arg(CheckSpec check, string name)
        {
            string? value = null;
            if (check.Args == null || !check.Args.TryGetValue(name, out value) || String.IsNullOrWhiteSpace(value)) throw new GraderException("recordedCall check '" + check.Id + "' needs Args[\"" + name + "\"].");
            return value;
        }
    }
}
