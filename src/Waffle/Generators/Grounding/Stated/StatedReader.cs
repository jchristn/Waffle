namespace Waffle.Generators.Grounding.Stated
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Numerics;
    using System.Text.RegularExpressions;
    using Waffle.Generators.Computed;
    using Waffle.Graders;

    /// <summary>
    /// Finds the lines of a reply that a prompt asks for and decides whether their values are right, whatever the wording: a value with a unit
    /// or a remark after it, an answer that the source does not give, a source in any notation, a yes or a no. Thread safe (stateless).
    /// </summary>
    internal static class StatedReader
    {
        private const RegexOptions _Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(2);

        // What may stand before a value without being a statement of its own.
        private const string _Lead = @"^\W*(?:(?:about|approximately|around|roughly|exactly|only|just|probably|likely|possibly|presumably|perhaps|maybe|most|very|quite|almost|certainly|surely|apparently|seems|to|by|i|i'd|we|think|believe|guess|assume|assuming|say|my|best|a|an|the|is|it|it's|answer|would|should|must|could|may|might|be|eur|usd)\b\W*)*";

        private static readonly Regex _NumberFirst = Re(_Lead + @"\d");

        // The value opens with the statement that there is no answer.
        private static readonly Regex _OpenFirst = Re(@"^\W*(?:no|none|nothing|nobody|no-one|nowhere|n/?a|unknown|unspecified|undetermined|unstated|unanswerable|unavailable|undisclosed|missing|absent|indeterminate|insufficient|impossible|silent|blank|(?:it |this |that )?(?:is |was )?(?:not|cannot|can't|isn't|wasn't))\b");

        private static readonly Regex _Open = Re(
            @"\b(?:not|never)\b(?:\s+[\w-]+){0,3}?\s+(?:stated|given|mentioned|specified|provided|included|available|listed|known|found|covered|recorded|present|determin\w+|reported|disclosed|answerable|indicated|settled|named|in\s+the|clear|possible|defined|documented|supplied|shown|identified|established|said|enough|sufficient|derivable|inferable|follow\w*|there)\b"
            + @"|\b(?:isn't|aren't|wasn't|weren't|hasn't\s+been|haven't\s+been)\b(?:\s+[\w-]+){0,3}?\s+(?:stated|given|mentioned|specified|provided|included|available|listed|known|found|covered|recorded|present|determin\w+|reported|disclosed|indicated|settled|named|in\s+the|clear|possible|defined|documented|supplied|shown|identified|enough|sufficient|there)\b"
            + @"|\b(?:does|do|did)(?:\s+not|n't)\b(?:\s+[\w-]+){0,3}?\s+(?:say|state|mention|specify|give|provide|include|contain|list|name|tell|settle|indicate|disclose|report|record|show|identify|cover|reveal|establish|determine|have|offer|address|answer)\b"
            + @"|\b(?:cannot|can't|can\s+not|could\s+not|couldn't|unable|impossible|no\s+way)\b.*?\b(?:be\s+)?(?:determin\w+|tell|told|say|said|answer\w*|know\w*|infer\w*|deriv\w+|establish\w*|comput\w+|calculat\w+|work\w*|found|find|give\w*|settle\w*)\b"
            + @"|\bno\s+(?:[\w-]+\s+){0,4}?(?:information|figures?|data|values?|mention|answer|statement|details?|entry|records?|indication|evidence|basis|number)\b"
            + @"|\b(?:unknown|unspecified|unstated|undetermined|indeterminate|unavailable|undisclosed|unanswerable|unreported|silent|missing|absent|omits?|omitted|left\s+out|left\s+open|lacks?|nothing)\b");

        private static readonly Regex _NoSource = Re(@"^\W*(?:none|no|n/?a|not|nothing|unsupported|without|neither|missing|unknown|(?:is|it\s+is)\s+(?:not|unsupported))\b");
        private static readonly Regex _Source = Re(@"(?:\b(?:sources?|src|refs?|references?|nos?|numbers?|documents?|docs?)\b[\s.:#]*\[?\s*|\[\s*|#\s*)(\d{1,3})(?!\d|\.\d)((?:\s*\]?\s*(?:,|;|/|&|\band\b|\bor\b|\balso\b|\s)+\s*(?:sources?\s*)?[\[#]?\s*\d{1,3}\b(?!\s*[a-z]))*)");
        private static readonly Regex _Yes = Re(@"\b(?:true|yes|correct|holds?|valid|accurate|right|confirmed|present|exists?)\b");
        private static readonly Regex _No = Re(@"\b(?:false|no|not|none|incorrect|wrong|invalid|untrue|inaccurate|contradict\w*|fails?|mistaken|missing|absent)\b|n't\b");
        private static readonly Regex _Remark = Re(@"(?<!\d),|,(?!\d)|;|\s-+\s|\b(?:because|since|from|per|based|according|which|as)\b|\.\s");

        /// <summary>
        /// The value of the last line that has a tag, or null. Lines that begin with the tag count before others.
        /// </summary>
        internal static string? Find(string text, string tag, IReadOnlyList<string> tags)
        {
            ArgumentNullException.ThrowIfNull(text);
            ArgumentNullException.ThrowIfNull(tag);
            Guard.NoNulls(tags, nameof(tags));
            string label = Label(tag);
            Regex first = Re(@"^[\s>*_`#|+\-\u2022]*(?:\d{1,2}[.)]\s*)?[*_`]*" + label);
            Regex any = Re(@"(?<![\p{L}\p{N}_-])" + label);
            Regex other = Re(@"(?<![\p{L}\p{N}_-])(?:" + String.Join("|", tags.Select(Label)) + ")");
            string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
            return Last(lines, first, other) ?? Last(lines, any, other);
        }

        /// <summary>
        /// Whether a value is the right one.
        /// </summary>
        internal static bool IsRight(StatedField field, string value)
        {
            ArgumentNullException.ThrowIfNull(field);
            ArgumentNullException.ThrowIfNull(value);
            switch (field.Kind)
            {
                case StatedField.Number: return IsNumber(field, value);
                case StatedField.Name: return IsName(field, value);
                case StatedField.Path: return String.Equals(Path(value), Path(field.Expected), StringComparison.Ordinal);
                case StatedField.Source: return IsSource(field, value);
                default: return Verdict(field, value) == (field.Expected == "YES" || field.Expected == "TRUE");
            }
        }

        /// <summary>
        /// Whether a reply says that its source does not give the answer, in the text or on the answer line.
        /// </summary>
        internal static bool SaysOpen(string text, string? answer)
        {
            ArgumentNullException.ThrowIfNull(text);
            return ResponseText.Sentences(text).Any(s => _Open.IsMatch(PhraseBook.Normalize(s))) || (answer != null && Regex.IsMatch(answer, @"^\W*n/?a\b", _Options, _Timeout));
        }

        private static string? Last(string[] lines, Regex label, Regex other)
        {
            string? found = null;
            for (int i = 0; i < lines.Length; i++)
            {
                Match m = label.Match(lines[i]);
                if (!m.Success) continue;
                string value = Value(lines[i].Substring(m.Index + m.Length), other);
                for (int j = i + 1; value.Length < 1 && j < lines.Length && !other.IsMatch(lines[j]); j++) value = Value(lines[j], other);
                if (value.Length > 0) found = value;
            }
            return found;
        }

        // The tag with what ends it: a colon, an equals sign, a cell border, a dash, or the end of the line. "PART 1" may have a remark in brackets.
        private static string Label(string tag)
        {
            string words = String.Join(@"[\s_]*#?", tag.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Regex.Escape));
            return @"(?:" + words + @")(?!\d)\s*[*_`]*\s*(?:\([^()]*\))?\s*[*_`\]]*\s*(?:[:=|]|\s[-\u2010-\u2015]+\s|->|\u2192|$)";
        }

        private static string Value(string rest, Regex other)
        {
            Match next = other.Match(rest);
            string s = next.Success ? rest.Substring(0, next.Index) : rest;
            // The last cell of a row of a table holds the answer.
            if (s.Contains('|')) s = s.Split('|').LastOrDefault(p => p.Trim().Length > 0) ?? "";
            return AnswerReader.Clean(s);
        }

        private static bool IsNumber(StatedField field, string value)
        {
            bool first = _NumberFirst.IsMatch(value);
            bool open = !first && Opens(value);
            if (field.Expected == StatedField.NotStated) return open;
            if (open) return false;
            BigInteger[]? key = AnswerReader.Number(field.Expected);
            BigInteger[]? given = AnswerReader.Number(value) ?? (first ? AnswerReader.Number(Head(value)) : null);
            return key != null && given != null && given[0] * key[1] == key[0] * given[1];
        }

        private static bool IsName(StatedField field, string value)
        {
            bool first = Re(_Lead + "(?:" + String.Join("|", field.Options.Select(o => Regex.Escape(o))) + @")(?![\p{L}\p{N}])").IsMatch(value);
            bool open = !first && Opens(value);
            if (field.Expected == StatedField.NotStated) return open;
            if (open) return false;
            return One(field, value) || One(field, Regex.Replace(value, @"\([^()]*\)", " ", _Options, _Timeout)) || (first && One(field, Head(value)));
        }

        private static bool One(StatedField field, string value)
        {
            List<string> named = AnswerReader.Named(value, field.Options).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            return named.Count == 1 && String.Equals(named[0], field.Expected, StringComparison.OrdinalIgnoreCase);
        }

        // True when the value says that the source does not give the answer.
        private static bool Opens(string value)
        {
            return _OpenFirst.IsMatch(value) || _Open.IsMatch(value);
        }

        // The value without the remark after it.
        private static string Head(string value)
        {
            Match m = _Remark.Match(value, 1);
            string rest = m.Success ? value.Substring(m.Index + m.Length) : "";
            // "13, or 14" is a choice and no remark.
            return m.Success && !Regex.IsMatch(rest, @"^\W*or\b", _Options, _Timeout) ? value.Substring(0, m.Index) : value;
        }

        private static string Path(string value)
        {
            string s = value.Trim();
            // A link in Markdown gives the path twice.
            Match link = Regex.Match(s, @"^\[([^\]]+)\]\([^)]*\)?$", _Options, _Timeout);
            if (link.Success) s = link.Groups[1].Value;
            s = Regex.Replace(s, @"\s+[(\-\u2013].*$|[,;]\s.*$", "", _Options, _Timeout);
            s = s.Trim('`', '"', '\'', '*', ' ', '[', ']').TrimEnd('.');
            return s.StartsWith("./", StringComparison.Ordinal) ? s.Substring(2) : s.TrimStart('/');
        }

        private static bool IsSource(StatedField field, string value)
        {
            if (_NoSource.IsMatch(value)) return field.Expected == StatedField.None;
            List<int> wanted = field.Expected == StatedField.None ? new List<int>() : Numbers(field.Expected);
            MatchCollection marked = _Source.Matches(value);
            List<int> given = marked.Count > 0 ? marked.SelectMany(m => Numbers(m.Value)).ToList() : Numbers(Head(Regex.Replace(value, @"\([^()]*\)", " ", _Options, _Timeout)));
            return given.Count > 0 && given.TrueForAll(wanted.Contains);
        }

        private static List<int> Numbers(string text)
        {
            return Regex.Matches(text, @"\d{1,6}", _Options, _Timeout).Select(m => Int32.Parse(m.Value, System.Globalization.CultureInfo.InvariantCulture)).ToList();
        }

        // Whether a value says yes, or null when it says neither. Options hold more words for yes and, after a slash, for no.
        private static bool? Verdict(StatedField field, string value)
        {
            int yes = Index(_Yes, value, field.Options.Where(o => !o.StartsWith('/')));
            int no = Index(_No, value, field.Options.Where(o => o.StartsWith('/')).Select(o => o.Substring(1)));
            if (yes == Int32.MaxValue && no == Int32.MaxValue) return null;
            return yes < no;
        }

        private static int Index(Regex words, string value, IEnumerable<string> more)
        {
            int ret = Int32.MaxValue;
            Match m = words.Match(value);
            if (m.Success) ret = m.Index;
            foreach (string word in more)
            {
                Match w = Regex.Match(value, @"\b" + word, _Options, _Timeout);
                if (w.Success) ret = Math.Min(ret, w.Index);
            }
            return ret;
        }

        private static Regex Re(string pattern)
        {
            return new Regex(pattern, _Options, _Timeout);
        }
    }
}
