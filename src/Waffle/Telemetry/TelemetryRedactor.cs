namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Subjects;

    /// <summary>
    /// Replaces secret values with *** in telemetry. Beyond exact matches it finds values that were escaped for JSON (up to
    /// three levels deep) or a URL, encoded as base64, cut short, or divided over neighboring fields or records.
    /// Values shorter than four characters are ignored. Thread safe (immutable).
    /// </summary>
    public class TelemetryRedactor
    {
        private const string _Mask = "***";
        private const int _Levels = 3;
        private readonly List<string> _Secrets;
        private readonly List<string> _Encoded = new List<string>();

        /// <summary>
        /// Whether there is anything to look for.
        /// </summary>
        public bool Active
        {
            get { return _Secrets.Count > 0; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="secrets">Secret values. Null, short and repeated values are ignored.</param>
        public TelemetryRedactor(IEnumerable<string?>? secrets)
        {
            _Secrets = (secrets ?? Enumerable.Empty<string?>()).Where(s => s != null && s.Trim().Length >= 4).Select(s => s!.Trim()).Distinct(StringComparer.Ordinal).OrderByDescending(s => s.Length).ToList();
            foreach (string s in _Secrets)
            {
                // A value inside a longer base64 text starts at one of three positions. The characters at both ends also
                // depend on the neighbors, so they are left out of the search.
                byte[] bytes = Encoding.UTF8.GetBytes(s);
                for (int shift = 0; shift < 3; shift++)
                {
                    string encoded = Convert.ToBase64String(new byte[shift].Concat(bytes).ToArray()).TrimEnd('=');
                    int skip = shift == 0 ? 0 : shift + 1;
                    int end = (shift + bytes.Length) % 3 == 0 ? encoded.Length : encoded.Length - 1;
                    if (end - skip < 8) continue;
                    string piece = encoded.Substring(skip, end - skip);
                    _Encoded.Add(piece);
                    _Encoded.Add(piece.Replace('+', '-').Replace('/', '_'));
                }
            }
            _Encoded = _Encoded.Distinct(StringComparer.Ordinal).ToList();
        }

        /// <summary>
        /// Replace secret values in one text.
        /// </summary>
        /// <param name="text">Text. Null becomes empty.</param>
        /// <returns>Text without secret values.</returns>
        public string Redact(string? text)
        {
            return RedactOne(text, true);
        }

        /// <summary>
        /// Replace secret values in texts that follow each other, including a value that is divided over them.
        /// </summary>
        /// <param name="texts">Texts, changed in place. Not null. Null items are skipped.</param>
        /// <exception cref="ArgumentNullException">Texts is null.</exception>
        public void Redact(IList<string?> texts)
        {
            ArgumentNullException.ThrowIfNull(texts);
            if (!Active) return;
            foreach (string s in _Secrets)
                if (s.Length >= 8) RedactDivided(texts, s);
            for (int i = 0; i < texts.Count; i++)
                if (!String.IsNullOrEmpty(texts[i])) texts[i] = RedactOne(texts[i], true);
        }

        /// <summary>
        /// Replace whole secret values only, for ids: the same input always gives the same output, whatever stands next to it.
        /// </summary>
        internal string RedactId(string? id)
        {
            return SecretScrubber.Scrub(id, _Secrets);
        }

        internal void Redact(TelemetryRecord record)
        {
            if (!Active) return;
            record.Id = RedactId(record.Id);
            if (record.ParentId != null) record.ParentId = RedactId(record.ParentId);
            record.RunId = RedactId(record.RunId);
            if (record.CaseId != null) record.CaseId = RedactId(record.CaseId);

            IReadOnlyList<TelemetryAccessor> fields = TelemetryAccess.Specific(record.Kind);
            List<string?> texts = new List<string?>();
            foreach (TelemetryAccessor a in fields)
            {
                object? v = a.Field.AllowedValues.Count > 0 ? null : a.Get(record);
                if (v is string s) texts.Add(s);
                else if (v is List<string> list) texts.AddRange(list);
                else if (v is Dictionary<string, string> map) foreach (KeyValuePair<string, string> p in map) { texts.Add(p.Key); texts.Add(p.Value); }
                else if (v is Dictionary<string, double> numbers) texts.AddRange(numbers.Keys);
            }
            List<string?> before = new List<string?>(texts);
            Redact(texts);
            int next = 0;
            foreach (TelemetryAccessor a in fields)
            {
                object? v = a.Field.AllowedValues.Count > 0 ? null : a.Get(record);
                int count = v is string ? 1 : v is List<string> l ? l.Count : v is Dictionary<string, string> m ? 2 * m.Count : v is Dictionary<string, double> n ? n.Count : 0;
                int at = next;
                next += count;
                bool changed = false;
                for (int i = at; i < next; i++) if (!String.Equals(before[i], texts[i], StringComparison.Ordinal)) changed = true;
                if (!changed) continue;
                if (v is string) a.Set(record, texts[at]);
                else if (v is List<string>) a.Set(record, texts.GetRange(at, count).Select(t => t ?? "").ToList());
                else if (v is Dictionary<string, string>)
                {
                    Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal);
                    for (int i = at; i < next; i += 2) map[Unused(map.Keys, texts[i] ?? "")] = texts[i + 1] ?? "";
                    a.Set(record, map);
                }
                else if (v is Dictionary<string, double> numbers)
                {
                    Dictionary<string, double> map = new Dictionary<string, double>(StringComparer.Ordinal);
                    int i = at;
                    foreach (double number in numbers.Values) map[Unused(map.Keys, texts[i++] ?? "")] = number;
                    a.Set(record, map);
                }
            }
        }

        private static string Unused(ICollection<string> keys, string key)
        {
            string ret = key;
            for (int i = 2; keys.Contains(ret); i++) ret = key + "~" + i;
            return ret;
        }

        private string RedactOne(string? text, bool pieces)
        {
            if (String.IsNullOrEmpty(text)) return "";
            if (!Active) return text;
            List<TextSpan> found = new List<TextSpan>();
            Find(text, null, pieces, found);
            string current = text;
            int[]? map = null;
            for (int level = 0; level < _Levels; level++)
            {
                if (current.IndexOf('\\') < 0 && current.IndexOf('%') < 0) break;
                int[] next = new int[current.Length + 1];
                string? decoded = Decode(current, next);
                if (decoded == null) break;
                if (map != null) for (int i = 0; i <= decoded.Length; i++) next[i] = map[next[i]];
                map = next;
                current = decoded;
                Find(current, map, pieces, found);
            }
            if (found.Count == 0) return text;
            StringBuilder sb = new StringBuilder(text.Length);
            int at = 0;
            foreach (TextSpan s in found.OrderBy(f => f.Start))
            {
                int end = s.Start + s.Length;
                if (end <= at) continue;
                if (s.Start >= at)
                {
                    sb.Append(text, at, s.Start - at);
                    sb.Append(_Mask);
                }
                at = end;
            }
            sb.Append(text, at, text.Length - at);
            return sb.ToString();
        }

        private void Find(string text, int[]? map, bool pieces, List<TextSpan> found)
        {
            foreach (string s in _Secrets)
            {
                // The first half is enough: it also finds a value that was cut short.
                int head = Math.Min(s.Length, Math.Max(8, (s.Length + 1) / 2));
                string start = s.Substring(0, head);
                for (int at = text.IndexOf(start, StringComparison.Ordinal); at >= 0; at = text.IndexOf(start, at + 1, StringComparison.Ordinal))
                {
                    int n = head;
                    while (n < s.Length && at + n < text.Length && text[at + n] == s[n]) n++;
                    Add(found, map, at, n);
                }
                if (!pieces || s.Length < 8) continue;
                int least = Math.Max(6, Math.Min(8, s.Length / 2));
                for (int n = Math.Min(s.Length, text.Length); n >= least; n--)
                {
                    // The end of the value at the start of the text, and the start of the value at the end of the text.
                    if (String.CompareOrdinal(text, 0, s, s.Length - n, n) == 0) Add(found, map, 0, n);
                    if (String.CompareOrdinal(text, text.Length - n, s, 0, n) == 0) Add(found, map, text.Length - n, n);
                }
                if (text.Length >= least && text.Length < s.Length && s.Contains(text, StringComparison.Ordinal)) Add(found, map, 0, text.Length);
            }
            foreach (string e in _Encoded)
                for (int at = text.IndexOf(e, StringComparison.Ordinal); at >= 0; at = text.IndexOf(e, at + e.Length, StringComparison.Ordinal)) Add(found, map, at, e.Length);
        }

        private static void Add(List<TextSpan> found, int[]? map, int start, int length)
        {
            int from = map == null ? start : map[start];
            int to = map == null ? start + length : map[start + length];
            found.Add(new TextSpan { Start = from, Length = to - from });
        }

        private static string? Decode(string text, int[] map)
        {
            StringBuilder sb = new StringBuilder(text.Length);
            bool changed = false;
            int i = 0;
            while (i < text.Length)
            {
                char c = text[i];
                int used = 1;
                if (c == '\\' && i + 1 < text.Length)
                {
                    char e = text[i + 1];
                    int code;
                    if (e == 'u' && i + 5 < text.Length && (code = Hex(text, i + 2, 4)) >= 0) { c = (char)code; used = 6; }
                    else if (e == '"' || e == '\\' || e == '/') { c = e; used = 2; }
                    else if (e == 'n') { c = '\n'; used = 2; }
                    else if (e == 'r') { c = '\r'; used = 2; }
                    else if (e == 't') { c = '\t'; used = 2; }
                    else if (e == 'b') { c = '\b'; used = 2; }
                    else if (e == 'f') { c = '\f'; used = 2; }
                }
                else if (c == '%' && i + 2 < text.Length)
                {
                    int code = Hex(text, i + 1, 2);
                    if (code >= 0 && code < 128) { c = (char)code; used = 3; }
                }
                map[sb.Length] = i;
                sb.Append(c);
                if (used > 1) changed = true;
                i += used;
            }
            map[sb.Length] = text.Length;
            return changed ? sb.ToString() : null;
        }

        private static int Hex(string text, int start, int length)
        {
            int ret = 0;
            for (int i = start; i < start + length; i++)
            {
                if (!Char.IsAsciiHexDigit(text[i])) return -1;
                ret = ret * 16 + Convert.ToInt32(text[i].ToString(), 16);
            }
            return ret;
        }

        private static void RedactDivided(IList<string?> texts, string secret)
        {
            for (int i = 0; i < texts.Count - 1; i++)
            {
                string? first = texts[i];
                if (String.IsNullOrEmpty(first)) continue;
                for (int n = Math.Min(secret.Length - 1, first.Length); n > 0; n--)
                {
                    if (first[first.Length - n] != secret[0] || String.CompareOrdinal(first, first.Length - n, secret, 0, n) != 0) continue;
                    int done = n;
                    int last = i;
                    while (done < secret.Length && last + 1 < texts.Count)
                    {
                        string next = texts[last + 1] ?? "";
                        int take = Math.Min(next.Length, secret.Length - done);
                        if (String.CompareOrdinal(next, 0, secret, done, take) != 0) break;
                        done += take;
                        last++;
                        if (take < next.Length) break;
                    }
                    if (done < secret.Length) continue;
                    int left = n;
                    texts[i] = first.Substring(0, first.Length - n) + _Mask;
                    for (int j = i + 1; j <= last; j++)
                    {
                        string t = texts[j] ?? "";
                        int take = Math.Min(t.Length, secret.Length - left);
                        left += take;
                        if (take > 0) texts[j] = _Mask + t.Substring(take);
                    }
                    break;
                }
            }
        }
    }
}
