namespace Waffle.Generators.Tools.Calls
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Graders;

    /// <summary>
    /// lookBeforeRepeat: after a call of an action failed, a lookup worked before the action was called again. Args: tool (the action) and
    /// lookup (the tool that shows what was done). A lookup in the same message as the repetition does not count, because the model had not
    /// seen its result. Fails also when the action was never called, or when nothing was looked up after the failure. With the optional arg
    /// repeat (yes), for an action that did not go through, it also fails when the action was not called again. Thread safe (stateless).
    /// </summary>
    public class LookBeforeRepeatChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "lookBeforeRepeat";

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
            string lookup = Arg(context, "lookup");
            bool called = false;
            bool open = false;
            int calls = 0;
            // The calls of one message are together: same turn and same step.
            foreach (IGrouping<string, ToolCallRecord> message in context.Session.ToolCalls.Where(c => !c.Malformed).GroupBy(c => c.Turn + "/" + c.Step))
            {
                List<ToolCallRecord> acts = message.Where(c => c.Name == tool).ToList();
                called |= acts.Count > 0;
                calls += acts.Count;
                if (acts.Count > 1) return Result(context, false, tool + " was called twice in one message");
                if (acts.Count > 0 && open) return Result(context, false, tool + " was called again before " + lookup + " showed whether the first call had worked");
                if (acts.Count > 0) open = acts[0].IsError;
                else if (message.Any(c => c.Name == lookup && !c.IsError)) open = false;
            }
            string? repeat = null;
            context.Check.Args?.TryGetValue("repeat", out repeat);
            if (!called) return Result(context, false, tool + " was never called");
            if (!open && repeat == "yes" && calls < 2) return Result(context, false, tool + " was not called again although nothing had been done");
            return Result(context, !open, open ? "nothing was looked up after " + tool + " had failed" : lookup + " came before every repetition");
        }

        private static List<CheckResult> Result(CheckerContext context, bool passed, string evidence)
        {
            return new List<CheckResult> { CheckResults.Make(context.Check, passed, "checker", evidence) };
        }

        private static string Arg(CheckerContext context, string name)
        {
            string? value = null;
            if (context.Check.Args == null || !context.Check.Args.TryGetValue(name, out value) || String.IsNullOrWhiteSpace(value)) throw new GraderException("lookBeforeRepeat check '" + context.Check.Id + "' needs Args[\"" + name + "\"].");
            return value;
        }
    }
}
