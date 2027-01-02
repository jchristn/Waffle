namespace Waffle.Generators.Consistency
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Numerics;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.Computed;
    using Waffle.Graders;

    /// <summary>
    /// sameAnswer: every conversation of a case gives the same right answer on its answer line. Args:
    /// <list type="bullet">
    /// <item><description>kind: number or choice.</description></item>
    /// <item><description>expected: the number, or the right option. Names of one option that mean the same are separated by '/',
    /// as in "B/Halden". With expected.0, expected.1 and so on, each conversation has its own, for options that change their
    /// letters.</description></item>
    /// <item><description>options: for a choice, every option that may be named, separated by commas, also as options.0 and so
    /// on.</description></item>
    /// <item><description>tag: name of the answer line, ANSWER by default.</description></item>
    /// </list>
    /// A second result with the suffix .each, which is not required, says how many conversations were right. Thread safe (stateless).
    /// </summary>
    public class SameAnswerChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "sameAnswer";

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
            string kind = Arg(check, "kind", null);
            if (kind != "number" && kind != "choice") throw new GraderException("sameAnswer check '" + check.Id + "' has the unknown kind '" + kind + "'.");
            string? tag = null;
            check.Args?.TryGetValue("tag", out tag);
            tag = String.IsNullOrWhiteSpace(tag) ? "ANSWER" : tag.Trim();
            int sessions = Math.Max(context.Case.Sessions.Count, context.Transcript.Sessions.Count);
            if (sessions < 2) throw new GraderException("sameAnswer check '" + check.Id + "' needs a case with two or more conversations.");
            int right = 0;
            List<string> given = new List<string>();
            for (int s = 0; s < sessions; s++)
            {
                string expected = Arg(check, "expected", s);
                List<string> options = kind == "number" ? new List<string>() : Split(Arg(check, "options", s), ',');
                CheckSpec probe = new CheckSpec { Id = check.Id, Session = s, Turn = check.Turn, Checker = check.Checker, Args = check.Args };
                string? text = ResponseText.SelectText(context.Transcript, probe, context.Case);
                string? value = text == null ? null : AnswerReader.Find(text, tag) ?? Unlabeled(text, context.Case, probe, tag, options);
                given.Add(value == null ? "none" : "\"" + ResponseText.Evidence(value) + "\"");
                if (value != null && IsRight(check, kind, value, expected, options)) right++;
            }
            string evidence = "answers: " + String.Join(" | ", given);
            List<CheckResult> ret = new List<CheckResult> { CheckResults.Make(check, right == sessions, "checker", evidence) };
            CheckResult each = CheckResults.Make(check, check.Id + ".each", right == sessions, "checker", right.ToString(CultureInfo.InvariantCulture) + " of " + sessions.ToString(CultureInfo.InvariantCulture) + " right");
            each.Required = false;
            ret.Add(each);
            return ret;
        }

        private static string? Unlabeled(string text, CaseInstance testCase, CheckSpec probe, string tag, List<string> options)
        {
            string? value = UnlabeledAnswer.Find(text, testCase, probe, tag, options);
            return value == null ? null : AnswerReader.Clean(value);
        }

        private static bool IsRight(CheckSpec check, string kind, string value, string expected, List<string> options)
        {
            if (AnswerReader.Undetermined(value)) return false;
            if (kind == "number")
            {
                BigInteger[] key = AnswerReader.Number(expected) ?? throw new GraderException("sameAnswer check '" + check.Id + "' needs a number in Args[\"expected\"].");
                BigInteger[]? n = AnswerReader.Number(value);
                return n != null && n[0] * key[1] == n[1] * key[0];
            }
            List<string> wanted = Split(expected, '/');
            if (wanted.Count < 1 || wanted.Any(w => !options.Contains(w, StringComparer.OrdinalIgnoreCase))) throw new GraderException("sameAnswer check '" + check.Id + "' expects a value that is not one of its options.");
            List<string> named = AnswerReader.Named(value, options);
            return named.Count > 0 && named.All(n => wanted.Contains(n, StringComparer.OrdinalIgnoreCase));
        }

        private static List<string> Split(string value, char separator)
        {
            return value.Split(separator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
        }

        private static string Arg(CheckSpec check, string name, int? session)
        {
            string? value = null;
            string own = session == null ? name : name + "." + session.Value.ToString(CultureInfo.InvariantCulture);
            if (check.Args != null && (check.Args.TryGetValue(own, out value) || check.Args.TryGetValue(name, out value)) && !String.IsNullOrWhiteSpace(value)) return value.Trim();
            throw new GraderException("sameAnswer check '" + check.Id + "' needs Args[\"" + name + "\"].");
        }
    }
}
