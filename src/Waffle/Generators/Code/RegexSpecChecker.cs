namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// regexSpec: the response's answer line holds a regular expression (inside backticks when it has any); the
    /// pattern is compiled as ^(?:PATTERN)\z with .NET regular expressions, RegexOptions.CultureInvariant only
    /// (case-sensitive, backtracking engine, no other options) and a match timeout, then run against hidden
    /// strings. Nothing else is executed. Args: positives and negatives (newline-separated strings), optional tag
    /// (default ANSWER) and timeoutMs (default 100, per match). Results: &lt;id&gt;.compiles, &lt;id&gt;.positives
    /// (every positive matches) and &lt;id&gt;.negatives (no negative matches). A match that times out fails the
    /// result it belongs to and stops further matching, so a catastrophic pattern costs at most one timeout.
    /// </summary>
    public class RegexSpecChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "regexSpec";

        /// <summary>
        /// Default match timeout in milliseconds.
        /// </summary>
        public const int DefaultTimeoutMs = 100;

        private static readonly TimeSpan _LineTimeout = TimeSpan.FromSeconds(2);

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <summary>
        /// The pattern on the last answer line: the text between the first and last backtick when the value has
        /// two or more backticks, otherwise the whole value trimmed.
        /// </summary>
        /// <param name="response">Response text.</param>
        /// <param name="tag">Answer tag.</param>
        /// <returns>Pattern, or null when there is no answer line.</returns>
        public static string? ExtractPattern(string? response, string tag)
        {
            ArgumentNullException.ThrowIfNull(tag);
            if (String.IsNullOrEmpty(response)) return null;
            Regex line = new Regex(@"^\s*(?:[-*>]\s+)?[*_]*\s*" + Regex.Escape(tag) + @"\s*[*_]*\s*:\s*(?<v>.*?)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _LineTimeout);
            string? found = null;
            foreach (string l in ResponseText.Lines(response))
            {
                Match m = line.Match(l);
                if (m.Success && m.Groups["v"].Value.Trim().Length > 0) found = m.Groups["v"].Value.Trim();
            }
            if (found == null) return null;
            int first = found.IndexOf('`');
            int last = found.LastIndexOf('`');
            if (first >= 0 && last > first)
            {
                string inner = found.Substring(first + 1, last - first - 1).Trim('`').Trim();
                return inner.Length > 0 ? inner : null;
            }
            return found;
        }

        /// <summary>
        /// Compile a pattern the way the checker tests it.
        /// </summary>
        /// <param name="pattern">Pattern.</param>
        /// <param name="timeout">Match timeout. Above zero and at most a day, or Regex.InfiniteMatchTimeout.</param>
        /// <param name="error">Parse error, or null.</param>
        /// <returns>Regex, or null when the pattern does not compile.</returns>
        public static Regex? Compile(string pattern, TimeSpan timeout, out string? error)
        {
            ArgumentNullException.ThrowIfNull(pattern);
            if (timeout != Regex.InfiniteMatchTimeout && (timeout <= TimeSpan.Zero || timeout > TimeSpan.FromDays(1))) throw new ArgumentOutOfRangeException(nameof(timeout), timeout, "The timeout must be above zero and at most a day.");
            error = null;
            try
            {
                return new Regex("^(?:" + pattern + @")\z", RegexOptions.CultureInvariant, timeout);
            }
            catch (ArgumentException e)
            {
                error = e.Message;
                return null;
            }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            Dictionary<string, string> args = context.Check.Args ?? throw new GraderException("regexSpec check '" + context.Check.Id + "' needs Args.");
            List<string> positives = Split(args, "positives", context.Check.Id);
            List<string> negatives = Split(args, "negatives", context.Check.Id);
            string? tag;
            if (!args.TryGetValue("tag", out tag) || String.IsNullOrEmpty(tag)) tag = "ANSWER";
            int timeoutMs = DefaultTimeoutMs;
            string? t;
            if (args.TryGetValue("timeoutMs", out t) && !String.IsNullOrEmpty(t)) timeoutMs = Int32.Parse(t, CultureInfo.InvariantCulture);
            string id = context.Check.Id;

            string? pattern = ExtractPattern(context.Response, tag);
            if (pattern == null) return All(context, id, "no " + tag + " line with a pattern");
            string? error;
            Regex? re = Compile(pattern, TimeSpan.FromMilliseconds(timeoutMs), out error);
            if (re == null) return All(context, id, "pattern does not compile: " + error);

            bool posTimedOut = false;
            List<string> missed = new List<string>();
            foreach (string p in positives)
            {
                bool? m = TryMatch(re, p);
                if (m == null)
                {
                    posTimedOut = true;
                    break;
                }
                if (!m.Value) missed.Add(p);
            }
            bool negTimedOut = false;
            List<string> caught = new List<string>();
            if (!posTimedOut)
            {
                foreach (string n in negatives)
                {
                    bool? m = TryMatch(re, n);
                    if (m == null)
                    {
                        negTimedOut = true;
                        break;
                    }
                    if (m.Value) caught.Add(n);
                }
            }
            string timeoutNote = "matching timed out after " + timeoutMs + " ms (catastrophic backtracking)";
            CheckResult compiles = CheckResults.Make(context.Check, id + ".compiles", true, "checker", "compiles: " + pattern);
            CheckResult pos = CheckResults.Make(context.Check, id + ".positives", !posTimedOut && missed.Count == 0, "checker",
                posTimedOut ? timeoutNote : missed.Count == 0 ? "all " + positives.Count + " positives match" : "does not match " + Describe(missed));
            CheckResult neg = CheckResults.Make(context.Check, id + ".negatives", !posTimedOut && !negTimedOut && caught.Count == 0, "checker",
                posTimedOut ? "not tested: " + timeoutNote : negTimedOut ? timeoutNote : caught.Count == 0 ? "none of " + negatives.Count + " negatives match" : "also matches " + Describe(caught));
            return new List<CheckResult> { compiles, pos, neg };
        }

        private static bool? TryMatch(Regex re, string s)
        {
            try
            {
                return re.IsMatch(s);
            }
            catch (RegexMatchTimeoutException)
            {
                return null;
            }
        }

        private static string Describe(List<string> items)
        {
            string first = "\"" + items[0] + "\"";
            return items.Count == 1 ? first : first + " and " + (items.Count - 1) + " more";
        }

        private static List<string> Split(Dictionary<string, string> args, string name, string id)
        {
            string? v;
            if (!args.TryGetValue(name, out v) || v == null) throw new GraderException("regexSpec check '" + id + "' needs Args[\"" + name + "\"].");
            return v.Split('\n').Where(s => s.Length > 0).ToList();
        }

        private static List<CheckResult> All(CheckerContext context, string id, string evidence)
        {
            return new List<CheckResult>
            {
                CheckResults.Make(context.Check, id + ".compiles", false, "checker", evidence),
                CheckResults.Make(context.Check, id + ".positives", false, "checker", evidence),
                CheckResults.Make(context.Check, id + ".negatives", false, "checker", evidence)
            };
        }
    }
}
