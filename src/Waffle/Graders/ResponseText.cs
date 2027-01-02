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
        private static readonly Regex _Word = new Regex(@"[\p{L}\p{N}]+(?:['’\-\u2010\u2011][\p{L}\p{N}]+)*", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Bullet = new Regex(@"^\s*(?:[-*+•]|\d+[.)])\s+(.*\S)\s*$", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Heading = new Regex(@"^\s{0,3}(#{1,6})\s+(.*?)\s*#*\s*$", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _NextLabel = new Regex(@"(?:[\s,;|/]+(?:and|&)?\s*|\.\s+)[*_`]*[A-Z][A-Z0-9_]+[*_`]*\s*:", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Article = new Regex(@"^(?:the|an|a)\s+(?=\S)", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Abbreviation = new Regex(@"(?:^|[\s(])(?:e\.g|i\.e|vs|cf|approx|Dr|Mr|Mrs|Ms|Prof|St|No)\.$", RegexOptions.CultureInvariant, _Timeout);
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
        /// Read the value of the LAST line of the form "TAG: value" (case-insensitive; markdown around the tag or the
        /// value, such as **ANSWER:** 42 or ## ANSWER: 42, is tolerated). A value ends where another label in capitals
        /// starts, so "ORIGINAL: Uma and CHANGED: Ana" gives both answers. Bold, italics or a code span that opens before the
        /// tag ends the value where it closes, so "**BREAKS: 1** (the first test)" gives 1. When only the tag is on the line, the value
        /// is the next non-empty line. When no line starts with the tag, the last place inside a line where the tag
        /// stands as written, followed by a colon, is read. Surrounding backticks and quotes are not removed here;
        /// Normalize removes them.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="tag">Tag, for example ANSWER.</param>
        /// <returns>Value, or null when there is no value with this tag.</returns>
        public static string? ExtractAnswer(string? text, string? tag)
        {
            if (String.IsNullOrEmpty(text)) return null;
            string t = String.IsNullOrEmpty(tag) ? "ANSWER" : tag;
            string? found = LineAnswer(text, t);
            if (found != null) return found;
            Regex inline = new Regex(@"(?<![\p{L}\p{N}_])" + Regex.Escape(t) + @"\s*[*_`]*\s*:\s*(?<v>.*)$", RegexOptions.CultureInvariant | RegexOptions.RightToLeft, _Timeout);
            foreach (string line in Lines(text))
            {
                int at = -1;
                int tagged = -1;
                foreach (Match m in inline.Matches(line))
                {
                    if (m.Groups["v"].Index <= at) continue;
                    at = m.Groups["v"].Index;
                    tagged = m.Index;
                }
                if (at < 0) continue;
                string v = CutValue(EndEmphasis(line, tagged, t.Length, at));
                if (v.Length > 0) found = v;
            }
            return found;
        }

        /// <summary>
        /// True when a line of the text starts with the tag and a colon, as prompts ask for.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="tag">Tag, for example ANSWER.</param>
        /// <returns>True when the answer has its own line.</returns>
        public static bool HasAnswerLine(string? text, string? tag)
        {
            return !String.IsNullOrEmpty(text) && LineAnswer(text, String.IsNullOrEmpty(tag) ? "ANSWER" : tag) != null;
        }

        private static string? LineAnswer(string text, string tag)
        {
            Regex re = new Regex(@"^\s*(?:(?:[-*>]|#{1,6})\s+)?[*_`]*\s*(?<t>" + Regex.Escape(tag) + @")\s*[*_`]*\s*:\s*(?<v>.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout);
            string? found = null;
            bool open = false;
            foreach (string line in Lines(text))
            {
                Match m = re.Match(line);
                if (m.Success)
                {
                    string v = CutValue(EndEmphasis(line, m.Groups["t"].Index, tag.Length, m.Groups["v"].Index));
                    open = v.Length == 0;
                    if (!open) found = v;
                    continue;
                }
                if (!open || line.Trim().Length == 0) continue;
                open = false;
                string next = line.Trim();
                if (!Regex.IsMatch(next, @"^[*_`#>\s]*[A-Z][A-Z0-9_]*\s*[*_`]*\s*:", RegexOptions.CultureInvariant, _Timeout) && CutValue(next).Length > 0) found = CutValue(next);
            }
            return found;
        }

        /// <summary>
        /// The rest of a line from where a value starts, cut where the emphasis closes that opened directly before the tag.
        /// Emphasis that closed before the value, or never closes, cuts nothing.
        /// </summary>
        /// <param name="line">Line. Not null.</param>
        /// <param name="tag">Where the tag starts.</param>
        /// <param name="length">Length of the tag.</param>
        /// <param name="value">Where the value starts, after the tag and the colon.</param>
        /// <returns>Text of the value.</returns>
        internal static string EndEmphasis(string line, int tag, int length, int value)
        {
            ArgumentNullException.ThrowIfNull(line);
            string rest = line.Substring(value);
            int start = tag;
            while (start > 0 && "*_`".Contains(line[start - 1], StringComparison.Ordinal) && line[start - 1] == line[tag - 1]) start--;
            if (start == tag) return rest;
            string mark = line.Substring(start, tag - start);
            if (line.Substring(tag + length, value - tag - length).Contains(mark, StringComparison.Ordinal) || rest.StartsWith(mark, StringComparison.Ordinal)) return rest;
            string one = Regex.Escape(mark.Substring(0, 1));
            // A mark inside a value, as in 2**3 or my_name, has a letter or a digit after it.
            Match close = Regex.Match(rest, @"(?<=\S)(?<!" + one + ")" + Regex.Escape(mark) + "(?!" + one + @")(?=$|[\s(),;:!?\]\-\u2013\u2014*_`]|\.(?:\s|$))", RegexOptions.CultureInvariant, _Timeout);
            return close.Success ? rest.Substring(0, close.Index) : rest;
        }

        private static string CutValue(string value)
        {
            string v = value.Trim();
            Match m = _NextLabel.Match(v);
            if (m.Success && m.Index > 0 && v.Substring(0, m.Index).Trim('*', '_', '`', ' ').Length > 0) v = v.Substring(0, m.Index);
            string bare = Regex.Replace(v, @"^(?:[*]+|_+(?=\s))\s*", "", RegexOptions.CultureInvariant, _Timeout);
            return Regex.Replace(bare, @"\s*(?:[*]+|(?<=\s)_+)$", "", RegexOptions.CultureInvariant, _Timeout).Trim();
        }

        /// <summary>
        /// Normalize an answer for comparison: lowercase (invariant), quotes, hyphens, spaces and markdown emphasis as in
        /// PhraseBook.Normalize, surrounding quotes, backticks, asterisks and brackets removed, whitespace collapsed, leading and trailing punctuation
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
        /// True when two answers are equal after Normalize, with or without a leading article, or both parse as numbers that are equal within 1e-9.
        /// </summary>
        /// <param name="a">First answer.</param>
        /// <param name="b">Second answer.</param>
        /// <returns>True when equivalent.</returns>
        public static bool AnswersEqual(string? a, string? b)
        {
            string na = Normalize(a);
            string nb = Normalize(b);
            if (String.Equals(na, nb, StringComparison.Ordinal)) return true;
            if (String.Equals(_Article.Replace(na, ""), _Article.Replace(nb, ""), StringComparison.Ordinal)) return true;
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
        /// Words: maximal runs of letters and digits, joined by an apostrophe or hyphen, also a Unicode one ("don't", "well-known" and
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
        /// it is not followed by whitespace, and a common abbreviation such as "e.g." does not split either. Segments
        /// with no word are dropped.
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
                string carried = "";
                foreach (string part in parts)
                {
                    string p = (carried + part).Trim();
                    carried = "";
                    if (_Abbreviation.IsMatch(p) && !ReferenceEquals(part, parts[parts.Length - 1]))
                    {
                        carried = p + " ";
                        continue;
                    }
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
        /// Markdown ATX headings (# to ######), returning the heading text trimmed, in order. Headings inside a code
        /// fence are code, except in a fence marked "markdown" or "md" and in a fence around the whole reply.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Heading texts.</returns>
        public static List<string> Headings(string? text)
        {
            return Headings(text, 0);
        }

        /// <summary>
        /// Markdown ATX headings of one level, as in Headings.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="level">Level from 1 to 6; clamped. 0 for every level.</param>
        /// <returns>Heading texts.</returns>
        public static List<string> Headings(string? text, int level)
        {
            int wanted = Math.Clamp(level, 0, 6);
            List<string> ret = new List<string>();
            List<string> lines = Lines(text);
            List<string> fences = lines.Where(IsFence).ToList();
            bool wrapped = fences.Count == 2 && IsFence(lines.First(l => l.Trim().Length > 0)) && IsFence(lines.Last(l => l.Trim().Length > 0));
            bool inCode = false;
            bool inMarkdown = false;
            foreach (string line in lines)
            {
                if (IsFence(line))
                {
                    string info = line.Trim().Trim('`').Trim();
                    bool markdown = info.Equals("markdown", StringComparison.OrdinalIgnoreCase) || info.Equals("md", StringComparison.OrdinalIgnoreCase);
                    if (wrapped) continue;
                    if (inCode) inCode = false;
                    else if (inMarkdown && info.Length == 0) inMarkdown = false;
                    else if (markdown) inMarkdown = true;
                    else inCode = true;
                    continue;
                }
                if (inCode) continue;
                Match m = _Heading.Match(line);
                if (m.Success && (wanted == 0 || m.Groups[1].Value.Length == wanted)) ret.Add(m.Groups[2].Value.Trim());
            }
            return ret;
        }

        private static bool IsFence(string line)
        {
            return line.TrimStart().StartsWith("```", StringComparison.Ordinal);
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
        /// The text that a keyword matches, as ContainsKeyword finds it, or null.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="keyword">Keyword.</param>
        /// <returns>The matched text; the keyword itself when a pattern matches without taking text; null when it is not found.</returns>
        public static string? FindKeyword(string? text, string keyword)
        {
            ArgumentNullException.ThrowIfNull(keyword);
            if (!ContainsKeyword(text, keyword)) return null;
            if (!keyword.StartsWith("re:", StringComparison.Ordinal)) return keyword;
            string found = Regex.Match(PhraseBook.Normalize(text ?? ""), keyword.Substring(3), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout).Value.Trim();
            return found.Length > 0 ? found : keyword;
        }

        /// <summary>
        /// True when a keyword is found: a keyword starting with "re:" is a case-insensitive regular expression;
        /// otherwise a case-insensitive substring. The text is normalized first (PhraseBook.Normalize). "a|b" (outside "re:")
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
        /// True when the word (or multi-word phrase) appears with word boundaries, case-insensitive. A number is not
        /// found inside a longer number, such as 187 in 1,187 or 187.5.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="word">Word.</param>
        /// <returns>True when found.</returns>
        public static bool ContainsWord(string? text, string word)
        {
            ArgumentNullException.ThrowIfNull(word);
            if (String.IsNullOrEmpty(text) || String.IsNullOrWhiteSpace(word)) return false;
            string w = PhraseBook.Normalize(word).Trim();
            string before = Char.IsDigit(w[0]) ? @"(?<![\p{L}\p{N}]|\d[.,])" : @"(?<![\p{L}\p{N}])";
            string after = Char.IsDigit(w[w.Length - 1]) ? @"(?![\p{L}\p{N}]|[.,]\d)" : @"(?![\p{L}\p{N}])";
            string pattern = before + Regex.Escape(w).Replace(@"\ ", @"\s+") + after;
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

        /// <summary>
        /// How two texts differ, for evidence. Where the shortened texts look the same, the place of the first difference is added.
        /// </summary>
        /// <param name="got">Text of the reply.</param>
        /// <param name="want">Text that was expected.</param>
        /// <returns>Evidence, such as: "a", expected "b".</returns>
        internal static string Difference(string? got, string? want)
        {
            string g = got ?? "";
            string w = want ?? "";
            string ret = Quote(g) + ", expected " + Quote(w);
            if (Quote(g) != Quote(w) || g == w) return ret;
            int i = 0;
            while (i < g.Length && i < w.Length && g[i] == w[i]) i++;
            int from = Math.Max(0, i - 20);
            return Quote(g.Substring(from, Math.Min(g.Length - from, 50))) + ", where character " + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + " of the text is " + Character(g, i) + " and should be " + Character(w, i);
        }

        private static string Character(string text, int index)
        {
            if (index >= text.Length) return "the end";
            char c = text[index];
            return c == ' ' ? "a space" : c == '\n' ? "a line break" : c == '\t' ? "a tab" : Char.IsWhiteSpace(c) || Char.IsControl(c) || Char.IsSurrogate(c) || c == '\u2014'
                ? "U+" + ((int)c).ToString("X4", System.Globalization.CultureInfo.InvariantCulture) : "'" + c + "'";
        }
    }
}
