namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Generators.AgentShared;
    using Waffle.Graders;

    /// <summary>
    /// specMet: the reply gives a size for every pool, and the sizes meet every rule. Args: "pools", the names, one per line, and "rules", one per
    /// line. The last size that the reply gives for a pool counts, as <c>import: 6</c>, in a table or as <c>import pool = 6 workers</c>. Every solution passes,
    /// whatever else the reply says. Thread safe (stateless).
    /// </summary>
    public class SpecMetChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "specMet";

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
            ProseArgs.Need(context, "pools");
            ProseArgs.Need(context, "rules");
            List<string> pools = ProseArgs.Lines(context, "pools");
            List<PoolRule> rules = ProseArgs.Lines(context, "rules").Select(PoolRule.Parse).ToList();
            string text = ClaimReader.Plain(context.Response);
            // The lines that were asked for count, and not a sum or another choice that the working mentions.
            Dictionary<string, int> sizes = Sizes(text, pools, true);
            if (sizes.Count < pools.Count) sizes = Sizes(text, pools, false);
            string? without = pools.FirstOrDefault(p => !sizes.ContainsKey(p));
            if (without != null) return ProseArgs.Result(context, false, "no size for " + without);
            PoolRule? broken = rules.FirstOrDefault(r => !r.Holds(sizes));
            string given = String.Join(", ", sizes.Select(s => s.Key + " " + s.Value.ToString(CultureInfo.InvariantCulture)));
            return ProseArgs.Result(context, broken == null, broken == null ? "meets every rule: " + given : given + " breaks: " + broken.Sentence(pools.Count));
        }

        // The last size of each pool, on lines of its own or anywhere.
        private static Dictionary<string, int> Sizes(string text, List<string> pools, bool lines)
        {
            Dictionary<string, int> ret = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string pool in pools)
            {
                string size = Regex.Escape(pool) + @"(?:[ \t]+(?:pool|workers?))*[ \t""']*(?:[:=|]|->|\bhas\b|\bgets\b)[ \t""']*(\d{1,6})(?![\d.]*\d)";
                Match last = Regex.Match(text, lines ? @"(?m)^[ \t]*(?:[-*+\u2022|][ \t]*|\d+[.)][ \t]+)?[""']?" + size + @"(?:[ \t]*workers?)?[ \t""'|.,;]*\r?$" : @"(?<![\p{L}\p{N}_-])" + size,
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.RightToLeft, _Timeout);
                if (last.Success) ret[pool] = Int32.Parse(last.Groups[1].Value, CultureInfo.InvariantCulture);
            }
            return ret;
        }
    }
}
