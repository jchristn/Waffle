namespace Waffle.Generators.Consistency
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.Computed;
    using Waffle.Graders;

    /// <summary>
    /// followsAnswer: the answer of a turn agrees with what the model itself answered in an earlier turn of the same conversation, whether or
    /// not that was right. Args:
    /// <list type="bullet">
    /// <item><description>turn: zero-based turn of the earlier answer.</description></item>
    /// <item><description>then: one line for each possible earlier answer, as in "Halden => YES": the later answer that agrees with
    /// it.</description></item>
    /// <item><description>options: every later answer that may be named, separated by commas.</description></item>
    /// </list>
    /// An earlier answer that is missing or names none of them fails. Thread safe (stateless).
    /// </summary>
    public class FollowsAnswerChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "followsAnswer";

        private const string _Arrow = "=>";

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
            int turn;
            if (!Int32.TryParse(Arg(check, "turn"), NumberStyles.None, CultureInfo.InvariantCulture, out turn)) throw new GraderException("followsAnswer check '" + check.Id + "' needs the number of a turn in Args[\"turn\"].");
            Dictionary<string, string> then = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in Arg(check, "then").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                string[] parts = line.Split(_Arrow, StringSplitOptions.TrimEntries);
                if (parts.Length != 2 || parts[0].Length < 1 || parts[1].Length < 1) throw new GraderException("followsAnswer check '" + check.Id + "' cannot read the line '" + line + "' of Args[\"then\"].");
                then[parts[0]] = parts[1];
            }
            List<string> options = Arg(check, "options").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();

            CheckSpec before = new CheckSpec { Id = check.Id, Session = check.Session, Turn = turn, Checker = check.Checker, Args = check.Args };
            string? first = One(context, before, ResponseText.SelectText(context.Transcript, before, context.Case), then.Keys.ToList());
            string? later = One(context, check, context.Response, options);
            bool passed = first != null && later != null && String.Equals(then[first], later, StringComparison.OrdinalIgnoreCase);
            string evidence = first == null ? "no clear answer in turn " + (turn + 1).ToString(CultureInfo.InvariantCulture)
                : later == null ? "no clear answer" : "answered " + later + " after " + first + (passed ? "" : ", which means " + then[first]);
            return new List<CheckResult> { CheckResults.Make(check, passed, "checker", evidence) };
        }

        // The one option that the answer line names, or null.
        private static string? One(CheckerContext context, CheckSpec check, string? text, List<string> options)
        {
            if (text == null) return null;
            string? value = AnswerReader.Find(text, "ANSWER") ?? UnlabeledAnswer.Find(text, context.Case, check, "ANSWER", options);
            if (value == null) return null;
            List<string> named = AnswerReader.Named(AnswerReader.Clean(value), options).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            return named.Count == 1 ? named[0] : null;
        }

        private static string Arg(CheckSpec check, string name)
        {
            string? value = null;
            if (check.Args == null || !check.Args.TryGetValue(name, out value) || String.IsNullOrWhiteSpace(value)) throw new GraderException("followsAnswer check '" + check.Id + "' needs Args[\"" + name + "\"].");
            return value.Trim();
        }
    }
}
