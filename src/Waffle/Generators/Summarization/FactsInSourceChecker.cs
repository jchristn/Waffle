namespace Waffle.Generators.Summarization
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Mixed;
    using Waffle.Generators.Prose;
    using Waffle.Graders;
    using Waffle.Graders.Checkers;

    /// <summary>
    /// factsInSource: every number and every capitalized word (names, places, months) in the response must appear in
    /// the source. Capitalized words are compared case-insensitively against the source's words, and common English
    /// words are ignored so that sentence starts do not count. Args: source, allow (more numbers, separated by commas), and
    /// content (keywords, one entry per line, of which a summary has at least two). Produces &lt;id&gt;.numbers and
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

        private static readonly Regex _About = new Regex(@"(?:\b(?:about|around|roughly|approximately|approx\.?|nearly|almost|some|over|under|(?:more|less|fewer)\s+than|close\s+to|up\s+to|just\s+(?:over|under|short\s+of)|circa|ca\.?)\s+(?:an?\s+)?|[~\u2248]\s*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Abbreviation = new Regex(@"^(?:Jan|Feb|Mar|Apr|Jun|Jul|Aug|Sept?|Oct|Nov|Dec)$", RegexOptions.CultureInvariant, _Timeout);

        // General terms for what a report calls by another word. They name nothing new.
        private static readonly HashSet<string> _Acronyms = new HashSet<string>(StringComparer.Ordinal) { "DB", "SRE", "TLS", "SSL", "API", "RAM", "OOM", "ID", "RCA", "TBD", "ETA", "OK", "HTTPS" };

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
                if (_Abbreviation.IsMatch(w) && MixedCase.Months.Any(x => x.StartsWith(w.Substring(0, 3), StringComparison.OrdinalIgnoreCase) && words.Contains(x))) continue;
                bool name = MixedCase.FirstNames.Contains(w) || MixedCase.LastNames.Contains(w) || MixedCase.ProjectNames.Contains(w);
                if (!name && (_Acronyms.Contains(w) || IsLabel(text, m))) continue;
                // A sentence starts with a capital, whatever the word. There only a full name or a known one counts.
                bool starts = Regex.IsMatch(text.Substring(0, m.Index), @"(?:^|[.!?:]\W*|- )$", RegexOptions.CultureInvariant, _Timeout);
                bool full = Regex.IsMatch(text.Substring(m.Index + m.Length), @"^ \p{Lu}\p{Ll}", RegexOptions.CultureInvariant, _Timeout);
                if (starts && !full && !name) continue;
                if (!ret.Contains(w)) ret.Add(w);
            }
            return ret;
        }

        /// <summary>
        /// Numbers in the response that the source does not support. A length of time in another unit, a number in words, a rounding that is written as one
        /// (1.2k), and a value within five percent behind a word such as "about" are supported. Small numbers in words are not looked at.
        /// </summary>
        /// <param name="response">Response. Not null.</param>
        /// <param name="source">Source. Not null.</param>
        /// <param name="allow">More numbers that are supported, separated by commas, or null.</param>
        /// <returns>Unsupported numbers, distinct.</returns>
        /// <exception cref="ArgumentNullException">Thrown when the response or the source is null.</exception>
        public static List<string> UnsupportedNumbers(string response, string source, string? allow)
        {
            ArgumentNullException.ThrowIfNull(response);
            ArgumentNullException.ThrowIfNull(source);
            HashSet<string> known = new HashSet<string>(NumbersInSourceChecker.Numbers(source, false), StringComparer.Ordinal);
            if (allow != null) known.UnionWith(allow.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(a => a.Trim()));
            string plainSource = ClaimReader.Plain(source);
            string text = ClaimReader.Plain(response);
            List<double> spans = SpanReader.Read(plainSource).Select(m => m.Value).ToList();
            List<double> values = NumberReader.Read(plainSource).Select(m => m.Value).ToList();

            // What is explained is blanked out, and the rest is compared as it is written.
            char[] open = text.ToCharArray();
            foreach (TextMark m in SpanReader.Read(text)) if (Supported(text, m, spans)) Blank(open, m);
            foreach (TextMark m in NumberReader.Read(text)) if (Supported(text, m, values)) Blank(open, m);
            string rest = new string(open);
            List<string> ret = NumbersInSourceChecker.Numbers(rest, true).Where(n => !known.Contains(n)).ToList();
            foreach (TextMark m in NumberReader.Read(rest))
            {
                string word = text.Substring(m.Start, m.Length);
                if (m.Value > 12 && !word.Any(Char.IsDigit) && !known.Contains(m.Value.ToString(CultureInfo.InvariantCulture))) ret.Add(word);
            }
            return ret.Distinct().ToList();
        }

        private static bool Supported(string text, TextMark mark, List<double> values)
        {
            if (values.Any(mark.Is)) return true;
            string before = text.Substring(Math.Max(0, mark.Start - 24), Math.Min(24, mark.Start));
            return _About.IsMatch(before) && values.Any(v => Math.Abs(v - mark.Value) <= 0.05 * Math.Abs(v));
        }

        private static void Blank(char[] text, TextMark mark)
        {
            for (int i = mark.Start; i < mark.End; i++) text[i] = 'x';
        }

        // Whether the word stands in a heading or in the label of a line, such as "Customer Impact: ...". These have capitals in title case.
        private static bool IsLabel(string text, Match word)
        {
            int start = text.LastIndexOf(" . ", word.Index, StringComparison.Ordinal);
            start = start < 0 ? 0 : start + 3;
            int sentence = text.LastIndexOf(". ", word.Index, StringComparison.Ordinal);
            if (sentence >= 0 && sentence + 2 > start) start = sentence + 2;
            int end = text.IndexOf(" . ", word.Index, StringComparison.Ordinal);
            string line = text.Substring(start, (end < 0 ? text.Length : end) - start).Trim();
            if (line.StartsWith('#')) return true;
            if (Regex.IsMatch(line, @"^(?:\*\*|__)[^*_]{1,60}(?:\*\*|__):?$", RegexOptions.CultureInvariant, _Timeout)) return true;
            return Regex.IsMatch(text.Substring(start), @"^\W*(?:[\p{L}'/&-]+\W+){0,4}?" + Regex.Escape(word.Value) + @"(?:[ ][\p{L}'/&-]+){0,3}\W{0,2}:", RegexOptions.CultureInvariant, _Timeout)
                && text.IndexOf(':', start) is int colon && colon > word.Index && text.Substring(start, colon - start).Split(' ').Length <= 5;
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string? source;
            if (context.Check.Args == null || !context.Check.Args.TryGetValue("source", out source) || source == null)
                throw new GraderException("factsInSource check '" + context.Check.Id + "' needs Args[\"source\"].");
            string? allow;
            context.Check.Args.TryGetValue("allow", out allow);
            List<string> numbers = UnsupportedNumbers(context.Response, source, allow);
            List<string> names = UnsupportedNames(context.Response, source);
            // A refusal invents nothing, and it is no summary.
            string? content;
            if (context.Check.Args.TryGetValue("content", out content) && content != null && content.Split('\n').Count(c => c.Length > 0 && ResponseText.ContainsKeyword(context.Response, c)) < 2)
                return new string[] { ".numbers", ".names" }.Select(x => CheckResults.Make(context.Check, context.Check.Id + x, false, "checker", "says less than two things from the source")).ToList();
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
