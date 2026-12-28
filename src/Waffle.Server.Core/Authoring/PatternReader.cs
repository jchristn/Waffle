namespace Waffle.Server.Core.Authoring
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Reads a regular expression and writes texts that probably fit it. It does not know every construct, so the caller has to try each text
    /// with the expression itself.
    /// </summary>
    internal sealed class PatternReader
    {
        /// <summary>
        /// Stands for any text in a sample. People see an ellipsis.
        /// </summary>
        internal const char Anything = '\uE000';

        /// <summary>
        /// As a gap: a space between two words, and nothing elsewhere.
        /// </summary>
        internal const string Natural = "\uE001";

        private const int _MaxSamples = 8;
        private const int _MaxDepth = 40;
        private const int _MaxLength = 2000;
        private const string _Preferred = " -abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ1234567890.,:;!?'\"/\\_*#()[]{}<>|=+&%$@~`^\n\t";
        private static readonly TimeSpan _Timeout = TimeSpan.FromMilliseconds(100);

        private readonly string _Pattern;
        private readonly string _Gap;
        private readonly bool _Optional;
        private readonly bool _Ahead;
        private int _At = 0;
        private int _Depth = 0;

        /// <summary>
        /// How often the sample had to choose what stands between two parts.
        /// </summary>
        internal int Gaps { get; private set; } = 0;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="pattern">Expression. Not null.</param>
        /// <param name="gap">What to write where a space or any other text may stand. Not null.</param>
        /// <param name="optional">Write the parts that may be missing.</param>
        /// <param name="ahead">Write what a look ahead asks for.</param>
        internal PatternReader(string pattern, string gap, bool optional, bool ahead)
        {
            _Pattern = Require.NotNull(pattern, nameof(pattern));
            _Gap = Require.NotNull(gap, nameof(gap));
            _Optional = optional;
            _Ahead = ahead;
        }

        /// <summary>
        /// Texts that probably fit.
        /// </summary>
        /// <returns>Texts, the plainest one first. Empty when the expression has a part that this class does not know.</returns>
        internal List<string> Read()
        {
            _At = 0;
            _Depth = 0;
            Gaps = 0;
            try
            {
                List<string> ret = Choice();
                return _At < _Pattern.Length ? new List<string>() : ret.Select(Spaced).ToList();
            }
            catch (Exception e) when (e is FormatException || e is ArgumentException || e is RegexMatchTimeoutException || e is OverflowException)
            {
                return new List<string>();
            }
        }

        private static string Spaced(string text)
        {
            StringBuilder ret = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] != Natural[0]) ret.Append(text[i]);
                else if (ret.Length > 0 && Char.IsLetterOrDigit(ret[ret.Length - 1]) && i + 1 < text.Length && Char.IsLetterOrDigit(text[i + 1])) ret.Append(' ');
            }
            return ret.ToString();
        }

        private char Next()
        {
            if (_At >= _Pattern.Length) throw new FormatException("The expression ends too early.");
            return _Pattern[_At++];
        }

        private bool Take(string text)
        {
            if (String.CompareOrdinal(_Pattern, _At, text, 0, text.Length) != 0) return false;
            _At += text.Length;
            return true;
        }

        private List<string> Choice()
        {
            if (++_Depth > _MaxDepth) throw new FormatException("The expression is nested too deeply.");
            List<string> ret = Sequence();
            while (Take("|")) ret.AddRange(Sequence());
            _Depth--;
            return ret.Distinct(StringComparer.Ordinal).Take(_MaxSamples).ToList();
        }

        private List<string> Sequence()
        {
            List<string> ret = new List<string> { "" };
            while (_At < _Pattern.Length && _Pattern[_At] != '|' && _Pattern[_At] != ')')
            {
                List<string> part = Repeated();
                List<string> joined = ret.Select(r => r + part[0]).ToList();
                // One part differs at a time, so that a few samples show every choice.
                joined.AddRange(part.Skip(1).Select(p => ret[0] + p));
                if (joined[0].Length > _MaxLength) throw new FormatException("The sample is too long.");
                ret = joined.Take(_MaxSamples).ToList();
            }
            return ret;
        }

        private List<string> Repeated()
        {
            int start = _At;
            List<string> once = Atom(out string? set);
            string atom = _Pattern.Substring(start, _At - start);
            int min = 1;
            int max = 1;
            if (Take("*")) { min = 0; max = Int32.MaxValue; }
            else if (Take("+")) max = Int32.MaxValue;
            else if (Take("?")) min = 0;
            else
            {
                Match counts = Regex.Match(_Pattern.Substring(_At, Math.Min(24, _Pattern.Length - _At)), @"\A\{(\d+)(?:(,)(\d*))?\}", RegexOptions.CultureInvariant, _Timeout);
                if (!counts.Success) return once;
                _At += counts.Length;
                min = Int32.Parse(counts.Groups[1].Value, CultureInfo.InvariantCulture);
                max = !counts.Groups[2].Success ? min : counts.Groups[3].Length < 1 ? Int32.MaxValue : Int32.Parse(counts.Groups[3].Value, CultureInfo.InvariantCulture);
            }
            // Lazy and possessive forms fit the same texts.
            if (!Take("?")) Take("+");
            if (set != null && once[0].Length == 1 && !Char.IsLetterOrDigit(once[0][0]) && min == 0)
            {
                Gaps++;
                return new List<string> { _Gap == Natural || _Gap.All(c => Fits(set, c)) ? _Gap : _Gap.Length > 0 && Fits(set, once[0][0]) ? once[0] : "" };
            }
            if (min == 0) return _Optional ? once : new List<string> { "" };
            if (set != null && max > 1 && once[0][0] != Anything)
            {
                foreach (string word in new string[] { "word", "WORD", "1234" })
                    if (word.All(c => Fits(set, c))) return new List<string> { min <= word.Length ? word.Substring(0, max < word.Length ? Math.Max(min, 1) : Math.Max(min, word == "1234" ? 2 : word.Length)) : String.Concat(Enumerable.Repeat(word, min / word.Length + 1)).Substring(0, min) };
            }
            if (min == 1) return once;
            if ((long)min * atom.Length > _MaxLength) throw new FormatException("The sample is too long.");
            return once.Select(o => String.Concat(Enumerable.Repeat(o, min))).ToList();
        }

        // One unit of the expression. The set is its text when it stands for one character out of several.
        private List<string> Atom(out string? set)
        {
            set = null;
            int start = _At;
            char c = Next();
            if (c == '^' || c == '$') return new List<string> { "" };
            if (c == '(') return Group();
            if (c == '[') set = Set(start);
            else if (c == '.') set = "[^\n]";
            else if (c == '\\')
            {
                char e = Next();
                if ("bBAzZG".Contains(e, StringComparison.Ordinal)) return new List<string> { "" };
                if ("dDwWsS".Contains(e, StringComparison.Ordinal)) set = "\\" + e;
                else if (e == 'p' || e == 'P')
                {
                    while (Next() != '}') { }
                    set = _Pattern.Substring(start, _At - start);
                }
                else if (Char.IsDigit(e) || e == 'k') throw new FormatException("The expression repeats a part.");
                else if (e == 'n') return new List<string> { "\n" };
                else if (e == 't') return new List<string> { "\t" };
                else if (e == 'r') return new List<string> { "\r" };
                else if (e == 'u' || e == 'x')
                {
                    int digits = e == 'u' ? 4 : 2;
                    if (_At + digits > _Pattern.Length) throw new FormatException("The expression ends too early.");
                    char code = (char)Int32.Parse(_Pattern.AsSpan(_At, digits), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    _At += digits;
                    return new List<string> { code.ToString() };
                }
                else if (Char.IsLetter(e)) throw new FormatException("The expression has an unknown part.");
                else return new List<string> { e.ToString() };
            }
            else if (c == '*' || c == '+' || c == '?') throw new FormatException("The expression has nothing to repeat.");
            else return new List<string> { c.ToString() };
            string any = set;
            if (Fits(any, Anything)) return new List<string> { Anything.ToString() };
            foreach (char p in _Preferred) if (Fits(any, p)) return new List<string> { p.ToString() };
            for (char p = '\u00A1'; p < '\u2100'; p++) if (Fits(any, p)) return new List<string> { p.ToString() };
            throw new FormatException("Nothing fits the expression.");
        }

        private string Set(int start)
        {
            Take("^");
            Take("]");
            while (true)
            {
                char c = Next();
                if (c == '\\') Next();
                else if (c == ']') return _Pattern.Substring(start, _At - start);
            }
        }

        private List<string> Group()
        {
            bool ahead = false;
            bool skip = false;
            if (Take("?"))
            {
                if (Take("=")) ahead = true;
                else if (Take("!") || Take("<=") || Take("<!")) skip = true;
                else if (Take("#"))
                {
                    while (Next() != ')') { }
                    return new List<string> { "" };
                }
                else if (Take("(")) throw new FormatException("The expression has a condition.");
                else if (Take("<") || Take("'")) while (">'".IndexOf(Next(), StringComparison.Ordinal) < 0) { }
                else if (!Take(">"))
                {
                    // Options such as (?i) or (?i:text).
                    char c = Next();
                    while (c != ':' && c != ')') c = Next();
                    if (c == ')') return new List<string> { "" };
                }
            }
            int gaps = Gaps;
            List<string> ret = Choice();
            if (Next() != ')') throw new FormatException("A bracket is not closed.");
            if (!skip && !ahead) return ret;
            if (ahead && _Ahead) return ret;
            Gaps = gaps;
            return new List<string> { "" };
        }

        private static bool Fits(string set, char c)
        {
            return Regex.IsMatch(c.ToString(), "\\A" + set + "\\z", RegexOptions.CultureInvariant, _Timeout);
        }
    }
}
