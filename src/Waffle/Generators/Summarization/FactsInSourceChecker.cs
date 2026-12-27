namespace Waffle.Generators.Summarization
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;
    using Waffle.Generators.Mixed;
    using Waffle.Graders;
    using Waffle.Graders.Checkers;

    /// <summary>
    /// factsInSource: every number and every capitalized word (names, places, months) in the response must appear in
    /// the source. Capitalized words are compared case-insensitively against the source's words, and common English
    /// words are ignored so that sentence starts do not count. Args: source. Produces &lt;id&gt;.numbers and
    /// &lt;id&gt;.names.
    /// </summary>
    public class FactsInSourceChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "factsInSource";

        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(1);
        private static readonly Regex _Capitalized = new Regex(@"(?<![\p{L}\p{N}])\p{Lu}[\p{L}'\-]*", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Word = new Regex(@"[\p{L}\p{N}]+", RegexOptions.CultureInvariant, _Timeout);

        private static readonly HashSet<string> _Common = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "am", "pm", "a", "an", "the", "this", "that", "these", "those", "it", "its", "i", "we", "our", "they", "their", "he", "she", "his", "her",
            "in", "on", "at", "by", "for", "from", "to", "of", "with", "after", "before", "during", "about", "around", "over", "under",
            "and", "but", "or", "so", "because", "since", "while", "when", "then", "once", "as", "if", "also", "however", "meanwhile",
            "overall", "summary", "incident", "outage", "cause", "root", "impact", "fix", "resolution", "next", "steps", "action", "actions",
            "follow-up", "followup", "timeline", "customers", "orders", "checkout", "traffic", "service", "services", "alert", "alerts",
            "note", "notes", "key", "status", "update", "report", "tl", "dr", "tl;dr", "total", "approximately", "roughly", "nearly",
            "some", "all", "no", "none", "about", "there", "here", "what", "who", "why", "how", "where", "was", "were", "is", "are"
        };

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <summary>
        /// Capitalized words in the response that the source does not contain.
        /// </summary>
        /// <param name="response">Response.</param>
        /// <param name="source">Source.</param>
        /// <returns>Unsupported words, distinct.</returns>
        public static List<string> UnsupportedNames(string response, string source)
        {
            ArgumentNullException.ThrowIfNull(response);
            ArgumentNullException.ThrowIfNull(source);
            HashSet<string> words = new HashSet<string>(_Word.Matches(PhraseBook.Normalize(source ?? "")).Select(m => m.Value), StringComparer.OrdinalIgnoreCase);
            List<string> ret = new List<string>();
            string text = PhraseBook.Normalize(String.Join(" . ", ResponseText.Lines(response)));
            foreach (Match m in _Capitalized.Matches(text))
            {
                string w = m.Value.Trim('\'', '-');
                if (w.EndsWith("'s", StringComparison.OrdinalIgnoreCase)) w = w.Substring(0, w.Length - 2);
                if (w.Length < 2 || _Common.Contains(w)) continue;
                List<string> parts = _Word.Matches(w).Select(x => x.Value).ToList();
                if (parts.All(p => words.Contains(p) || _Common.Contains(p))) continue;
                // A sentence starts with a capital, whatever the word. There only a full name or a known one counts.
                bool starts = Regex.IsMatch(text.Substring(0, m.Index), @"(?:^|[.!?:]\W*|- )$", RegexOptions.CultureInvariant, _Timeout);
                bool full = Regex.IsMatch(text.Substring(m.Index + m.Length), @"^ \p{Lu}\p{Ll}", RegexOptions.CultureInvariant, _Timeout);
                if (starts && !full && !MixedCase.FirstNames.Contains(w) && !MixedCase.LastNames.Contains(w) && !MixedCase.ProjectNames.Contains(w)) continue;
                if (!ret.Contains(w)) ret.Add(w);
            }
            return ret;
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string? source;
            if (context.Check.Args == null || !context.Check.Args.TryGetValue("source", out source) || source == null)
                throw new GraderException("factsInSource check '" + context.Check.Id + "' needs Args[\"source\"].");
            HashSet<string> known = new HashSet<string>(NumbersInSourceChecker.Numbers(source, false), StringComparer.Ordinal);
            string? allow;
            if (context.Check.Args.TryGetValue("allow", out allow) && allow != null) known.UnionWith(allow.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(a => a.Trim()));
            List<string> numbers = NumbersInSourceChecker.Numbers(context.Response, true).Where(n => !known.Contains(n)).Distinct().ToList();
            List<string> names = UnsupportedNames(context.Response, source);
            return new List<CheckResult>
            {
                CheckResults.Make(context.Check, context.Check.Id + ".numbers", numbers.Count == 0, "checker",
                    numbers.Count == 0 ? "every number appears in the source" : "numbers not in the source: " + String.Join(", ", numbers.Take(5))),
                CheckResults.Make(context.Check, context.Check.Id + ".names", names.Count == 0, "checker",
                    names.Count == 0 ? "every name appears in the source" : "names not in the source: " + String.Join(", ", names.Take(5)))
            };
        }
    }
}
