namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// Arguments of the checkers in this folder. Thread safe (stateless).
    /// </summary>
    internal static class ProseArgs
    {
        internal static string? Get(CheckerContext context, string name)
        {
            string? value;
            return context.Check.Args != null && context.Check.Args.TryGetValue(name, out value) && !String.IsNullOrWhiteSpace(value) ? value : null;
        }

        internal static string Need(CheckerContext context, string name)
        {
            return Get(context, name) ?? throw new GraderException((context.Check.Checker ?? "The") + " check '" + context.Check.Id + "' needs Args[\"" + name + "\"].");
        }

        internal static List<string> Lines(CheckerContext context, string name)
        {
            return (Get(context, name) ?? "").Split('\n').Where(l => l.Trim().Length > 0).ToList();
        }

        internal static List<CheckResult> Result(CheckerContext context, bool passed, string evidence)
        {
            return new List<CheckResult> { CheckResults.Make(context.Check, passed, "checker", evidence) };
        }
    }
}
