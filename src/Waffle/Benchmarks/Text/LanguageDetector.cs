namespace Waffle.Benchmarks.Text
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Detects the language of a text with the algorithm and the profiles of langdetect 1.0.9, which the official IFEval code uses. A port of
    /// langdetect (Michal Danilak) and language-detection (Cybozu Labs), both Apache License 2.0. The profiles are downloaded, not part of Waffle. The
    /// original draws random numbers without a seed; this uses seed 0, as langdetect does with DetectorFactory.seed = 0. Thread safe after construction.
    /// </summary>
    internal sealed class LanguageDetector
    {
        internal const string Unknown = "unknown";

        private const int _Trials = 7;
        private const int _MaxLength = 10000;
        private const int _Limit = 1000;
        private static readonly Regex _Url = PythonText.Pattern(@"https?://[-_.?&~;+=/#0-9A-Za-z]{1,2076}");
        private static readonly Regex _Mail = PythonText.Pattern(@"[-_.0-9A-Za-z]{1,64}@[-_0-9A-Za-z]{1,255}[-_.0-9A-Za-z]{1,255}");
        private static readonly Rune _Blank = new Rune(' ');

        private readonly List<string> _Languages = new List<string>();
        private readonly Dictionary<string, double[]> _Frequencies = new Dictionary<string, double[]>(StringComparer.Ordinal);
        private readonly Dictionary<Rune, Rune> _Kanji = new Dictionary<Rune, Rune>();
        private readonly string _Excluded;
        private readonly string _Alphabet;
        private readonly string _Marks;
        private readonly List<string> _Combined = new List<string>();
        private readonly Regex _Marked;

        /// <summary>
        /// Instantiate the detector.
        /// </summary>
        /// <param name="profiles">Profile files, by language.</param>
        /// <param name="messages">The file messages.properties.</param>
        internal LanguageDetector(IReadOnlyDictionary<string, string> profiles, string messages)
        {
            ArgumentNullException.ThrowIfNull(profiles);
            ArgumentNullException.ThrowIfNull(messages);
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string line in messages.Split('\n'))
            {
                int equal = line.IndexOf('=', StringComparison.Ordinal);
                if (equal > 0) values[line.Substring(0, equal).Trim()] = Regex.Replace(line.Substring(equal + 1).Trim(), @"\\u([0-9A-Fa-f]{4})", m => ((char)UInt16.Parse(m.Groups[1].ValueSpan, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture)).ToString());
            }
            _Excluded = values["NGram.LATIN1_EXCLUDE"];
            _Alphabet = values["TO_NORMALIZE_VI_CHARS"];
            _Marks = values["DMARK_CLASS"];
            foreach (string mark in new string[] { "0300", "0301", "0303", "0309", "0323" }) _Combined.Add(values["NORMALIZED_VI_CHARS_" + mark]);
            _Marked = PythonText.Pattern("([" + _Alphabet + "])([" + _Marks + "])");
            foreach (string group in values.Where(v => v.Key.StartsWith("NGram.KANJI_", StringComparison.Ordinal)).Select(v => v.Value))
                foreach (Rune r in group.EnumerateRunes()) _Kanji[r] = group.EnumerateRunes().First();

            int index = 0;
            foreach (KeyValuePair<string, string> profile in profiles.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                using (JsonDocument doc = JsonDocument.Parse(profile.Value))
                {
                    double[] totals = doc.RootElement.GetProperty("n_words").EnumerateArray().Select(n => n.GetDouble()).ToArray();
                    _Languages.Add(doc.RootElement.GetProperty("name").GetString()!);
                    foreach (JsonProperty gram in doc.RootElement.GetProperty("freq").EnumerateObject())
                    {
                        double[]? row;
                        if (!_Frequencies.TryGetValue(gram.Name, out row)) _Frequencies[gram.Name] = row = new double[profiles.Count];
                        int length = gram.Name.EnumerateRunes().Count();
                        if (length >= 1 && length <= 3) row[index] = gram.Value.GetDouble() / totals[length - 1];
                    }
                }
                index++;
            }
        }

        /// <summary>
        /// Detect the language.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Language code, "unknown" when none is likely, or null when the text has nothing to go by. The original then throws.</returns>
        internal string? Detect(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            List<double[]> grams = Grams(Cleaned(text));
            if (grams.Count < 1) return null;
            double[] sum = new double[_Languages.Count];
            PythonRandom random = new PythonRandom(0);
            for (int t = 0; t < _Trials; t++)
            {
                double[] p = Enumerable.Repeat(1.0 / _Languages.Count, _Languages.Count).ToArray();
                double weight = (0.5 + random.NextGauss() * 0.05) / 10000;
                for (int i = 0; ; i++)
                {
                    double[] gram = grams[random.NextIndex(grams.Count)];
                    for (int j = 0; j < p.Length; j++) p[j] *= weight + gram[j];
                    if (i % 5 != 0) continue;
                    double total = p.Sum();
                    for (int j = 0; j < p.Length; j++) p[j] /= total;
                    if (p.Max() > 0.99999 || i >= _Limit) break;
                }
                for (int j = 0; j < p.Length; j++) sum[j] += p[j] / _Trials;
            }
            int best = Array.IndexOf(sum, sum.Max());
            return sum[best] > 0.1 ? _Languages[best] : Unknown;
        }

        private List<Rune> Cleaned(string text)
        {
            text = _Mail.Replace(_Url.Replace(text, " "), " ");
            text = _Marked.Replace(text, m => _Combined[_Marks.IndexOf(m.Groups[2].Value, StringComparison.Ordinal)][_Alphabet.IndexOf(m.Groups[1].Value, StringComparison.Ordinal)].ToString());
            List<Rune> runes = new List<Rune>();
            Rune? before = null;
            foreach (Rune r in text.EnumerateRunes().Take(_MaxLength))
            {
                if (r != _Blank || before != _Blank) runes.Add(r);
                before = r;
            }
            int latin = runes.Count(r => r.Value >= 'A' && r.Value <= 'z');
            int other = runes.Count(r => r.Value >= 0x300 && !(r.Value >= 0x1E00 && r.Value <= 0x1EFF));
            return latin * 2 < other ? runes.Where(r => r.Value < 'A' || r.Value > 'z').ToList() : runes;
        }

        private List<double[]> Grams(List<Rune> text)
        {
            List<double[]> ret = new List<double[]>();
            List<Rune> window = new List<Rune> { _Blank };
            bool capital = false;
            foreach (Rune raw in text)
            {
                Rune r = Normalized(raw);
                Rune last = window[window.Count - 1];
                bool skip = false;
                if (last == _Blank)
                {
                    window.Clear();
                    window.Add(_Blank);
                    capital = false;
                    skip = r == _Blank;
                }
                else if (window.Count >= 3) window.RemoveAt(0);
                if (!skip)
                {
                    window.Add(r);
                    if (!PythonText.IsUpper(r)) capital = false;
                    else if (PythonText.IsUpper(last)) capital = true;
                }
                if (capital) continue;
                string gram = "";
                for (int n = 1; n <= window.Count; n++)
                {
                    gram = window[window.Count - n].ToString() + gram;
                    double[]? row;
                    if (gram != " " && _Frequencies.TryGetValue(gram, out row)) ret.Add(row);
                }
            }
            return ret;
        }

        private Rune Normalized(Rune r)
        {
            int c = r.Value;
            if (c <= 0x7F) return Char.IsAsciiLetter((char)c) ? r : _Blank;
            if (c <= 0xFF) return _Excluded.Contains((char)c, StringComparison.Ordinal) ? _Blank : r;
            if (c == 0x219) return new Rune(0x15F);
            if (c == 0x21B) return new Rune(0x163);
            if (c >= 0x2000 && c <= 0x206F) return _Blank;
            if (c == 0x6CC) return new Rune(0x64A);
            if (c >= 0x1EA0 && c <= 0x1EFF) return new Rune(0x1EC3);
            if (c >= 0x3040 && c <= 0x309F) return new Rune(0x3042);
            if (c >= 0x30A0 && c <= 0x30FF) return new Rune(0x30A2);
            if ((c >= 0x3100 && c <= 0x312F) || (c >= 0x31A0 && c <= 0x31BF)) return new Rune(0x3105);
            if (c >= 0xAC00 && c <= 0xD7AF) return new Rune(0xAC00);
            Rune same;
            return c >= 0x4E00 && c <= 0x9FFF && _Kanji.TryGetValue(r, out same) ? same : r;
        }
    }
}
