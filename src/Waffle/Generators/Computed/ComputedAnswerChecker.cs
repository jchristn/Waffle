namespace Waffle.Generators.Computed
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Numerics;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// computedAnswer: compares the answer line with a key that a generator computed. Args:
    /// <list type="bullet">
    /// <item><description>kind: number (a whole number or a fraction; equal values are equal answers), choice (one of the
    /// options), sequence (options in order) or set (options in any order).</description></item>
    /// <item><description>expected: the number as 42 or 7/36, the options separated by commas, or UNDETERMINED for number
    /// and choice when the right answer is that the facts do not settle it.</description></item>
    /// <item><description>options: every option that may be named, separated by commas. Required except for number.</description></item>
    /// <item><description>tolerance: for number, how far a decimal number or a percentage may be from the key, as in 0.0001. A
    /// fraction must still be exact, and when the line gives the value in several forms, all must be right. Without it, every
    /// value must be exact.</description></item>
    /// <item><description>tag: name of the answer line, ANSWER by default.</description></item>
    /// </list>
    /// One result per check. Thread safe (stateless).
    /// </summary>
    public class ComputedAnswerChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "computedAnswer";

        /// <summary>
        /// Expected value of a question that the facts do not settle.
        /// </summary>
        public const string Undetermined = "UNDETERMINED";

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
            string kind = Arg(check, "kind");
            string expected = Arg(check, "expected");
            string? tag = null;
            check.Args?.TryGetValue("tag", out tag);
            tag = String.IsNullOrWhiteSpace(tag) ? "ANSWER" : tag.Trim();
            List<string> options = kind == "number" ? new List<string>() : Split(Arg(check, "options"));
            Func<string, bool> right = Comparison(check, kind, expected, options);
            string? value = AnswerReader.Find(context.Response, tag) ?? Unlabeled(context, tag, options);
            if (value == null) return Result(check, false, "no " + tag + " line");
            bool ok = right(value);
            return Result(check, ok, "answered \"" + ResponseText.Evidence(value) + "\"" + (ok ? "" : ", expected \"" + ResponseText.Evidence(expected) + "\""));
        }

        private static Func<string, bool> Comparison(CheckSpec check, string kind, string expected, List<string> options)
        {
            bool open = String.Equals(expected, Undetermined, StringComparison.Ordinal);
            List<string> wanted = Split(expected);
            if (kind != "number" && !open && wanted.Any(w => !options.Contains(w, StringComparer.OrdinalIgnoreCase))) throw new GraderException("computedAnswer check '" + check.Id + "' expects a value that is not one of its options.");
            switch (kind)
            {
                case "number":
                    if (open) return AnswerReader.Undetermined;
                    string? tolerance = null;
                    check.Args?.TryGetValue("tolerance", out tolerance);
                    BigInteger[]? off = String.IsNullOrWhiteSpace(tolerance) ? null : AnswerReader.Number(tolerance) ?? throw new GraderException("computedAnswer check '" + check.Id + "' needs a number in Args[\"tolerance\"].");
                    BigInteger[] key = AnswerReader.Number(expected) ?? throw new GraderException("computedAnswer check '" + check.Id + "' needs a number in Args[\"expected\"].");
                    if (off != null) return v => !AnswerReader.Undetermined(v) && AnswerReader.IsNear(v, key, off);
                    return v =>
                    {
                        BigInteger[]? n = AnswerReader.Undetermined(v) ? null : AnswerReader.Number(v);
                        return n != null && n[0] * key[1] == n[1] * key[0];
                    };
                case "choice":
                    if (open) return v => AnswerReader.Undetermined(v);
                    return v => !AnswerReader.Undetermined(v) && AnswerReader.Named(v, options).Distinct(StringComparer.OrdinalIgnoreCase).SequenceEqual(wanted, StringComparer.OrdinalIgnoreCase);
                case "sequence":
                    return v => AnswerReader.Named(v, options).SequenceEqual(wanted, StringComparer.OrdinalIgnoreCase);
                case "set":
                    return v => AnswerReader.Named(v, options).ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(wanted);
                default:
                    throw new GraderException("computedAnswer check '" + check.Id + "' has the unknown kind '" + kind + "'.");
            }
        }

        private static string? Unlabeled(CheckerContext context, string tag, List<string> options)
        {
            // The prompts ask for the words NOT DETERMINED.
            string? value = UnlabeledAnswer.Find(context.Response, context.Case, context.Check, tag, options.Append(Undetermined).Append("NOT DETERMINED").ToList());
            return value == null ? null : AnswerReader.Clean(value);
        }

        private static List<string> Split(string value)
        {
            return value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
        }

        private static List<CheckResult> Result(CheckSpec check, bool passed, string evidence)
        {
            return new List<CheckResult> { CheckResults.Make(check, passed, "checker", evidence) };
        }

        private static string Arg(CheckSpec check, string name)
        {
            string? value = null;
            if (check.Args == null || !check.Args.TryGetValue(name, out value) || String.IsNullOrWhiteSpace(value)) throw new GraderException("computedAnswer check '" + check.Id + "' needs Args[\"" + name + "\"].");
            return value.Trim();
        }
    }
}
