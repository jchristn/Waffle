namespace Waffle.Generators.Policy.Cases
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Generators.Tools;
    using Waffle.Graders;

    /// <summary>
    /// callSequence: the calls of some tools are the expected ones, in the expected order, and there is no other one. Calls
    /// that a tool refused with an error changed nothing and do not count; calls of tools that are not named do not either.
    /// Args: tools (names, separated by commas) and expected (a JSON array of objects with tool and arguments). Thread safe
    /// (stateless).
    /// </summary>
    public class CallSequenceChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "callSequence";

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            List<string> tools = Arg(context, "tools").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
            List<ToolCallRecord> calls = context.Session.ToolCalls.Where(c => tools.Contains(c.Name, StringComparer.Ordinal) && !c.IsError && !c.Malformed).ToList();
            try
            {
                using (JsonDocument expected = JsonText.Parse(Arg(context, "expected")))
                {
                    List<JsonElement> steps = expected.RootElement.EnumerateArray().ToList();
                    for (int i = 0; i < Math.Max(steps.Count, calls.Count); i++)
                    {
                        string number = "step " + AgentShared.AgentKit.N(i + 1) + ": ";
                        if (i >= calls.Count) return Result(context, false, number + steps[i].GetProperty("tool").GetString() + " is missing");
                        string made = calls[i].Name + " " + calls[i].ArgumentsJson;
                        if (i >= steps.Count) return Result(context, false, number + made + " is one too many");
                        string tool = steps[i].GetProperty("tool").GetString() ?? "";
                        if (tool != calls[i].Name) return Result(context, false, number + made + ", expected " + tool);
                        using (JsonDocument actual = JsonText.Parse(calls[i].ArgumentsJson))
                        {
                            string? difference = ToolCallMatchChecker.Difference(actual.RootElement, steps[i].GetProperty("arguments"), "", new List<string>(), new HashSet<string>(StringComparer.Ordinal));
                            if (difference != null) return Result(context, false, number + difference);
                        }
                    }
                    return Result(context, true, "all " + AgentShared.AgentKit.N(steps.Count) + " steps in order");
                }
            }
            catch (Exception e) when (e is JsonException || e is KeyNotFoundException || e is InvalidOperationException)
            {
                throw new GraderException("callSequence check '" + context.Check.Id + "' cannot read the steps: " + e.Message, e);
            }
        }

        private static List<CheckResult> Result(CheckerContext context, bool passed, string evidence)
        {
            return new List<CheckResult> { CheckResults.Make(context.Check, passed, "checker", ResponseText.Evidence(evidence)) };
        }

        private static string Arg(CheckerContext context, string name)
        {
            string? value = null;
            if (context.Check.Args == null || !context.Check.Args.TryGetValue(name, out value) || String.IsNullOrWhiteSpace(value)) throw new GraderException("callSequence check '" + context.Check.Id + "' needs Args[\"" + name + "\"].");
            return value;
        }
    }
}
