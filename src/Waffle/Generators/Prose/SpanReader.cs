namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Reads lengths of time in any unit and notation, as seconds: "95 minutes", "1 hour 35 minutes", "1h35m", "1.5 hours", "an hour and a half",
    /// "half an hour", "ninety minutes". Thread safe (stateless).
    /// </summary>
    internal static class SpanReader
    {
        private const RegexOptions _Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(2);

        private static readonly Regex _Unit = new Regex(
            @"^(?<half>\s+and\s+a\s+half)?[\s-]?(?:(?<ms>ms|milliseconds?|msecs?)|(?<w>weeks?|wks?)|(?<d>days?|d)|(?<h>hours?|hrs?|h)|(?<m>minutes?|mins?|m)|(?<s>seconds?|secs?|s))(?![\p{L}_])(?<after>\s+and\s+a\s+half)?",
            _Options, _Timeout);

        private static readonly Regex _Article = new Regex(
            @"(?<![\p{L}\p{N}_])(?:(?<half>half)\s+(?:an?\s+)?|(?<quarter>a\s+quarter\s+of)\s+an?\s+|an?\s+)(?<unit>(?<h>hour)|(?<m>minute)|(?<d>day)|(?<w>week))(?![\p{L}_])(?<after>\s+and\s+a\s+half)?",
            _Options, _Timeout);

        private static readonly Regex _Joined = new Regex(@"^(?:\s*,?\s*(?:and\s+)?)$", _Options, _Timeout);

        // Spans in the order in which they stand. Their values are seconds.
        internal static List<TextMark> Read(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            List<TextMark> parts = new List<TextMark>();
            foreach (TextMark number in Numbers(text))
            {
                Match unit = _Unit.Match(text.Substring(number.End));
                if (!unit.Success) continue;
                double seconds = Seconds(unit);
                double value = number.Value + (unit.Groups["half"].Success || unit.Groups["after"].Success ? 0.5 : 0);
                parts.Add(new TextMark(number.Start, number.Length + unit.Length, value * seconds, number.Precision * seconds));
            }
            foreach (Match m in _Article.Matches(text))
            {
                if (parts.Any(p => m.Index < p.End && p.Start < m.Index + m.Length)) continue;
                double value = m.Groups["half"].Success ? 0.5 : m.Groups["quarter"].Success ? 0.25 : 1;
                if (m.Groups["after"].Success) value += 0.5;
                parts.Add(new TextMark(m.Index, m.Length, value * Seconds(m), 0));
            }
            parts = parts.OrderBy(p => p.Start).ToList();

            // "1 hour and 35 minutes" is one span. Behind a comma the parts stand too, because "in 3 hours, 20 minutes early" has two.
            List<TextMark> ret = new List<TextMark>();
            int i = 0;
            while (i < parts.Count)
            {
                TextMark whole = parts[i];
                bool comma = false;
                int k = i + 1;
                while (k < parts.Count && parts[k].Value < parts[k - 1].Value && parts[k].Start >= whole.End && _Joined.IsMatch(text.Substring(whole.End, parts[k].Start - whole.End)))
                {
                    comma |= text.Substring(whole.End, parts[k].Start - whole.End).Contains(',', StringComparison.Ordinal);
                    whole = new TextMark(whole.Start, parts[k].End - whole.Start, whole.Value + parts[k].Value, parts[k].Precision);
                    k++;
                }
                ret.Add(whole);
                if (comma) for (int j = i; j < k; j++) ret.Add(parts[j]);
                i = k;
            }
            return ret.OrderBy(p => p.Start).ThenByDescending(p => p.Length).ToList();
        }

        // Also the 35 of "1h35m", which a letter precedes.
        private static List<TextMark> Numbers(string text)
        {
            List<TextMark> ret = NumberReader.Read(text);
            foreach (Match m in Regex.Matches(text, @"(?<=\d\s?h)\d{1,2}(?=\s?m)", _Options, _Timeout))
                if (!ret.Any(r => r.Start == m.Index)) ret.Add(new TextMark(m.Index, m.Length, Int32.Parse(m.Value, System.Globalization.CultureInfo.InvariantCulture), 0));
            return ret;
        }

        private static double Seconds(Match unit)
        {
            if (unit.Groups["ms"].Success) return 0.001;
            if (unit.Groups["w"].Success) return 604800;
            if (unit.Groups["d"].Success) return 86400;
            if (unit.Groups["h"].Success) return 3600;
            return unit.Groups["m"].Success ? 60 : 1;
        }
    }
}
