namespace Waffle.Generators.Code.Steps
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// stepProgram: the response holds a program in a small step language, a JSON array of steps without loops, that
    /// Waffle runs over tables in memory under strict limits (StepLimits). It cannot reach files, processes or the
    /// network. Args: names (the names of the operations keep, derive, sort, take, group and join, separated by commas),
    /// start (table the program starts with), cases (JSON written by StepCaseFile; the first one is the example of the
    /// prompt). Results: &lt;id&gt;.parses (informational), &lt;id&gt;.example (right for the example) and
    /// &lt;id&gt;.hidden (right for all other cases). Thread safe (stateless).
    /// </summary>
    public class StepProgramChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "stepProgram";

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string id = context.Check.Id;
            string start = Arg(context.Check, "start");
            IReadOnlyDictionary<StepKindEnum, string> names = Names(context.Check);
            List<StepCase> cases;
            try
            {
                cases = StepCaseFile.Read(Arg(context.Check, "cases"));
            }
            catch (FormatException e)
            {
                throw new GraderException("stepProgram check '" + id + "': " + e.Message, e);
            }
            if (cases.Count < 2) throw new GraderException("stepProgram check '" + id + "' needs an example and at least one hidden case.");

            StepLimits limits = new StepLimits();
            List<StepInstruction> steps;
            try
            {
                string json = StepProgramReader.Find(context.Response) ?? throw new StepProgramException("no JSON array found");
                steps = StepProgramReader.Read(json, names, limits);
            }
            catch (StepProgramException e)
            {
                return new List<CheckResult>
                {
                    Parses(context.Check, false, e.Message),
                    CheckResults.Make(context.Check, id + ".example", false, "checker", "not run: " + e.Message),
                    CheckResults.Make(context.Check, id + ".hidden", false, "checker", "not run: " + e.Message)
                };
            }

            StepProgramRunner runner = new StepProgramRunner(limits);
            List<string?> problems = cases.Select(c => Problem(runner, steps, c, start)).ToList();
            List<string?> hidden = problems.Skip(1).ToList();
            int wrong = hidden.Count(p => p != null);
            return new List<CheckResult>
            {
                Parses(context.Check, true, steps.Count + " steps"),
                CheckResults.Make(context.Check, id + ".example", problems[0] == null, "checker", problems[0] ?? "right"),
                CheckResults.Make(context.Check, id + ".hidden", wrong < 1, "checker", wrong < 1 ? "right for all " + hidden.Count + " hidden cases" : "wrong for " + wrong + " of " + hidden.Count + " hidden cases; case " + (hidden.FindIndex(p => p != null) + 1) + ": " + hidden.First(p => p != null))
            };
        }

        private static string? Problem(StepProgramRunner runner, List<StepInstruction> steps, StepCase test, string start)
        {
            try
            {
                return test.Difference(runner.Run(steps, test.Tables, start));
            }
            catch (StepProgramException e)
            {
                return e.Message;
            }
        }

        private static CheckResult Parses(CheckSpec check, bool passed, string evidence)
        {
            // A program that cannot be read fails the other two as well, so this one carries no points of its own.
            CheckResult ret = CheckResults.Make(check, check.Id + ".parses", passed, "checker", evidence);
            ret.Required = false;
            return ret;
        }

        private static Dictionary<StepKindEnum, string> Names(CheckSpec check)
        {
            string[] names = Arg(check, "names").Split(',', StringSplitOptions.TrimEntries);
            StepKindEnum[] kinds = Enum.GetValues<StepKindEnum>();
            if (names.Length != kinds.Length || names.Any(n => n.Length < 1) || names.Distinct(StringComparer.Ordinal).Count() != kinds.Length) throw new GraderException("stepProgram check '" + check.Id + "' needs " + kinds.Length + " different names in Args[\"names\"].");
            return kinds.ToDictionary(k => k, k => names[(int)k]);
        }

        private static string Arg(CheckSpec check, string name)
        {
            string? value = null;
            if (check.Args == null || !check.Args.TryGetValue(name, out value) || String.IsNullOrEmpty(value)) throw new GraderException("stepProgram check '" + check.Id + "' needs Args[\"" + name + "\"].");
            return value;
        }
    }
}
