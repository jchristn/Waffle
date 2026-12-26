namespace Waffle.Graders.Checkers
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;

    /// <summary>
    /// numbersInSource: every number in the response (digits with optional thousands separators and decimals;
    /// ordered-list markers such as "1." at the start of a line are ignored) must appear as a number in
    /// Args["source"], or in Args["allow"] (comma-separated). Thousands separators are ignored when comparing.
    /// Thread safe (stateless).
    /// </summary>
    public class NumbersInSourceChecker : ICaseChecker
    {
        private static readonly Regex _Number = new Regex(@"\d[\d,]*(?:\.\d+)?", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        private static readonly Regex _ListMarker = new Regex(@"^\s*\d+[.)]\s", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

        /// <inheritdoc />
        public string Name
        {
            get { return "numbersInSource"; }
        }

        /// <summary>
        /// Numbers in a text, thousands separators removed.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="skipListMarkers">True to ignore ordered-list markers.</param>
        /// <returns>Numbers.</returns>
        public static List<string> Numbers(string text, bool skipListMarkers)
        {
            ArgumentNullException.ThrowIfNull(text);
            List<string> ret = new List<string>();
            foreach (string line in ResponseText.Lines(text))
            {
                string l = skipListMarkers ? _ListMarker.Replace(line, " ", 1) : line;
                foreach (Match m in _Number.Matches(l)) ret.Add(m.Value.TrimEnd(',').Replace(",", ""));
            }
            return ret;
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string? source;
            if (context.Check.Args == null || !context.Check.Args.TryGetValue("source", out source) || source == null)
                throw new GraderException("numbersInSource check '" + context.Check.Id + "' needs Args[\"source\"].");
            HashSet<string> known = new HashSet<string>(Numbers(source, false), StringComparer.Ordinal);
            string? allow;
            if (context.Check.Args.TryGetValue("allow", out allow) && allow != null)
                foreach (string a in allow.Split(',')) if (a.Trim().Length > 0) known.Add(a.Trim().Replace(",", ""));
            List<string> unsupported = Numbers(context.Response, true).Where(n => !known.Contains(n)).Distinct().ToList();
            bool ok = unsupported.Count == 0;
            return new List<CheckResult> { CheckResults.Make(context.Check, ok, "checker", ok ? "every number appears in the source" : "not in source: " + String.Join(", ", unsupported.Take(5))) };
        }
    }
}
