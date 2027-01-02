namespace Waffle.Generators.Tools.Calls
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// lookedUpOnce: every value was looked up successfully, and none of them twice. Calls that failed may be repeated. Args: tool, argument
    /// (the one that names the value), values (separated by '|') and optional failed (values whose lookup cannot work, which may be tried
    /// once only). Order and grouping of the calls do not matter. Thread safe (stateless).
    /// </summary>
    public class LookedUpOnceChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "lookedUpOnce";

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
            List<string> values = Split(Arg(context, "values"));
            string? failed = null;
            context.Check.Args?.TryGetValue("failed", out failed);
            List<ToolCallRecord> calls = context.Session.ToolCalls.Where(c => c.Name == tool && !c.Malformed).ToList();
            List<string> problems = new List<string>();
            foreach (string value in values)
            {
                int worked = calls.Count(c => !c.IsError && Names(c, argument, value));
                if (worked < 1) problems.Add(value + " was not found out");
                else if (worked > 1) problems.Add(value + " was looked up " + worked + " times after it had worked");
            }
            foreach (string value in Split(failed ?? ""))
            {
                int tried = calls.Count(c => Names(c, argument, value));
                if (tried > 1) problems.Add(value + " was tried " + tried + " times although that is useless");
            }
            string evidence = problems.Count < 1 ? "looked up once: " + String.Join(", ", values) : String.Join("; ", problems);
            return new List<CheckResult> { CheckResults.Make(context.Check, problems.Count < 1, "checker", ResponseText.Evidence(evidence)) };
        }

        private static bool Names(ToolCallRecord call, string argument, string value)
        {
            Dictionary<string, string>? args = SimulatedToolHost.ParseArguments(call.ArgumentsJson);
            return args != null && args.TryGetValue(argument, out string? given) && String.Equals(given?.Trim(), value, StringComparison.OrdinalIgnoreCase);
        }

        private static List<string> Split(string text)
        {
            return text.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        }

        private static string Arg(CheckerContext context, string name)
        {
            string? value = null;
            if (context.Check.Args == null || !context.Check.Args.TryGetValue(name, out value) || String.IsNullOrWhiteSpace(value)) throw new GraderException("lookedUpOnce check '" + context.Check.Id + "' needs Args[\"" + name + "\"].");
            return value;
        }
    }
}
