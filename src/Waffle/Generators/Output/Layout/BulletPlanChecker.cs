namespace Waffle.Generators.Output.Layout
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// bulletPlan: a list with one level of bullets below its own. Args count: the number of bullets; words: the words of
    /// each bullet; optional order (alphabetical), subs (every:K:N for N bullets below every K-th one, or letter:X for as
    /// many as the first word of the bullet has the letter X, with at least two bullets that have some), subWords (the most words of a bullet below another), distinct
    /// (true: no two bullets, of both levels together, start with the same word) and loud (K: every K-th bullet ends in an
    /// exclamation mark and no other bullet does). Results: &lt;id&gt;.count, &lt;id&gt;.words and one for each optional
    /// argument. Thread safe (stateless).
    /// </summary>
    public class BulletPlanChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "bulletPlan";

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
            int count = LayoutText.Counts(context, "count")[0];
            int size = LayoutText.Counts(context, "words")[0];
            List<string> tops = new List<string>();
            List<List<string>> subs = new List<List<string>>();
            string? stray = null;
            int column = -1;
            foreach (string line in LayoutText.Lines(context.Response))
            {
                Match m = Regex.Match(line, @"^(\s*)(?:[-*+\u2022]|\d+[.)])\s+(\S.*)$", RegexOptions.CultureInvariant, LayoutText.Timeout);
                if (!m.Success)
                {
                    stray ??= "\"" + ResponseText.Evidence(line.Trim()) + "\" is not a bullet";
                    continue;
                }
                int indent = m.Groups[1].Value.Replace("\t", "    ", StringComparison.Ordinal).Length;
                string text = LayoutText.Plain(m.Groups[2].Value);
                if (column < 0) column = indent;
                if (indent > column && tops.Count > 0) subs[^1].Add(text);
                else
                {
                    tops.Add(text);
                    subs.Add(new List<string>());
                }
            }
            List<List<string>> words = tops.ConvertAll(LayoutText.Words);
            bool enough = tops.Count >= count && tops.Count > 0;
            List<CheckResult> ret = new List<CheckResult>();
            ret.Add(One(context, "count", stray ?? (tops.Count == count ? null : tops.Count + " bullets, expected " + count)));
            ret.Add(One(context, "words", Each(enough, tops.Count, i => words[i].Count == size ? null : "has " + words[i].Count + " words, expected " + size)));
            if (args.ContainsKey("order")) ret.Add(One(context, "order", Each(enough, tops.Count, i => i < 1 || String.Compare(String.Join(" ", words[i - 1]), String.Join(" ", words[i]), StringComparison.OrdinalIgnoreCase) <= 0 ? null : "comes before the one above it in the alphabet")));
            string? rule;
            if (args.TryGetValue("subs", out rule))
            {
                string[] parts = rule.Split(':');
                bool every = parts.Length == 3 && parts[0] == "every";
                int step = 0;
                int below = 0;
                if (!(every && Int32.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out step) && step > 0 && Int32.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out below)) && !(parts.Length == 2 && parts[0] == "letter" && parts[1].Length == 1))
                    throw new GraderException("bulletPlan check '" + context.Check.Id + "' has invalid Args[\"subs\"].");
                // A list without the letter would get around the rule.
                string? few = !every && enough && subs.Count(s => s.Count > 0) < 2 ? "fewer than two bullets have bullets below them" : null;
                ret.Add(One(context, "subs", few ?? Each(enough, tops.Count, i =>
                {
                    int wanted = every ? ((i + 1) % step == 0 ? below : 0) : words[i].Count < 1 ? 0 : words[i][0].Count(c => Char.ToLowerInvariant(c) == parts[1][0]);
                    return subs[i].Count == wanted ? null : "has " + subs[i].Count + " bullets below it, expected " + wanted;
                })));
                if (args.ContainsKey("subWords"))
                {
                    int most = LayoutText.Counts(context, "subWords")[0];
                    ret.Add(One(context, "subWords", Each(enough && subs.Any(s => s.Count > 0), tops.Count, i => subs[i].All(s => LayoutText.Words(s).Count is > 0 and int n && n <= most) ? null : "has a bullet below it with more than " + most + " words")));
                }
            }
            if (args.ContainsKey("distinct"))
            {
                List<string> firsts = words.Concat(subs.SelectMany(s => s).Select(LayoutText.Words)).Where(w => w.Count > 0).Select(w => w[0].ToLowerInvariant()).ToList();
                string? twice = firsts.GroupBy(f => f).Where(g => g.Count() > 1).Select(g => g.Key).FirstOrDefault();
                ret.Add(One(context, "distinct", !enough ? "bullets are missing" : twice == null ? null : "two bullets start with \"" + twice + "\""));
            }
            if (args.ContainsKey("loud"))
            {
                int step = Math.Max(1, LayoutText.Counts(context, "loud")[0]);
                ret.Add(One(context, "loud", Each(enough, tops.Count, i => tops[i].EndsWith('!') == ((i + 1) % step == 0) && subs[i].All(s => !s.EndsWith('!')) ? null : "has an exclamation mark in the wrong place, or none")));
            }
            return ret;
        }

        private static string? Each(bool enough, int count, Func<int, string?> problem)
        {
            if (!enough) return "bullets are missing";
            for (int i = 0; i < count; i++)
            {
                string? p = problem(i);
                if (p != null) return "bullet " + (i + 1).ToString(CultureInfo.InvariantCulture) + " " + p;
            }
            return null;
        }

        private static CheckResult One(CheckerContext context, string part, string? problem)
        {
            return CheckResults.Make(context.Check, context.Check.Id + "." + part, problem == null, "checker", problem ?? "as asked");
        }
    }
}
