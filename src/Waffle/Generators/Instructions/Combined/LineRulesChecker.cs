namespace Waffle.Generators.Instructions.Combined
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// lineRules: the lines of the reply meet every rule of Args rules (one rule per line, see instructions.combined.lines
    /// in the documentation). Results: &lt;id&gt; passes when all rules hold, and an informational &lt;id&gt;.&lt;rule&gt;
    /// for each rule. Thread safe (stateless).
    /// </summary>
    public class LineRulesChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "lineRules";

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string? text = null;
            if (context.Check.Args == null || !context.Check.Args.TryGetValue("rules", out text) || String.IsNullOrWhiteSpace(text)) throw new GraderException("lineRules check '" + context.Check.Id + "' needs Args[\"rules\"].");
            List<string> lines = LineRules.Lines(context.Response);
            List<CheckResult> ret = new List<CheckResult>();
            List<string> broken = new List<string>();
            foreach (string rule in text.Split('\n'))
            {
                string? problem;
                try
                {
                    problem = lines.Count < 1 ? "the reply is empty" : LineRules.Problem(rule, lines);
                }
                catch (Exception e) when (e is FormatException || e is IndexOutOfRangeException)
                {
                    throw new GraderException("lineRules check '" + context.Check.Id + "' has the invalid rule '" + rule + "'.", e);
                }
                CheckResult one = CheckResults.Make(context.Check, context.Check.Id + "." + rule.Split('|')[0], problem == null, "checker", problem ?? "as asked");
                one.Required = false;
                ret.Add(one);
                if (problem != null) broken.Add(problem);
            }
            ret.Insert(0, CheckResults.Make(context.Check, broken.Count < 1, "checker", broken.Count < 1 ? "all " + ret.Count + " rules hold" : broken.Count + " of " + ret.Count + " rules broken: " + String.Join("; ", broken)));
            return ret;
        }
    }
}
