namespace Waffle.Generators.AgentShared
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// Checks that a reply speaks of something in the right connection: around one match of the regular expression Args["anchor"] it
    /// must mention every line of Args["groups"], where a line holds alternatives separated by '|', or "re:" and a regular expression. Args["window"] is
    /// how many characters around the match count, 250 unless given. What matches Args["ignore"] is taken out first.
    /// </summary>
    public class NearbyChecker : ICaseChecker
    {
        /// <summary>
        /// Name of the checker.
        /// </summary>
        public const string CheckerName = "nearby";

        private const int _DefaultWindow = 250;
        private const int _LargestWindow = 100000;
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(2);

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            Dictionary<string, string> args = context.Check.Args ?? new Dictionary<string, string>();
            string? anchor;
            if (!args.TryGetValue("anchor", out anchor) || String.IsNullOrEmpty(anchor)) throw new GraderException("nearby check '" + context.Check.Id + "' needs Args[\"anchor\"].");
            string? joined;
            args.TryGetValue("groups", out joined);
            List<string> groups = (joined ?? "").Split('\n').Where(g => g.Trim().Length > 0).ToList();
            if (groups.Count < 1) throw new GraderException("nearby check '" + context.Check.Id + "' needs Args[\"groups\"].");
            int window = _DefaultWindow;
            string? given;
            if (args.TryGetValue("window", out given) && !Int32.TryParse(given, NumberStyles.Integer, CultureInfo.InvariantCulture, out window))
                throw new GraderException("nearby check '" + context.Check.Id + "' has a window that is not a number.");
            window = Math.Clamp(window, 1, _LargestWindow);

            string text = PhraseBook.Normalize(ClaimReader.Plain(context.Response));
            string? ignore;
            if (args.TryGetValue("ignore", out ignore) && !String.IsNullOrEmpty(ignore)) text = Regex.Replace(text, ignore, " ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout);

            List<string>? missing = null;
            foreach (Match m in Regex.Matches(text, anchor, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout))
            {
                int start = Math.Max(0, m.Index - window);
                int end = Math.Min(text.Length, m.Index + m.Length + window);
                string around = text.Substring(start, end - start);
                List<string> absent = groups.Where(g => !ResponseText.ContainsKeyword(around, g)).ToList();
                if (absent.Count < 1) return new List<CheckResult> { CheckResults.Make(context.Check, true, "checker", "found " + ResponseText.Quote(m.Value) + " with what belongs to it") };
                if (missing == null || absent.Count < missing.Count) missing = absent;
            }
            string evidence = missing == null ? "the reply never says it" : "not mentioned with it: " + String.Join("; ", missing.Select(g => ResponseText.Quote(g)));
            return new List<CheckResult> { CheckResults.Make(context.Check, false, "checker", evidence) };
        }
    }
}
