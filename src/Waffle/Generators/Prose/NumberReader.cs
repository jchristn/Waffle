namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Reads the numbers of a text in any notation: 1,200 and 1200, 1.2k, 1.2 million, "forty-five", "twelve hundred", "a dozen". Clock times,
    /// full dates and version numbers are not numbers here. Thread safe (stateless).
    /// </summary>
    internal static class NumberReader
    {
        private const RegexOptions _Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(2);

        private static readonly Dictionary<string, int> _Small = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "zero", 0 }, { "one", 1 }, { "two", 2 }, { "three", 3 }, { "four", 4 }, { "five", 5 }, { "six", 6 }, { "seven", 7 }, { "eight", 8 }, { "nine", 9 },
            { "ten", 10 }, { "eleven", 11 }, { "twelve", 12 }, { "thirteen", 13 }, { "fourteen", 14 }, { "fifteen", 15 }, { "sixteen", 16 }, { "seventeen", 17 },
            { "eighteen", 18 }, { "nineteen", 19 }, { "twenty", 20 }, { "thirty", 30 }, { "forty", 40 }, { "fifty", 50 }, { "sixty", 60 }, { "seventy", 70 },
            { "eighty", 80 }, { "ninety", 90 }
        };

        private const string _Word = "zero|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety";

        private static readonly Regex _Words = new Regex(
            @"(?<![\p{L}\p{N}_-])(?:a\s+(?=dozen|hundred|thousand|million)|(?:" + _Word + @")\b[\s-]*)(?:(?:and\s+)?(?:" + _Word + @"|dozen|hundred|thousand|million)\b[\s-]*)*(?<![\s-])(?![\p{L}\p{N}_])",
            _Options, _Timeout);

        private static readonly Regex _Digits = new Regex(
            @"(?<![\p{N}_]|\p{N}\.|(?<!(?:^|[^\p{L}])(?:PR|MR))\p{L})\d{1,3}(?:,\d{3})+(?:\.\d+)?(?!\d)|(?<![\p{N}_]|\p{N}[.,]|(?<!(?:^|[^\p{L}])(?:PR|MR))\p{L})\d+(?:\.\d+)?",
            _Options, _Timeout);

        private static readonly Regex _Scale = new Regex(@"^\s?(?:(?<k>k|thousand)|(?<m>mn?|mio|million))(?![\p{L}\p{N}_])", _Options, _Timeout);

        // What has digits and is no number: times, dates with a year, versions, addresses.
        private static readonly Regex _Other = new Regex(@"(?<!\d)\d{1,2}:\d{2}(?::\d{2})?(?!\d)|(?<!\d)\d{4}-\d{2}-\d{2}(?!\d)|(?<!\d)\d{1,2}[/.]\d{1,2}[/.]\d{2,4}(?!\d)|(?<![\d.])\d+(?:\.\d+){2,}", _Options, _Timeout);

        // Numbers in the order in which they stand.
        internal static List<TextMark> Read(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            string open = _Other.Replace(text, m => new string('~', m.Length));
            List<TextMark> ret = new List<TextMark>();
            foreach (Match m in _Digits.Matches(open))
            {
                string digits = m.Value.Replace(",", "", StringComparison.Ordinal);
                double value;
                if (!Double.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) continue;
                int dot = digits.IndexOf('.', StringComparison.Ordinal);
                double precision = dot < 0 ? 0 : 0.5 * Math.Pow(10, -(digits.Length - dot - 1));
                int length = m.Length;
                Match scale = _Scale.Match(open.Substring(m.Index + m.Length));
                // "45 m" is minutes or metres. Only k, or a word, multiplies after a space.
                if (scale.Success && !(scale.Groups["m"].Success && scale.Groups["m"].Value.Length == 1))
                {
                    double factor = scale.Groups["k"].Success ? 1000 : 1000000;
                    value *= factor;
                    precision = precision * factor;
                    length += scale.Length;
                }
                ret.Add(new TextMark(m.Index, length, value, precision));
            }
            foreach (Match m in _Words.Matches(open))
            {
                if (m.Value.Trim().Length < 1 || ret.Any(r => m.Index < r.End && r.Start < m.Index + m.Length)) continue;
                double? value = Words(m.Value);
                if (value != null) ret.Add(new TextMark(m.Index, m.Value.TrimEnd().Length, value.Value, 0));
            }
            return ret.OrderBy(r => r.Start).ToList();
        }

        private static double? Words(string text)
        {
            double total = 0;
            double current = 0;
            bool any = false;
            foreach (string word in Regex.Split(text, @"[\s-]+", RegexOptions.None, _Timeout))
            {
                string w = word.ToLowerInvariant();
                int small;
                if (_Small.TryGetValue(w, out small)) current += small;
                else if (w == "dozen") current = Math.Max(1, current) * 12;
                else if (w == "hundred") current = Math.Max(1, current) * 100;
                else if (w == "thousand" || w == "million")
                {
                    total += Math.Max(1, current) * (w == "million" ? 1000000 : 1000);
                    current = 0;
                }
                else continue;
                any = true;
            }
            return any ? total + current : null;
        }
    }
}
