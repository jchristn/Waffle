namespace Waffle.Generators.Grounding.Stated
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// statedLines: the reply gives every line that the prompt asks for, with the right value. Args["fields"] has one line for each of them, as
    /// TAG|kind|expected|options. Kinds: number, name (one of the options), path, source (the number of a source, or any of several that are
    /// right) and verdict (YES, NO, TRUE or FALSE). The expected value NOT STATED of a number or a name passes for any wording that says so, and
    /// NONE does for a source. One required result for all lines together, and one for each line that is recorded only. Thread safe (stateless).
    /// </summary>
    public class StatedLinesChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "statedLines";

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
            if (context.Check.Args == null || !context.Check.Args.TryGetValue("fields", out text) || String.IsNullOrWhiteSpace(text)) throw new GraderException("statedLines check '" + context.Check.Id + "' needs Args[\"fields\"].");
            List<StatedField> fields = StatedField.Read(text, context.Check.Id);
            List<string> tags = fields.Select(f => f.Tag).ToList();
            List<CheckResult> parts = new List<CheckResult>();
            List<string> wrong = new List<string>();
            foreach (StatedField f in fields)
            {
                string? value = StatedReader.Find(context.Response, f.Tag, tags) ?? (fields.Count > 1 ? null : Unlabeled(context, f));
                bool ok = value != null && StatedReader.IsRight(f, value);
                string evidence = value == null ? "no " + f.Tag + " line" : f.Tag + " says \"" + ResponseText.Evidence(value) + "\"" + (ok ? "" : ", expected \"" + ResponseText.Evidence(f.Expected) + "\"");
                if (!ok) wrong.Add(evidence);
                CheckResult r = CheckResults.Make(context.Check, context.Check.Id + "." + f.Tag.ToLowerInvariant().Replace(' ', '-'), ok, "checker", evidence);
                r.Required = false;
                parts.Add(r);
            }
            CheckResult all = CheckResults.Make(context.Check, wrong.Count < 1, "checker", wrong.Count < 1 ? "every line is right" : String.Join("; ", wrong.Take(5)));
            // With one line, its result is the whole result.
            return fields.Count < 2 ? new List<CheckResult> { all } : parts.Prepend(all).ToList();
        }

        private static string? Unlabeled(CheckerContext context, StatedField field)
        {
            string? value = UnlabeledAnswer.Find(context.Response, context.Case, context.Check, field.Tag, field.Options.Append(field.Expected).Append(StatedField.NotStated).ToList());
            return value == null ? null : Computed.AnswerReader.Clean(value);
        }
    }
}
