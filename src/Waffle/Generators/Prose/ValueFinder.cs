namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// Finds a value in a text, however it is written. A value is a kind, a colon and the value: <c>name:fix/billing</c> (alternatives
    /// separated by '|', or "re:" and a regular expression), <c>number:1200</c>, <c>span:5400</c> (a length of time in seconds; <c>span:45:minutes</c>
    /// also takes a bare 45 where no unit stands), and <c>date:2026-03-04</c>. Thread safe (stateless).
    /// </summary>
    internal static class ValueFinder
    {
        private const RegexOptions _Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(2);

        internal static string Name(params string[] alternatives)
        {
            return "name:" + String.Join("|", alternatives);
        }

        internal static string Number(double value)
        {
            return "number:" + value.ToString("0.####", CultureInfo.InvariantCulture);
        }

        internal static string Span(int value, string unit)
        {
            return "span:" + value.ToString(CultureInfo.InvariantCulture) + ":" + unit;
        }

        internal static string Date(int month, int day)
        {
            return "date:" + month.ToString("00", CultureInfo.InvariantCulture) + "-" + day.ToString("00", CultureInfo.InvariantCulture);
        }

        // Places where the value stands. The text is plain, as ClaimReader.Plain gives it.
        internal static List<TextMark> Find(string text, string value)
        {
            ArgumentNullException.ThrowIfNull(text);
            ArgumentNullException.ThrowIfNull(value);
            int colon = value.IndexOf(':', StringComparison.Ordinal);
            string kind = colon < 0 ? "" : value.Substring(0, colon);
            string rest = value.Substring(colon + 1);
            switch (kind)
            {
                case "name": return Names(text, rest);
                case "number": return NumberReader.Read(text).Where(m => m.Is(Parse(rest, value))).ToList();
                case "span": return Spans(text, rest, value);
                case "date": return Dates(text, rest, value);
                default: throw new GraderException("'" + value + "' is no value: it must start with name:, number:, span: or date:.");
            }
        }

        private static List<TextMark> Names(string text, string names)
        {
            List<TextMark> ret = new List<TextMark>();
            string[] patterns = names.StartsWith("re:", StringComparison.Ordinal) ? new string[] { names.Substring(3) } : names.Split('|').Select(Literal).ToArray();
            foreach (string pattern in patterns)
                foreach (Match m in Regex.Matches(text, pattern, _Options, _Timeout))
                    if (m.Length > 0 && !ret.Any(r => r.Start == m.Index)) ret.Add(new TextMark(m.Index, m.Length, 0, 0));
            return ret.OrderBy(r => r.Start).ToList();
        }

        // A name is not found inside a longer one: api is not in api-gateway, and fix/billing not in fix/billing-rounding.
        private static string Literal(string name)
        {
            string inner = Regex.Escape(name.Trim()).Replace("\\ ", @"[\s-]+", StringComparison.Ordinal);
            return @"(?<![\p{L}\p{N}_]|[\p{L}\p{N}_][-./])" + inner + @"(?![\p{L}\p{N}_]|[-/.][\p{L}\p{N}_])";
        }

        private static List<TextMark> Spans(string text, string rest, string value)
        {
            string[] parts = rest.Split(':');
            double number = Parse(parts[0], value);
            double seconds = number * (parts.Length < 2 ? 1 : Unit(parts[1], value));
            List<TextMark> spans = SpanReader.Read(text);
            List<TextMark> ret = spans.Where(m => m.Is(seconds)).ToList();
            if (parts.Length > 1) ret.AddRange(NumberReader.Read(text).Where(m => m.Is(number) && !spans.Any(s => s.Start <= m.Start && m.Start < s.End)));
            return ret.OrderBy(m => m.Start).ToList();
        }

        private static double Unit(string unit, string value)
        {
            switch (unit)
            {
                case "seconds": return 1;
                case "minutes": return 60;
                case "hours": return 3600;
                case "days": return 86400;
                default: throw new GraderException("'" + value + "' has a unit that is not seconds, minutes, hours or days.");
            }
        }

        private static List<TextMark> Dates(string text, string rest, string value)
        {
            Match given = Regex.Match(rest, @"^(?:\d{4}-)?(\d{2})-(\d{2})$", _Options, _Timeout);
            int month = given.Success ? Int32.Parse(given.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
            if (month < 1 || month > 12) throw new GraderException("'" + value + "' is no date of the form MM-DD.");
            string d = "0?" + Int32.Parse(given.Groups[2].Value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
            string m = "0?" + month.ToString(CultureInfo.InvariantCulture);
            string name = MixedCase.Months[month - 1];
            string names = "(?:" + name + (name.Length > 3 ? "|" + name.Substring(0, 3) + (name == "September" ? "t?" : "") + @"\.?" : "") + ")";
            string day = d + "(?:st|nd|rd|th)?";
            string pattern = @"\b" + names + @"\s+(?:the\s+)?" + day + @"(?!\d)|(?<!\d)" + day + @"(?:\s+of)?[\s-]+" + names + @"(?!\p{L})|(?<!\d)\d{4}-" + m + "-" + d + @"(?!\d)|(?<![\d/.-])" + m + "/" + d + @"(?![\d])|(?<![\d/.-])" + d + "[/.]" + m + @"(?!\d)";
            return Regex.Matches(text, pattern, _Options, _Timeout).Select(x => new TextMark(x.Index, x.Length, 0, 0)).ToList();
        }

        private static double Parse(string number, string value)
        {
            double ret;
            if (!Double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out ret)) throw new GraderException("'" + value + "' holds no number.");
            return ret;
        }
    }
}
