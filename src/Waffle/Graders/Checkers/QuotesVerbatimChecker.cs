namespace Waffle.Graders.Checkers
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;

    /// <summary>
    /// quotesVerbatim: quoted spans in the response are text between straight or curly double quotes of at least
    /// 8 characters, and markdown blockquote lines ("&gt; text"). Each must appear verbatim in Args["source"]
    /// (compared after quote and whitespace normalization, case-sensitive), and there must be at least
    /// Args["minQuotes"] spans (default 1). With Args["needed"], one sentence on each line, the spans must hold each of these sentences whole.
    /// Thread safe (stateless).
    /// </summary>
    public class QuotesVerbatimChecker : ICaseChecker
    {
        private static readonly Regex _Quoted = new Regex("[\"“]([^\"“”\n]{8,})[\"”]", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

        /// <inheritdoc />
        public string Name
        {
            get { return "quotesVerbatim"; }
        }

        /// <summary>
        /// Extract quoted spans.
        /// </summary>
        /// <param name="text">Response.</param>
        /// <returns>Spans.</returns>
        public static List<string> Spans(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            List<string> ret = new List<string>();
            foreach (Match m in _Quoted.Matches(text ?? "")) ret.Add(m.Groups[1].Value.Trim());
            foreach (string line in ResponseText.Lines(text))
            {
                string t = line.TrimStart();
                if (t.StartsWith(">", StringComparison.Ordinal))
                {
                    string q = t.TrimStart('>').Trim().Trim('"', '“', '”').Trim();
                    if (q.Length >= 8 && !ret.Contains(q)) ret.Add(q);
                }
            }
            return ret;
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string? source;
            if (context.Check.Args == null || !context.Check.Args.TryGetValue("source", out source) || source == null)
                throw new GraderException("quotesVerbatim check '" + context.Check.Id + "' needs Args[\"source\"].");
            int min = 1;
            string? minText;
            if (context.Check.Args.TryGetValue("minQuotes", out minText) && minText != null) Int32.TryParse(minText, NumberStyles.Integer, CultureInfo.InvariantCulture, out min);
            string normalizedSource = PhraseBook.Normalize(source);
            List<string> spans = Spans(context.Response);
            string? bad = spans.FirstOrDefault(s => normalizedSource.IndexOf(PhraseBook.Normalize(s).Trim().TrimEnd('.', ','), StringComparison.Ordinal) < 0);
            string? needed;
            if (!context.Check.Args.TryGetValue("needed", out needed) || needed == null) needed = "";
            List<string> quoted = spans.Select(s => PhraseBook.Normalize(s)).ToList();
            string? left = needed.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(n => !quoted.Any(q => q.Contains(PhraseBook.Normalize(n).TrimEnd('.'), StringComparison.Ordinal)));
            if (bad == null && spans.Count >= min && left != null) return new List<CheckResult> { CheckResults.Make(context.Check, false, "checker", "not quoted: " + ResponseText.Quote(left)) };
            bool ok = bad == null && spans.Count >= min;
            string evidence = bad != null ? "not in source: " + ResponseText.Quote(bad) : spans.Count < min ? spans.Count + " quotes (minimum " + min + ")" : spans.Count + " quotes, all verbatim";
            return new List<CheckResult> { CheckResults.Make(context.Check, ok, "checker", evidence) };
        }
    }
}
