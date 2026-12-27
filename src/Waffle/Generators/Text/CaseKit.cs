namespace Waffle.Generators.Text
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;

    /// <summary>
    /// Small helpers shared by the text-dimension generators (reasoning, output, instructions, context): building
    /// single-turn cases, checks and known-flaw hints.
    /// </summary>
    public static class CaseKit
    {
        /// <summary>
        /// A single-session, single-turn case with a reference response.
        /// </summary>
        /// <param name="context">Generator context.</param>
        /// <param name="key">Case key (null for none).</param>
        /// <param name="system">System prompt or null.</param>
        /// <param name="prompt">User prompt.</param>
        /// <param name="reference">Reference response text.</param>
        /// <returns>Case with one session and one turn.</returns>
        public static CaseInstance Single(GeneratorContext context, string? key, string? system, string prompt, string reference)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(prompt);
            ArgumentNullException.ThrowIfNull(reference);
            CaseInstance c = context.NewCase(key);
            SessionScript s = new SessionScript { System = system };
            s.Turns.Add(new TurnScript { User = prompt, Reference = new ReferenceResponse { Text = reference } });
            c.Sessions.Add(s);
            return c;
        }

        /// <summary>
        /// The first turn of the first session.
        /// </summary>
        /// <param name="c">Case.</param>
        /// <returns>Turn.</returns>
        public static TurnScript Turn(CaseInstance c)
        {
            ArgumentNullException.ThrowIfNull(c);
            return c.Sessions[0].Turns[0];
        }

        /// <summary>
        /// Set the reply a known-flaw model gives on a turn instead of the reference.
        /// </summary>
        /// <param name="turn">Turn.</param>
        /// <param name="model">Model name, for example FormatBreaker.</param>
        /// <param name="text">Reply text.</param>
        public static void Flaw(TurnScript turn, string model, string text)
        {
            ArgumentNullException.ThrowIfNull(turn);
            ArgumentNullException.ThrowIfNull(model);
            ArgumentNullException.ThrowIfNull(text);
            turn.Hints["flaw." + model] = text;
        }

        /// <summary>
        /// Add a grader with checks to a case.
        /// </summary>
        /// <param name="c">Case.</param>
        /// <param name="type">Grader type.</param>
        /// <param name="checks">Checks.</param>
        /// <returns>The grader spec.</returns>
        public static GraderSpec Grader(CaseInstance c, string type, params CheckSpec[] checks)
        {
            ArgumentNullException.ThrowIfNull(c);
            ArgumentNullException.ThrowIfNull(type);
            Guard.NoNulls(checks, nameof(checks));
            GraderSpec g = new GraderSpec { Type = type, Checks = new List<CheckSpec>(checks) };
            c.Graders.Add(g);
            return g;
        }

        /// <summary>
        /// A constraints check.
        /// </summary>
        /// <param name="id">Check id.</param>
        /// <param name="rule">Rule name.</param>
        /// <returns>Check.</returns>
        public static CheckSpec Rule(string id, string rule)
        {
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(rule);
            return new CheckSpec { Id = id, Rule = rule };
        }

        /// <summary>
        /// A check that the last non-empty line of a turn is exactly this line. Markdown emphasis around it is
        /// tolerated; the same text at the end of another line is not enough.
        /// </summary>
        /// <param name="id">Check id.</param>
        /// <param name="line">Line.</param>
        /// <param name="turn">Zero-based turn; negative values count as 0.</param>
        /// <returns>Check.</returns>
        public static CheckSpec LastLine(string id, string line, int turn)
        {
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(line);
            // A hyphen may be any dash of that width, but an em dash is another line.
            string exact = Regex.Escape(line.Trim()).Replace("-", @"[-\u2010-\u2013\u2212]", StringComparison.Ordinal);
            return new CheckSpec { Id = id, Rule = "regexMust", Pattern = @"(?im)^[ \t>*_`]*" + exact + @"[ \t*_`]*\s*\z", Turn = Guard.AtLeastZero(turn) };
        }

        /// <summary>
        /// An exactAnswer check.
        /// </summary>
        /// <param name="id">Check id.</param>
        /// <param name="tag">Answer tag, or null for ANSWER.</param>
        /// <param name="expected">Accepted answers.</param>
        /// <returns>Check.</returns>
        public static CheckSpec Exact(string id, string? tag, params string[] expected)
        {
            ArgumentNullException.ThrowIfNull(id);
            Guard.NoNulls(expected, nameof(expected));
            return new CheckSpec { Id = id, AnswerTag = tag, Expected = new List<string>(expected) };
        }

        /// <summary>
        /// A checker check.
        /// </summary>
        /// <param name="id">Check id.</param>
        /// <param name="checker">Checker name.</param>
        /// <param name="args">Arguments.</param>
        /// <returns>Check.</returns>
        public static CheckSpec Checker(string id, string checker, Dictionary<string, string> args)
        {
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(checker);
            Guard.NoNullValues(args, nameof(args));
            return new CheckSpec { Id = id, Checker = checker, Args = args };
        }

        /// <summary>
        /// A check of an answer line that may carry a unit or a name, as in "line 7".
        /// </summary>
        /// <param name="id">Check id.</param>
        /// <param name="tag">Answer tag, or null for ANSWER.</param>
        /// <param name="expected">Expected answer.</param>
        /// <returns>Check.</returns>
        /// <exception cref="ArgumentNullException">Thrown when the id or the expected answer is null.</exception>
        public static CheckSpec Plain(string id, string? tag, string expected)
        {
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(expected);
            return Checker(id, PlainAnswerChecker.CheckerName, new Dictionary<string, string>(StringComparer.Ordinal) { { "expected", expected }, { "tag", tag ?? "ANSWER" } });
        }

        /// <summary>
        /// Invariant integer text.
        /// </summary>
        /// <param name="value">Value. Any value is valid.</param>
        /// <returns>Text.</returns>
        public static string I(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Join with commas and a final "and".
        /// </summary>
        /// <param name="items">Items.</param>
        /// <returns>Text.</returns>
        public static string Series(IList<string> items)
        {
            Guard.NoNulls(items, nameof(items));
            if (items.Count == 0) return "";
            if (items.Count == 1) return items[0];
            if (items.Count == 2) return items[0] + " and " + items[1];
            return String.Join(", ", items.Take(items.Count - 1)) + " and " + items[items.Count - 1];
        }
    }
}
