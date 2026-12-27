namespace Waffle.Benchmarks.Text
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Splits text into sentences and words like NLTK 3.10 with its English Punkt model. The algorithm is by Kiss and Strunk (2006); this is a port of
    /// nltk/tokenize/punkt.py and destructive.py (Apache License 2.0). The model is downloaded, not part of Waffle. Thread safe after construction.
    /// </summary>
    internal sealed class PunktSplitter
    {
        private const int _BeginUpper = 2;
        private const int _MiddleUpper = 4;
        private const int _AnyUpper = 2 + 4 + 8;
        private const int _BeginLower = 16;
        private const int _AnyLower = 16 + 32 + 64;
        private const string _S = PythonText.Space;
        private const string _NonWord = @"(?:[)"";}\]\*:@'\({\[\u2018\u2019\u201c\u201d\xab\xbb?!])";
        private const string _MultiChar = @"(?:\-{2,}|\.{2,}|(?:\." + _S + @"){2,}\.)";
        private static readonly Regex _Words = PythonText.Pattern("(?:" + _MultiChar + @"|(?=[^\(""`{\[:;&\#\*@\)}\]\-,])" + PythonText.NonSpace + "+?(?=" + _S + "|$|" + _NonWord + "|" + _MultiChar
            + "|,(?=$|" + _S + "|" + _NonWord + "|" + _MultiChar + "))|" + PythonText.NonSpace + ")");
        private static readonly Regex _Context = PythonText.Pattern(@"[.?!](?=(?<after>" + _NonWord + "|" + _S + "+(?<next>" + PythonText.NonSpace + "+)))");
        private static readonly Regex _Realign = PythonText.Pattern(@"\A[""')\]}\u2018\u2019\u201c\u201d\xab\xbb]+?(?:" + _S + "+|(?=--)|$)", RegexOptions.Multiline);
        private static readonly KeyValuePair<Regex, string>[] _WordRules = WordRules();

        private readonly HashSet<string> _Abbreviations;
        private readonly HashSet<string> _Collocations;
        private readonly HashSet<string> _Starters;
        private readonly Dictionary<string, int> _Orthography = new Dictionary<string, int>(StringComparer.Ordinal);

        internal PunktSplitter(string abbreviations, string collocations, string starters, string orthography)
        {
            _Abbreviations = Lines(abbreviations).ToHashSet(StringComparer.Ordinal);
            _Collocations = Lines(collocations).ToHashSet(StringComparer.Ordinal);
            _Starters = Lines(starters).ToHashSet(StringComparer.Ordinal);
            foreach (string line in Lines(orthography))
            {
                int tab = line.IndexOf('\t', StringComparison.Ordinal);
                if (tab > 0) _Orthography[line.Substring(0, tab)] = Int32.Parse(line.AsSpan(tab + 1), NumberStyles.None, CultureInfo.InvariantCulture);
            }
        }

        internal List<string> Sentences(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            List<Range> spans = new List<Range>();
            int last = 0;
            foreach (KeyValuePair<Match, string> candidate in Candidates(text))
            {
                if (!HasBreak(candidate.Value)) continue;
                int end = candidate.Key.Index + candidate.Key.Length;
                spans.Add(new Range(last, end));
                Group next = candidate.Key.Groups["next"];
                last = next.Success ? next.Index : end;
            }
            spans.Add(new Range(last, PythonText.StripEnd(text).Length));
            return Realigned(text, spans);
        }

        internal List<string> Words(string text)
        {
            List<string> ret = new List<string>();
            foreach (string sentence in Sentences(text))
            {
                string s = sentence;
                foreach (KeyValuePair<Regex, string> rule in _WordRules) s = rule.Key.Replace(s, rule.Value);
                int start = -1;
                for (int i = 0; i <= s.Length; i++)
                {
                    bool space = i == s.Length || PythonText.IsSpace(s[i]);
                    if (!space && start < 0) start = i;
                    if (!space || start < 0) continue;
                    ret.Add(s.Substring(start, i - start));
                    start = -1;
                }
            }
            return ret;
        }

        private static IEnumerable<string> Lines(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            return text.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0);
        }

        private static string Slice(string text, int start, int end)
        {
            return start >= end ? "" : text.Substring(start, end - start);
        }

        // The places where a sentence may end, each with the word before it and what follows.
        private static IEnumerable<KeyValuePair<Match, string>> Candidates(string text)
        {
            int start = 0;
            int stop = 0;
            Match? previous = null;
            foreach (Match match in _Context.Matches(text))
            {
                int space = Slice(text, stop, match.Index).LastIndexOfAny(new char[] { ' ', '\t', '\n', '\r', '\v', '\f' });
                int word = space > 0 ? stop + space + 1 : start;
                if (previous != null && stop <= word) yield return new KeyValuePair<Match, string>(previous, Slice(text, start, stop) + previous.Value + previous.Groups["after"].Value);
                previous = match;
                start = word;
                stop = match.Index;
            }
            if (previous != null) yield return new KeyValuePair<Match, string>(previous, Slice(text, start, stop) + previous.Value + previous.Groups["after"].Value);
        }

        private static List<string> Realigned(string text, List<Range> spans)
        {
            List<string> ret = new List<string>();
            int moved = 0;
            for (int i = 0; i < spans.Count; i++)
            {
                int start = spans[i].Start.Value + moved;
                string first = Slice(text, start, spans[i].End.Value);
                if (i == spans.Count - 1)
                {
                    if (first.Length > 0) ret.Add(first);
                    break;
                }
                int next = spans[i + 1].Start.Value;
                Match m = _Realign.Match(Slice(text, next, spans[i + 1].End.Value));
                if (m.Success)
                {
                    ret.Add(Slice(text, start, next + PythonText.StripEnd(m.Value).Length));
                    moved = m.Length;
                    continue;
                }
                moved = 0;
                if (first.Length > 0) ret.Add(first);
            }
            return ret;
        }

        private bool HasBreak(string context)
        {
            List<PunktToken> tokens = context.Split('\n').Where(l => PythonText.Strip(l).Length > 0).SelectMany(l => _Words.Matches(l).Select(m => new PunktToken(m.Value))).ToList();
            foreach (PunktToken t in tokens) MarkAlone(t);
            // The last word has nothing after it, so it never counts.
            for (int i = 0; i + 1 < tokens.Count; i++)
            {
                MarkInContext(tokens[i], tokens[i + 1]);
                if (tokens[i].SentenceBreak) return true;
            }
            return false;
        }

        private void MarkAlone(PunktToken t)
        {
            if (t.Text == "." || t.Text == "?" || t.Text == "!") t.SentenceBreak = true;
            else if (!t.IsEllipsis && t.EndsWithPeriod && !t.Text.EndsWith("..", StringComparison.Ordinal))
            {
                string word = t.Text.Substring(0, t.Text.Length - 1).ToLowerInvariant();
                if (_Abbreviations.Contains(word) || _Abbreviations.Contains(word.Substring(word.LastIndexOf('-') + 1))) t.Abbreviation = true;
                else t.SentenceBreak = true;
            }
        }

        private void MarkInContext(PunktToken t, PunktToken next)
        {
            if (!t.EndsWithPeriod) return;
            string type = t.TypeWithoutPeriod;
            string nextType = next.TypeWithoutSentencePeriod;
            bool initial = t.IsInitial;
            if (_Collocations.Contains(type + "\t" + nextType))
            {
                t.SentenceBreak = false;
                t.Abbreviation = true;
                return;
            }
            if ((t.Abbreviation || t.IsEllipsis) && !initial && (StartsSentence(next) == true || (next.FirstUpper && _Starters.Contains(nextType))))
            {
                t.SentenceBreak = true;
                return;
            }
            if (!initial && type != PunktToken.Number) return;
            bool? starts = StartsSentence(next);
            if (starts == false || (starts == null && initial && next.FirstUpper && (Orthography(nextType) & _AnyLower) == 0))
            {
                t.SentenceBreak = false;
                t.Abbreviation = true;
            }
        }

        private int Orthography(string type)
        {
            int ret;
            return _Orthography.TryGetValue(type, out ret) ? ret : 0;
        }

        // Null when the model cannot tell.
        private bool? StartsSentence(PunktToken t)
        {
            if (t.Text.Length == 1 && ";:,.!?".Contains(t.Text, StringComparison.Ordinal)) return false;
            int seen = Orthography(t.TypeWithoutSentencePeriod);
            if (t.FirstUpper && (seen & _AnyLower) != 0 && (seen & _MiddleUpper) == 0) return true;
            if (t.FirstLower && ((seen & _AnyUpper) != 0 || (seen & _BeginLower) == 0)) return false;
            return null;
        }

        private static KeyValuePair<Regex, string>[] WordRules()
        {
            const string b = PythonText.Boundary;
            List<KeyValuePair<Regex, string>> ret = new List<KeyValuePair<Regex, string>>();
            void Add(string pattern, string replacement)
            {
                ret.Add(new KeyValuePair<Regex, string>(PythonText.Pattern(pattern), replacement));
            }

            // Quotes that open.
            Add("([\u00ab\u201c\u2018\u201e]|[`]+)", " $1 ");
            Add("^\"", "``");
            Add("(``)", " $1 ");
            Add(@"([ \(\[{<])(""|'{2})", "$1 `` ");
            Add("(?i)(?<!" + PythonText.Word + ")(')(?!(?:re|ve|ll|m|t|s|d|n)" + b + ")(?=" + PythonText.Word + ")", "$1 ");
            // Punctuation.
            Add(@"([^\.])(\.)((?>[\]\)}>""'\u00bb\u201d\u2019 ]*))" + _S + "*$", "$1 $2 $3 ");
            Add(@"([:,])([^\d])", " $1 $2");
            Add("([:,])$", " $1 ");
            Add(@"\.{2,}", " $0 ");
            Add("[;@#$%&]", " $0 ");
            Add("[\u2012-\u2015]", " $0 ");
            Add(@"([^\.])(\.)([\]\)}>""']*)" + _S + "*$", "$1 $2$3 ");
            Add("[?!]", " $0 ");
            Add("([^'])' ", "$1 ' ");
            Add("[*]", " $0 ");
            Add(@"[\]\[\(\)\{\}\<\>]", " $0 ");
            Add("--", " -- ");
            Add(@"\A", " ");
            Add(@"\z", " ");
            // Quotes that close.
            Add("([\u00bb\u201d\u2019])", " $1 ");
            Add("''", " '' ");
            Add("\"", " '' ");
            Add(_S + "+", " ");
            Add("([^' ])('[sS]|'[mM]|'[dD]|') ", "$1 $2 ");
            Add("([^' ])('ll|'LL|'re|'RE|'ve|'VE|n't|N'T) ", "$1 $2 ");
            // Contractions.
            foreach (string pair in new string[] { "(can)(not)", "(d)('ye)", "(gim)(me)", "(gon)(na)", "(got)(ta)", "(lem)(me)", "(more)('n)" }) Add("(?i)" + b + pair + b, " $1 $2 ");
            Add("(?i)" + b + "(wan)(na)(?=" + _S + ")", " $1 $2 ");
            Add("(?i) ('t)(is)" + b, " $1 $2 ");
            Add("(?i) ('t)(was)" + b, " $1 $2 ");
            return ret.ToArray();
        }
    }
}
