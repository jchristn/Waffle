namespace Waffle.Generators.Code.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// mutantTests: the reply holds tests of a function, one call per line, such as climb([1, 2]) == [1, 2]. They run in the
    /// interpreter for scripts. Args: function (its name), solution (the right function), mutants (a JSON array of wrong
    /// ones) and limit (the most tests allowed, 1 to 100). Results: &lt;id&gt; passes when there are no more tests than
    /// allowed, all of them hold for the right function, and at least one fails for every mutant, and an informational
    /// &lt;id&gt;.holds when the tests hold for the right function. Thread safe (stateless).
    /// </summary>
    public class MutantTestsChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "mutantTests";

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
            string function = Arg(check, "function");
            string solution = Arg(check, "solution");
            int limit;
            if (!Int32.TryParse(Arg(check, "limit"), NumberStyles.None, CultureInfo.InvariantCulture, out limit) || limit < 1 || limit > 100) throw new GraderException("mutantTests check '" + check.Id + "' needs a limit from 1 to 100.");
            List<string> mutants;
            try
            {
                mutants = JsonDocument.Parse(Arg(check, "mutants")).RootElement.EnumerateArray().Select(m => m.GetString() ?? "").ToList();
            }
            catch (Exception e) when (e is JsonException || e is InvalidOperationException)
            {
                throw new GraderException("mutantTests check '" + check.Id + "' has invalid mutants: " + e.Message, e);
            }
            if (mutants.Count < 1) throw new GraderException("mutantTests check '" + check.Id + "' needs at least one mutant.");

            List<string> tests = WrittenTests.Read(context.Response, function);
            if (tests.Count < 1) return Results(check, false, false, "no line that calls " + function);
            // The limit comes before any run, so that a reply cannot make the grading long.
            if (tests.Count > limit) return Results(check, false, false, tests.Count + " tests, at most " + limit + " allowed");
            foreach (string test in tests)
            {
                string? problem = WrittenTests.Single(test, function) ? WrittenTests.Run(solution, test) : "must call " + function + " exactly once";
                if (problem != null) return Results(check, false, false, test + ": " + problem + (problem == "does not hold" ? " for the right function" : ""));
            }
            int caught = mutants.Count(m => tests.Any(t => WrittenTests.Run(m, t) != null));
            return Results(check, true, caught == mutants.Count, tests.Count + " tests hold and catch " + caught + " of " + mutants.Count + " wrong versions");
        }

        private static List<CheckResult> Results(CheckSpec check, bool holds, bool passed, string evidence)
        {
            CheckResult valid = CheckResults.Make(check, check.Id + ".holds", holds, "checker", ResponseText.Evidence(evidence));
            valid.Required = false;
            return new List<CheckResult> { CheckResults.Make(check, passed, "checker", ResponseText.Evidence(evidence)), valid };
        }

        private static string Arg(CheckSpec check, string name)
        {
            string? value = null;
            if (check.Args == null || !check.Args.TryGetValue(name, out value) || String.IsNullOrWhiteSpace(value)) throw new GraderException("mutantTests check '" + check.Id + "' needs Args[\"" + name + "\"].");
            return value;
        }
    }
}
