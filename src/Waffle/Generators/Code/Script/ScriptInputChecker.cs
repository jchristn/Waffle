namespace Waffle.Generators.Code.Script
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.Computed;
    using Waffle.Graders;

    /// <summary>
    /// scriptInput: the answer line gives a list of whole numbers for which a program of Waffle returns a wanted list. Any
    /// list that does so is right. Args: source, function, length, min, max (the allowed lists) and output (a JSON array).
    /// Without output, the answer line must hold the list in Args expected. Thread safe (stateless).
    /// </summary>
    public class ScriptInputChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "scriptInput";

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
            string? expected = null;
            bool plain = check.Args != null && check.Args.TryGetValue("expected", out expected);
            string? value = AnswerReader.Find(context.Response, "ANSWER");
            if (value == null && UnlabeledAnswer.Find(context.Response, context.Case, check, "ANSWER", null) is string unlabeled) value = AnswerReader.Clean(unlabeled);
            if (value == null) return Result(check, false, "no ANSWER line");
            // Some models copy the brackets of a placeholder: [<1>, <2>].
            List<object?>? list = Numbers(value.Replace("<", "", StringComparison.Ordinal).Replace(">", "", StringComparison.Ordinal));
            if (list == null) return Result(check, false, "answered \"" + ResponseText.Evidence(value) + "\", which is not one list of whole numbers");
            string given = ScriptValues.Text(list, true);
            if (plain)
            {
                bool same = ScriptValues.Same(ScriptHost.Arguments(expected!), list);
                return Result(check, same, "answered " + given + (same ? "" : ", expected " + expected));
            }
            int length = Whole(check, "length");
            int min = Whole(check, "min");
            int max = Whole(check, "max");
            if (list.Count != length || list.Any(v => (long)v! < min || (long)v! > max)) return Result(check, false, given + " is not a list of " + length + " numbers from " + min + " to " + max);
            try
            {
                object? output = ScriptHost.Call(ScriptParser.Parse(Arg(check, "source")), Arg(check, "function"), new List<object?> { list });
                bool right = ScriptValues.Matches(ScriptHost.Arguments(Arg(check, "output")), output);
                return Result(check, right, given + " gives " + ScriptValues.Text(output, true) + (right ? "" : ", expected " + Arg(check, "output")));
            }
            catch (ScriptException e)
            {
                return Result(check, false, given + ": " + e.Message);
            }
        }

        // The numbers of the last list in the value, or of a value without brackets.
        private static List<object?>? Numbers(string value)
        {
            Match m = Regex.Match(value, @"\[([^\[\]]*)\][^\[\]]*$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));
            string inside = (m.Success ? m.Groups[1].Value : value).Trim();
            List<object?> ret = new List<object?>();
            if (inside.Length < 1) return m.Success ? ret : null;
            foreach (string part in inside.TrimEnd(',').Split(','))
            {
                long n;
                if (!Int64.TryParse(part.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n)) return null;
                ret.Add(n);
            }
            return ret;
        }

        private static int Whole(CheckSpec check, string name)
        {
            int ret;
            if (!Int32.TryParse(Arg(check, name), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out ret)) throw new GraderException("scriptInput check '" + check.Id + "' needs a whole number in Args[\"" + name + "\"].");
            return ret;
        }

        private static List<CheckResult> Result(CheckSpec check, bool passed, string evidence)
        {
            return new List<CheckResult> { CheckResults.Make(check, passed, "checker", ResponseText.Evidence(evidence)) };
        }

        private static string Arg(CheckSpec check, string name)
        {
            string? value = null;
            if (check.Args == null || !check.Args.TryGetValue(name, out value) || String.IsNullOrWhiteSpace(value)) throw new GraderException("scriptInput check '" + check.Id + "' needs Args[\"" + name + "\"].");
            return value;
        }
    }
}
