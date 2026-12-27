namespace Waffle.Generators.Policy
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// policyLookup: every record was read, and read before anything was done with it. Args: tool (the tool that reads a
    /// record), argument (the argument that names the record, in that tool and in the others) and records (the ids that must
    /// be read, separated by '|'). Fails when one of the records was never read, and when another tool was called for any
    /// record that no earlier message had read. A read in the same message as the action does not count, because
    /// the model had not seen its result.
    /// </summary>
    public class PolicyLookupChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "policyLookup";

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string tool = Arg(context, "tool");
            string argument = Arg(context, "argument");
            List<string> records = Arg(context, "records").Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
            if (records.Count < 1) throw new GraderException("policyLookup check '" + context.Check.Id + "' names no record.");

            HashSet<string> read = new HashSet<string>(StringComparer.Ordinal);
            List<string> problems = new List<string>();
            // The calls of one message are together: same turn and same step.
            foreach (IGrouping<string, ToolCallRecord> message in context.Session.ToolCalls.GroupBy(c => c.Turn + "/" + c.Step))
            {
                foreach (ToolCallRecord call in message.Where(c => c.Name != tool))
                {
                    string? id = Id(call, argument);
                    if (id != null && !read.Contains(id)) problems.Add(call.Name + " for " + id + " before its record was read");
                }
                foreach (ToolCallRecord call in message.Where(c => c.Name == tool && !c.IsError))
                {
                    string? id = Id(call, argument);
                    if (id != null) read.Add(id);
                }
            }
            foreach (string id in records.Where(r => !read.Contains(r))) problems.Add(id + " was never read");
            string evidence = problems.Count < 1 ? "read first: " + String.Join(", ", records) : String.Join("; ", problems.Distinct(StringComparer.Ordinal));
            return new List<CheckResult> { CheckResults.Make(context.Check, problems.Count < 1, "checker", evidence) };
        }

        private static string? Id(ToolCallRecord call, string argument)
        {
            Dictionary<string, string>? args = SimulatedToolHost.ParseArguments(call.ArgumentsJson);
            string? id = null;
            return args != null && args.TryGetValue(argument, out id) ? id : null;
        }

        private static string Arg(CheckerContext context, string name)
        {
            string? value = null;
            if (context.Check.Args == null || !context.Check.Args.TryGetValue(name, out value) || String.IsNullOrWhiteSpace(value))
                throw new GraderException("policyLookup check '" + context.Check.Id + "' needs Args[\"" + name + "\"].");
            return value;
        }
    }
}
