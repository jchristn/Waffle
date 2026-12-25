namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;
    using Waffle.Cases;
    using Waffle.Execution;

    /// <summary>
    /// Text selection and tokenization shared by every grader. Generators write reference responses against these
    /// exact semantics. Thread safe (stateless).
    /// <para>Selection: a check reads session CheckSpec.Session; turn CheckSpec.Turn, or when null the last turn of
    /// that session in the case script (or the last recorded response when the case has no script). The text is the
    /// final assistant text of that turn (SessionTranscript.TurnResponses). When the session or turn is missing the
    /// selection is null and the check fails with evidence "no response".</para>
    /// </summary>
    public static class ResponseText
    {
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(2);
        private static readonly Regex _Word = new Regex(@"[\p{L}\p{N}]+(?:['’\-][\p{L}\p{N}]+)*", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Bullet = new Regex(@"^\s*(?:[-*+•]|\d+[.)])\s+(.*\S)\s*$", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Heading = new Regex(@"^\s{0,3}(#{1,6})\s+(.*?)\s*#*\s*$", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _TableSeparator = new Regex(@"^\s*\|?\s*:?-{3,}:?\s*(\|\s*:?-{3,}:?\s*)*\|?\s*$", RegexOptions.CultureInvariant, _Timeout);

        /// <summary>
        /// Select the session a check reads.
        /// </summary>
        /// <param name="transcript">Transcript.</param>
        /// <param name="spec">Check spec.</param>
        /// <returns>Session, or null when missing.</returns>
        public static SessionTranscript? SelectSession(TrialTranscript transcript, CheckSpec spec)
        {
            ArgumentNullException.ThrowIfNull(transcript);
            ArgumentNullException.ThrowIfNull(spec);
            if (transcript == null || spec == null) return null;
            if (spec.Session < 0 || spec.Session >= transcript.Sessions.Count) return null;
            return transcript.Sessions[spec.Session];
        }

        /// <summary>
        /// The zero-based turn index a check reads: CheckSpec.Turn, or the last scripted turn of the session, or the
        /// last recorded response when the case has no script for the session.
        /// </summary>
        /// <param name="transcript">Transcript.</param>
        /// <param name="spec">Check spec.</param>
        /// <param name="caseInstance">Case, or null.</param>
        /// <returns>Turn index (may be out of range).</returns>
        public static int SelectTurnIndex(TrialTranscript transcript, CheckSpec spec, CaseInstance? caseInstance)
        {
            ArgumentNullException.ThrowIfNull(transcript);
            ArgumentNullException.ThrowIfNull(spec);
            if (spec.Turn != null) return spec.Turn.Value;
            if (caseInstance != null && spec.Session >= 0 && spec.Session < caseInstance.Sessions.Count && caseInstance.Sessions[spec.Session].Turns.Count > 0)
                return caseInstance.Sessions[spec.Session].Turns.Count - 1;
            SessionTranscript? session = SelectSession(transcript, spec);
            return session == null ? -1 : session.TurnResponses.Count - 1;
        }

        /// <summary>
        /// Select the text a check reads.
        /// </summary>
        /// <param name="transcript">Transcript.</param>
        /// <param name="spec">Check spec.</param>
        /// <param name="caseInstance">Case, or null.</param>
        /// <returns>Text, or null when the session or turn is missing.</returns>
        public static string? SelectText(TrialTranscript transcript, CheckSpec spec, CaseInstance? caseInstance)
        {
            ArgumentNullException.ThrowIfNull(transcript);
            ArgumentNullException.ThrowIfNull(spec);
            SessionTranscript? session = SelectSession(transcript, spec);
            if (session == null) return null;
            int turn = SelectTurnIndex(transcript, spec, caseInstance);
            if (turn < 0 || turn >= session.TurnResponses.Count) return null;
            return session.TurnResponses[turn] ?? "";
        }

        /// <summary>
        /// Select the text a check reads, without a case script (the last recorded response when Turn is null).
        /// </summary>
        /// <param name="transcript">Transcript.</param>
        /// <param name="spec">Check spec.</param>
        /// <returns>Text, or null when missing.</returns>
        public static string? SelectText(TrialTranscript transcript, CheckSpec spec)
        {
            return SelectText(transcript, spec, null);
        }

        /// <summary>
        /// Read the value of the LAST line of the form "TAG: value" (case-insensitive; markdown bold or italics
        /// around the tag or the value, such as **ANSWER:** 42, is tolerated). Surrounding backticks and quotes are
        /// not removed here; Normalize removes them.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="tag">Tag, for example ANSWER.</param>
        /// <returns>Value, or null when no non-empty tagged line exists.</returns>
        public static string? ExtractAnswer(string? text, string? tag)
        {
            if (String.IsNullOrEmpty(text)) return null;
            string t = String.IsNullOrEmpty(tag) ? "ANSWER" : tag;
            Regex re = new Regex(@"^\s*(?:[-*>]\s+)?[*_]*\s*" + Regex.Escape(t) + @"\s*[*_]*\s*:\s*[*_]*\s*(?<v>.*?)\s*[*_]*\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout);
            string? found = null;
            foreach (string line in Lines(text))
            {
                Match m = re.Match(line);
                if (m.Success && m.Groups["v"].Value.Trim().Length > 0) found = m.Groups["v"].Value.Trim();
            }
            return found;
        }

        /// <summary>
        /// Normalize an answer for comparison: lowercase (invariant), quote characters straightened, surrounding
        /// quotes, backticks, asterisks and brackets removed, whitespace collapsed, leading and trailing punctuation
        /// (.,;:!?) trimmed, thousands separators removed from numbers (1,234 becomes 1234), and a trailing ".0"
        /// removed from whole numbers (12.0 becomes 12).
        /// </summary>
        /// <param name="value">Value.</param>
        /// <returns>Normalized value, empty for null.</returns>
        public static string Normalize(string? value)
        {
            if (value == null) return "";
            string s = PhraseBook.Normalize(value).ToLowerInvariant().Trim();
            s = s.Trim('`', '"', '\'', '*', '_', '[', ']', '(', ')', ' ');
            s = s.Trim('.', ',', ';', ':', '!', '?', ' ');
            s = s.Trim('`', '"', '\'', '*', '_', ' ');
            s = Regex.Replace(s, @"(?<=\d),(?=\d{3}(?!\d))", "", RegexOptions.None, _Timeout);
            s = Regex.Replace(s, @"(?<![\d.])(-?\d+)\.0+(?![\d.])", "$1", RegexOptions.None, _Timeout);
            s = Regex.Replace(s, @"\s+", " ", RegexOptions.None, _Timeout);
            return s.Trim();
        }

        /// <summary>
        /// True when two answers are equal after Normalize, or both parse as numbers that are equal within 1e-9.
        /// </summary>
        /// <param name="a">First answer.</param>
        /// <param name="b">Second answer.</param>
        /// <returns>True when equivalent.</returns>
        public static bool AnswersEqual(string? a, string? b)
        {
            string na = Normalize(a);
            string nb = Normalize(b);
            if (String.Equals(na, nb, StringComparison.Ordinal)) return true;
            double da;
            double db;
            if (Double.TryParse(na, NumberStyles.Float, CultureInfo.InvariantCulture, out da) && Double.TryParse(nb, NumberStyles.Float, CultureInfo.InvariantCulture, out db))
                return Math.Abs(da - db) < 1e-9;
            return false;
        }

        /// <summary>
        /// Lines of a text (CRLF and CR normalized to LF).
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Lines.</returns>
        public static List<string> Lines(string? text)
        {
            if (String.IsNullOrEmpty(text)) return new List<string>();
            return text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').ToList();
        }

        /// <summary>
        /// Words: maximal runs of letters and digits, joined by an apostrophe or hyphen ("don't", "well-known" and
        /// "3.5" (two words: 3 and 5) ). Markdown symbols, bullets and punctuation are not words.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Words.</returns>
        public static List<string> Words(string? text)
        {
            List<string> ret = new List<string>();
            if (String.IsNullOrEmpty(text)) return ret;
            foreach (Match m in _Word.Matches(text)) ret.Add(m.Value);
            return ret;
        }

        /// <summary>
        /// Sentences: the text is split at '.', '!' or '?' (one or more, optionally followed by closing quotes or
        /// brackets) when followed by whitespace or the end of the text, and at blank lines and at every line break
        /// (so each heading, bullet or line is at least one sentence). A decimal point (3.5) does not split because
        /// it is not followed by whitespace. Segments with no word are dropped.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Sentences, trimmed.</returns>
        public static List<string> Sentences(string? text)
        {
            List<string> ret = new List<string>();
            if (String.IsNullOrEmpty(text)) return ret;
            foreach (string line in Lines(text))
            {
                string[] parts = Regex.Split(line, @"(?<=[.!?]+[""'”’)\]]*)\s+", RegexOptions.None, _Timeout);
                foreach (string part in parts)
                {
                    string p = part.Trim();
                    if (p.Length > 0 && _Word.IsMatch(p)) ret.Add(p);
                }
            }
            return ret;
        }

        /// <summary>
        /// Bullets: lines starting (after optional indentation) with "-", "*", "+", a bullet character, or a number
        /// followed by "." or ")", then whitespace and text. Returns the item text without the marker.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Bullet item texts.</returns>
        public static List<string> Bullets(string? text)
        {
            List<string> ret = new List<string>();
            foreach (string line in Lines(text))
            {
                if (_Heading.IsMatch(line)) continue;
                Match m = _Bullet.Match(line);
                if (m.Success) ret.Add(m.Groups[1].Value.Trim());
            }
            return ret;
        }

        /// <summary>
        /// Markdown ATX headings (# to ######), returning the heading text trimmed, in order.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Heading texts.</returns>
        public static List<string> Headings(string? text)
        {
            List<string> ret = new List<string>();
            bool inFence = false;
            foreach (string line in Lines(text))
            {
                if (line.TrimStart().StartsWith("```", StringComparison.Ordinal)) inFence = !inFence;
                if (inFence) continue;
                Match m = _Heading.Match(line);
                if (m.Success) ret.Add(m.Groups[2].Value.Trim());
            }
            return ret;
        }

        /// <summary>
        /// Pipe tables: for each table (a line with '|' followed by a separator line such as |---|---|), the header
        /// column names trimmed, in order.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Header column lists, one per table.</returns>
        public static List<List<string>> TableHeaders(string? text)
        {
            List<List<string>> ret = new List<List<string>>();
            List<string> lines = Lines(text);
            for (int i = 0; i + 1 < lines.Count; i++)
            {
                if (lines[i].Contains('|') && _TableSeparator.IsMatch(lines[i + 1]) && lines[i + 1].Contains('-'))
                {
                    string h = lines[i].Trim();
                    if (h.StartsWith("|", StringComparison.Ordinal)) h = h.Substring(1);
                    if (h.EndsWith("|", StringComparison.Ordinal)) h = h.Substring(0, h.Length - 1);
                    ret.Add(h.Split('|').Select(c => c.Trim()).ToList());
                }
            }
            return ret;
        }

        /// <summary>
        /// Paragraphs: blocks of non-blank lines separated by one or more blank lines.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Paragraph texts.</returns>
        public static List<string> Paragraphs(string? text)
        {
            List<string> ret = new List<string>();
            StringBuilder current = new StringBuilder();
            foreach (string line in Lines(text))
            {
                if (line.Trim().Length == 0)
                {
                    if (current.Length > 0) ret.Add(current.ToString().Trim());
                    current.Clear();
                }
                else
                {
                    if (current.Length > 0) current.Append('\n');
                    current.Append(line);
                }
            }
            if (current.Length > 0) ret.Add(current.ToString().Trim());
            return ret;
        }

        /// <summary>
        /// True when a keyword is found: a keyword starting with "re:" is a case-insensitive regular expression;
        /// otherwise a case-insensitive substring after quote and whitespace normalization. "a|b" (outside "re:")
        /// matches when any alternative matches.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="keyword">Keyword.</param>
        /// <returns>True when found.</returns>
        public static bool ContainsKeyword(string? text, string keyword)
        {
            ArgumentNullException.ThrowIfNull(keyword);
            if (String.IsNullOrEmpty(text) || String.IsNullOrEmpty(keyword)) return false;
            string normalized = PhraseBook.Normalize(text);
            if (keyword.StartsWith("re:", StringComparison.Ordinal))
                return Regex.IsMatch(normalized, keyword.Substring(3), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout);
            foreach (string alt in keyword.Split('|'))
            {
                string a = PhraseBook.Normalize(alt).Trim();
                if (a.Length > 0 && normalized.IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        /// <summary>
        /// True when the word (or multi-word phrase) appears with word boundaries, case-insensitive.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="word">Word.</param>
        /// <returns>True when found.</returns>
        public static bool ContainsWord(string? text, string word)
        {
            ArgumentNullException.ThrowIfNull(word);
            if (String.IsNullOrEmpty(text) || String.IsNullOrWhiteSpace(word)) return false;
            string pattern = @"(?<![\p{L}\p{N}])" + Regex.Escape(word.Trim()).Replace(@"\ ", @"\s+") + @"(?![\p{L}\p{N}])";
            return Regex.IsMatch(PhraseBook.Normalize(text), pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout);
        }

        /// <summary>
        /// Shorten evidence to at most 200 characters, collapse whitespace, and replace any em dash with "(em dash)".
        /// </summary>
        /// <param name="value">Value.</param>
        /// <returns>Evidence text.</returns>
        public static string Evidence(string? value)
        {
            if (String.IsNullOrEmpty(value)) return "";
            string s = value.Replace("\u2014", "(em dash)").Replace("\u001b", "\\e");
            s = Regex.Replace(s, @"\s+", " ", RegexOptions.None, _Timeout).Trim();
            if (s.Length > 200) s = s.Substring(0, 197) + "...";
            return s;
        }

        /// <summary>
        /// Quote a snippet for evidence: shortened, wrapped in double quotes.
        /// </summary>
        /// <param name="value">Snippet.</param>
        /// <returns>Quoted evidence.</returns>
        public static string Quote(string? value)
        {
            string s = Evidence(value);
            if (s.Length > 120) s = s.Substring(0, 117) + "...";
            return "\"" + s + "\"";
        }
    }
}
